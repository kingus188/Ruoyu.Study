using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Service;

/// <summary>
/// Student → Lexarbor 服务身份（ADR-0027，沿用 ADR-0014 的本地服务身份模式）：Student 用部署私钥
/// 逐请求签发 RS256 短期 JWT（寿命 60 秒，scope meaning-submissions），Lexarbor 只加载公钥 ring。
/// 不联系 SignaCore。未启用时生词本的搜索与投稿返回 503，读取生词本和背单词不受影响。
/// </summary>
public sealed class LexarborIntegrationOptions
{
    public const string Section = "Lexarbor:Integration";
    public const string Scope = "meaning-submissions";

    public bool Enabled { get; private init; }
    public string BaseUrl { get; private init; } = string.Empty;
    public string Issuer { get; private init; } = "urn:ruoyu:student";
    public string Audience { get; private init; } = "urn:lexarbor:integration";
    public string Subject { get; private init; } = "ruoyu.student";
    public string KeyId { get; private init; } = string.Empty;
    internal RSAParameters PrivateKey { get; private init; }

    public static LexarborIntegrationOptions Read(IConfiguration configuration)
    {
        var section = configuration.GetSection(Section);
        var enabled = Boolean(section, "Enabled");
        var insecure = Boolean(section, "AllowInsecureHttp");
        var issuer = Text(section, "Issuer", "urn:ruoyu:student");
        var audience = Text(section, "Audience", "urn:lexarbor:integration");
        var subject = Text(section, "Subject", "ruoyu.student");
        if (!enabled) return new LexarborIntegrationOptions();
        var baseUrl = (configuration[$"{LexarborOptions.SectionName}:BaseUrl"] ?? string.Empty).Trim().TrimEnd('/');
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var address)
            || (address.Scheme != Uri.UriSchemeHttps && !(insecure && address.Scheme == Uri.UriSchemeHttp))
            || address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0)
            throw new InvalidOperationException(
                $"{Section}:Enabled requires an HTTPS Lexarbor:BaseUrl; controlled HTTP requires {Section}:AllowInsecureHttp.");
        var kid = section["KeyId"];
        if (kid is null || !Regex.IsMatch(kid, "^[A-Za-z0-9._-]{1,128}$")) throw Invalid("KeyId");
        try
        {
            var path = section["PrivateKeyPath"] ?? string.Empty;
            if (!OperatingSystem.IsWindows() &&
                (File.GetUnixFileMode(path) & (UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute |
                    UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute)) != 0)
                throw new CryptographicException();
            using var rsa = RSA.Create();
            rsa.ImportFromPem(File.ReadAllText(path));
            if (rsa.KeySize < 2048) throw new CryptographicException();
            return new LexarborIntegrationOptions
            {
                Enabled = true, BaseUrl = baseUrl, Issuer = issuer, Audience = audience, Subject = subject,
                KeyId = kid, PrivateKey = rsa.ExportParameters(true),
            };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or CryptographicException)
        {
            throw Invalid("PrivateKeyPath");
        }
    }

    private static bool Boolean(IConfiguration section, string key)
    {
        var value = section[key];
        if (value is null) return false;
        if (bool.TryParse(value, out var result)) return result;
        throw Invalid(key);
    }

    private static string Text(IConfiguration section, string key, string fallback)
    {
        var value = section[key] ?? fallback;
        if (string.IsNullOrWhiteSpace(value) || value.Any(char.IsWhiteSpace)) throw Invalid(key);
        return value;
    }

    private static InvalidOperationException Invalid(string key) => new($"{Section}:{key} is invalid or incomplete.");
}

/// <summary>Signs every request of the integration client; each request owns its RSA instance.</summary>
public sealed class LexarborServiceTokenHandler(LexarborIntegrationOptions options) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!options.Enabled) throw new InvalidOperationException("Lexarbor integration is not enabled.");
        try
        {
            using var rsa = RSA.Create();
            rsa.ImportParameters(options.PrivateKey);
            var issued = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var token = new JwtSecurityToken(options.Issuer, options.Audience,
                [new Claim("sub", options.Subject), new Claim("scope", LexarborIntegrationOptions.Scope),
                    new Claim("iat", issued.ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer64),
                    new Claim("jti", Guid.NewGuid().ToString("N"))],
                DateTimeOffset.FromUnixTimeSeconds(issued).UtcDateTime,
                DateTimeOffset.FromUnixTimeSeconds(issued + 60).UtcDateTime,
                new SigningCredentials(new RsaSecurityKey(rsa) { KeyId = options.KeyId, CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false } },
                    SecurityAlgorithms.RsaSha256));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        }
        catch (CryptographicException)
        {
            throw new InvalidOperationException("Lexarbor service authentication signing failed.");
        }
        return base.SendAsync(request, cancellationToken);
    }
}

/// <summary>
/// Lexarbor 集成接口客户端（ADR-0027）：`/integration/vocabulary/search`、`/integration/meaning-submissions`
/// （提交、批量查询、投稿出题）。401/403/429/5xx/超时/网络故障/未启用 → VocabCatalogUnavailableException；
/// 400 → VocabNotebookInvalidException。The submission learning question uses the strict decoding shared with
/// the catalog route: only its documented unavailable business codes return null, and everything else,
/// including 400, is VocabCatalogUnavailableException. 响应正文不进入异常消息或日志。
/// </summary>
public sealed class LexarborIntegrationClient : IVocabularyNotebookCatalog
{
    public const string HttpClientName = "LexarborIntegration";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IHttpClientFactory _clients;
    private readonly LexarborIntegrationOptions _options;
    private readonly ILogger<LexarborIntegrationClient>? _logger;

    public LexarborIntegrationClient(IHttpClientFactory clients, LexarborIntegrationOptions options, ILogger<LexarborIntegrationClient>? logger = null)
    {
        _clients = clients;
        _options = options;
        _logger = logger;
    }

    public async Task<IReadOnlyList<VocabCatalogMeaning>> SearchAsync(string keyword, CancellationToken cancellationToken = default)
    {
        var data = await SendAsync<ItemList<VocabCatalogMeaning>>(HttpMethod.Get,
            "integration/vocabulary/search?keyword=" + Uri.EscapeDataString(keyword), null, cancellationToken).ConfigureAwait(false);
        return data?.Items ?? throw new VocabCatalogUnavailableException();
    }

    public async Task<VocabMeaningSubmission> SubmitAsync(string word, string? partOfSpeech, string meaning, CancellationToken cancellationToken = default)
    {
        var data = await SendAsync<SubmissionDto>(HttpMethod.Post, "integration/meaning-submissions",
            new { word, partOfSpeech, meaning }, cancellationToken).ConfigureAwait(false);
        return data?.ToModel() ?? throw new VocabCatalogUnavailableException();
    }

    public async Task<IReadOnlyList<VocabMeaningSubmission>> LookupAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken = default)
    {
        var data = await SendAsync<ItemList<SubmissionDto>>(HttpMethod.Post, "integration/meaning-submissions/lookup",
            new { ids }, cancellationToken).ConfigureAwait(false);
        return data?.Items.Select(item => item.ToModel()).ToList() ?? throw new VocabCatalogUnavailableException();
    }

    /// <summary>
    /// Submission learning question (POST /integration/meaning-submissions/{id}/learning-question, mode "new" or
    /// "review"). Null only for 404 QUESTION_TARGET_NOT_FOUND (for example a rejected or changed submission) or
    /// 422 QUESTION_SOURCE_UNAVAILABLE/QUESTION_UNAVAILABLE; an undeployed route, an invalid request, 401/403 and
    /// every other failure are VocabCatalogUnavailableException and never skip the word.
    /// </summary>
    public async Task<VocabGeneratedQuestion?> CreateSubmissionQuestionAsync(string submissionId, string mode, CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled) throw new VocabCatalogUnavailableException();
        using var request = Request(HttpMethod.Post,
            $"integration/meaning-submissions/{Uri.EscapeDataString(submissionId)}/learning-question", new { mode });
        using var response = await SendRawAsync(request, cancellationToken).ConfigureAwait(false);
        return await LexarborLearningQuestionReader.ReadAsync(response, mode, _logger, cancellationToken).ConfigureAwait(false);
    }

    private async Task<T?> SendAsync<T>(HttpMethod method, string relativeUrl, object? body, CancellationToken cancellationToken)
        where T : class
    {
        if (!_options.Enabled) throw new VocabCatalogUnavailableException();
        using var request = Request(method, relativeUrl, body);
        using var response = await SendRawAsync(request, cancellationToken).ConfigureAwait(false);
        var status = (int)response.StatusCode;
        if (status == 200)
        {
            try
            {
                var envelope = await response.Content.ReadFromJsonAsync<Envelope<T>>(Json, cancellationToken).ConfigureAwait(false);
                if (envelope is { Success: true, Data: not null }) return envelope.Data;
            }
            catch (JsonException)
            {
            }
            throw new VocabCatalogUnavailableException();
        }

        if (status == 400) throw new VocabNotebookInvalidException();
        _logger?.LogWarning("Lexarbor integration endpoint answered {Status}.", status);
        throw new VocabCatalogUnavailableException();
    }

    private HttpRequestMessage Request(HttpMethod method, string relativeUrl, object? body)
    {
        var request = new HttpRequestMessage(method, _options.BaseUrl + "/" + relativeUrl);
        if (body is not null) request.Content = JsonContent.Create(body, options: Json);
        return request;
    }

    private async Task<HttpResponseMessage> SendRawAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        try
        {
            return await _clients.CreateClient(HttpClientName).SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger?.LogWarning("Lexarbor integration request timed out.");
            throw new VocabCatalogUnavailableException();
        }
        catch (HttpRequestException)
        {
            _logger?.LogWarning("Lexarbor integration request failed.");
            throw new VocabCatalogUnavailableException();
        }
    }

    private sealed record Envelope<T>(bool Success, T? Data);

    private sealed record ItemList<T>(List<T> Items);

    // ReviewComment is absent from Lexarbor versions before its review outcome metadata; it then reads as null.
    private sealed record SubmissionDto(
        string Id, string Status, string Word, string? PartOfSpeech, string Meaning, string WordKey, string MeaningKey,
        bool DefinitionKept, string? ResultBookId, string? ResultWordId, string? ResultMeaningId, string? ResultWord,
        string? ResultPartOfSpeech, string? ResultMeaning, string? ResultWordKey, string? ResultMeaningKey,
        string? ReviewComment = null)
    {
        public VocabMeaningSubmission ToModel() => new(Id,
            Status switch
            {
                "approved" => VocabSubmissionStatus.Approved,
                "rejected" => VocabSubmissionStatus.Rejected,
                _ => VocabSubmissionStatus.Pending,
            },
            Word, PartOfSpeech, Meaning, WordKey, MeaningKey, DefinitionKept, ResultBookId, ResultWordId, ResultMeaningId,
            ResultWord, ResultPartOfSpeech, ResultMeaning, ResultWordKey, ResultMeaningKey, ReviewComment);
    }
}
