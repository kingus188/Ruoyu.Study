using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed class EmendaHttpClient : IEmendaHttpClient
{
    private readonly HttpClient http;
    private readonly EmendaServiceOptions options;
    private readonly EmendaStudentAssertionSigner signer;

    public EmendaHttpClient(HttpClient http, EmendaServiceOptions options, EmendaStudentAssertionSigner signer)
    {
        this.http = http;
        this.options = options;
        this.signer = signer;
        options.Validate();
        http.DefaultRequestHeaders.Clear();
    }

    public const int MaxUploadImages = 30;
    private const string Extractions = "api/intake/extractions";
    private const int JsonLimit = 8 * 1024 * 1024;
    private const int SourceLimit = 15 * 1024 * 1024;
    private const int CropLimit = 64 * 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<List<EmendaJob>> ListJobsAsync(string studentId, int page, CancellationToken ct = default)
    {
        Student(studentId); Input(page is >= 1 and <= 100000);
        var jobs = await ReadAsync<List<EmendaJob>>(HttpMethod.Get, $"{Extractions}?studentId={Uri.EscapeDataString(studentId)}&page={page}", null, ct);
        Valid(jobs.Count <= 20 && jobs.Select(j => j.Id).Distinct().Count() == jobs.Count);
        foreach (var job in jobs) { EmendaWireValidation.Job(job); Valid(job.StudentId == studentId); }
        return jobs;
    }

    public async Task<EmendaJob> GetJobAsync(Guid id, CancellationToken ct = default)
    {
        Id(id);
        var job = await ReadAsync<EmendaJob>(HttpMethod.Get, $"{Extractions}/{id:D}", null, ct);
        EmendaWireValidation.Job(job); Valid(job.Id == id); return job;
    }

    public async Task<EmendaJob> ReviseAsync(EmendaJob job, Guid key, string reason, List<EmendaQuestion> questions, CancellationToken ct)
    {
        if (!options.CallerRevisionsEnabled) throw Failure(503, "EMENDA_UNAVAILABLE");
        var revised = await ReadAsync<EmendaJob>(HttpMethod.Put, $"{Extractions}/{job.Id:D}/questions",
            JsonContent.Create(new { requestKey = key, expectedVersion = job.Version, reason, questions }), ct);
        EmendaWireValidation.Job(revised);
        Valid(revised.Id == job.Id && revised.StudentId == job.StudentId && revised.Version == job.Version + 1);
        return revised;
    }

    public async Task<EmendaJob> UploadAsync(string studentId, IReadOnlyList<IFormFile> images, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested(); Student(studentId); EnsureEnabled();
        if (!options.CanUpload) throw Failure(503, "EMENDA_UNAVAILABLE");
        Input(images is { Count: >= 1 and <= MaxUploadImages });
        using var budget = Budget(ct, 120);
        using var form = new MultipartFormDataContent();
        try
        {
            foreach (var image in images)
            {
                Input(image != null && image.Length is > 0 and <= SourceLimit);
                Input(image.ContentType is "image/png" or "image/jpeg");
                var part = new EmendaFormFileContent(image);
                part.Headers.ContentType = new MediaTypeHeaderValue(image.ContentType);
                form.Add(part, "images", image.ContentType == "image/png" ? "image.png" : "image.jpg");
            }
            var summary = await ReadAsync<JsonElement>(HttpMethod.Post, Extractions + "/images", form, budget.Token, signer.Sign(studentId));
            Valid(summary.ValueKind == JsonValueKind.Object
                && summary.EnumerateObject().Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() == summary.EnumerateObject().Count());
            Valid(summary.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String && id.TryGetGuid(out var admitted) && admitted != Guid.Empty);
            Valid(summary.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.String
                && status.GetString() is "Staging" or "Queued" or "Running" or "Succeeded" or "Failed");
            var job = await GetJobAsync(id.GetGuid(), budget.Token);
            Valid(job.StudentId == studentId);
            return job;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw new OperationCanceledException(ct); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (IOException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
    }

    public async Task<EmendaJob> RetryAsync(Guid id, Guid requestKey, CancellationToken ct = default)
    {
        Id(id); Id(requestKey);
        var job = await ReadAsync<EmendaJob>(HttpMethod.Post, $"{Extractions}/{id:D}/retry", JsonContent.Create(new { requestKey }), ct);
        EmendaWireValidation.Job(job); Valid(job.Id == id); return job;
    }

    public async Task<EmendaSnapshot> GetVersionAsync(Guid id, int version, CancellationToken ct = default)
    {
        Id(id); Input(version > 0);
        var snapshot = await ReadAsync<EmendaSnapshot>(HttpMethod.Get, $"{Extractions}/{id:D}/versions/{version}", null, ct);
        EmendaWireValidation.Questions(snapshot.Questions); return snapshot;
    }

    public async Task<EmendaImage> ReadSourceAsync(Guid job, Guid source, CancellationToken ct = default)
    {
        Id(job); Id(source);
        using var budget = Budget(ct, 60);
        try
        {
            var metadata = (await GetJobAsync(job, budget.Token)).Sources.SingleOrDefault(s => s.Id == source);
            if (metadata == null) throw Failure(404, "EMENDA_NOT_FOUND");
            return await ReadImageAsync($"{Extractions}/{job:D}/sources/{source:D}", metadata.ContentType, metadata.Length, metadata.Sha256, SourceLimit, ct, budget.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
    }

    public async Task<EmendaImage> ReadCropAsync(Guid job, Guid question, int version, int index, CancellationToken ct = default)
    {
        Id(job); Id(question); Input(version > 0 && index is >= 0 and < 32);
        using var budget = Budget(ct, 60);
        try
        {
            var snapshot = await GetVersionAsync(job, version, budget.Token);
            var view = snapshot.Questions.SingleOrDefault(q => q.Question.Id == question);
            if (view == null || index >= view.Images.Count) throw Failure(404, "EMENDA_NOT_FOUND");
            var crop = view.Images[index];
            return await ReadImageAsync($"{Extractions}/{job:D}/questions/{question:D}/images/{version}/{index}", "image/png", crop.Length, crop.Sha256, CropLimit, ct, budget.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
    }

    public async Task<EmendaImage> ReadSourceVariantAsync(Guid job, Guid source, string size, CancellationToken ct = default)
    {
        Id(job); Id(source);
        var variant = Variant(size);
        using var budget = Budget(ct, 60);
        return await ReadDisplayAsync($"{Extractions}/{job:D}/sources/{source:D}?size={variant}", variant, ct, budget.Token);
    }

    public async Task<EmendaImage> ReadCropVariantAsync(Guid job, Guid question, int version, int index, string size, CancellationToken ct = default)
    {
        Id(job); Id(question); Input(version > 0 && index is >= 0 and < 32);
        var variant = Variant(size);
        using var budget = Budget(ct, 60);
        return await ReadDisplayAsync($"{Extractions}/{job:D}/questions/{question:D}/images/{version}/{index}?size={variant}", variant, ct, budget.Token);
    }

    public async Task<EmendaImage> ReadMistakeImageAsync(Guid item, int index, string size, CancellationToken ct = default)
    {
        Id(item); Input(index is >= 0 and < 256);
        var normalized = EmendaImageSize.Normalize(size);
        Input(normalized != null);
        using var budget = Budget(ct, 60);
        return await ReadDisplayAsync($"api/mistakes/{item:D}/images/{index}?size={normalized}", normalized!, ct, budget.Token);
    }

    public async Task<EmendaDeletion> DeleteJobAsync(Guid id, CancellationToken ct = default)
    {
        Id(id);
        var deletion = await ReadAsync<EmendaDeletion>(HttpMethod.Delete, $"{Extractions}/{id:D}", null, ct);
        Valid(deletion.Id == id && deletion.Status == "Deleted" && deletion.DeletedItems >= 0 && !string.IsNullOrWhiteSpace(deletion.StudentId));
        return deletion;
    }

    private static string Variant(string size)
    {
        var normalized = EmendaImageSize.Normalize(size);
        Input(normalized is not null and not EmendaImageSize.Full);
        return normalized!;
    }

    // Variants are caches without a recorded digest: they are bounded, typed and signature-checked instead.
    private async Task<EmendaImage> ReadDisplayAsync(string path, string size, CancellationToken caller, CancellationToken ct)
    {
        EnsureEnabled(); caller.ThrowIfCancellationRequested();
        using var request = Request(HttpMethod.Get, path, null);
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode) throw Status((int)response.StatusCode);
            var type = response.Content.Headers.ContentType?.MediaType;
            Valid(response.StatusCode == System.Net.HttpStatusCode.OK
                && (size == EmendaImageSize.Full ? type is "image/jpeg" or "image/png" or "image/webp" : type == "image/jpeg"));
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var bytes = await BoundedAsync(stream, size == EmendaImageSize.Full ? CropLimit : EmendaImageSize.VariantLimit, ct);
            Valid(type switch
            {
                "image/png" => bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
                "image/webp" => bytes.Length >= 12 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8),
                _ => bytes.Length >= 3 && bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255
            });
            return new EmendaImage(bytes, type!);
        }
        catch (OperationCanceledException) when (caller.IsCancellationRequested) { throw new OperationCanceledException(caller); }
        catch (OperationCanceledException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (HttpRequestException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (IOException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
    }

    public async Task<MistakeItemDto?> GetMistakeAsync(Guid id, CancellationToken ct = default)
    {
        Id(id);
        MistakeItemDto item;
        try { item = await ReadAsync<MistakeItemDto>(HttpMethod.Get, $"api/mistakes/{id:D}", null, ct); }
        catch (EmendaFailureException ex) when (ex.StatusCode == 404) { return null; }
        Valid(Guid.TryParse(item.Id, out var actual) && actual == id && !string.IsNullOrWhiteSpace(item.StudentId)
            && item.StudentId.Length <= 36 && item.Subject is >= 1 and <= 9 && item.Grade is >= 0 and <= 12
            && (int)item.ReviewStatus is >= 1 and <= 3
            && Guid.TryParse(item.QuestionId, out var question) && question != Guid.Empty
            && item.SourceUploadId.StartsWith("extract:", StringComparison.Ordinal)
            && Guid.TryParseExact(item.SourceUploadId[8..], "N", out var source) && source != Guid.Empty);
        return item;
    }

    public async Task<ReviewMistakeItemResult> ReviewAsync(Guid job, Guid question, int expectedVersion, Guid item, int reviewStatus, string reviewerId, string? rootCause, string? returnReason, CancellationToken ct = default)
    {
        Id(job); Id(question); Id(item); Input(expectedVersion > 0 && reviewStatus is 2 or 3);
        Input(!string.IsNullOrWhiteSpace(reviewerId) && reviewerId.Length <= 36 && (rootCause?.Length ?? 0) <= 8000
            && (returnReason?.Length ?? 0) <= 2000 && (reviewStatus != 3 || !string.IsNullOrWhiteSpace(returnReason)));
        var result = await ReadAsync<ReviewMistakeItemResult>(HttpMethod.Post, $"{Extractions}/{job:D}/questions/{question:D}/review",
            JsonContent.Create(new { expectedVersion, itemId = item, reviewStatus, reviewerId, rootCause, returnReason }), ct);
        if (!result.Success) throw Failure(409, "EMENDA_REVIEW_FAILED");
        Valid(!string.IsNullOrWhiteSpace(result.StudentId) && result.StudentId.Length <= 36
            && result.SourceUploadId == $"extract:{job:N}");
        result.ErrorMessage = "";
        return result;
    }

    public async Task<List<EmendaPractice>> GetPracticesAsync(Guid item, CancellationToken ct = default)
    {
        Id(item);
        var result = await ReadAsync<JsonElement>(HttpMethod.Get, $"api/mistakes/{item:D}/practices", null, ct);
        Valid(result.ValueKind == JsonValueKind.Object && result.TryGetProperty("practices", out _));
        Valid(result.EnumerateObject().Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() == result.EnumerateObject().Count());
        var list = Deserialize<List<EmendaPractice>>(result.GetProperty("practices"));
        foreach (var practice in list) Practice(practice, item);
        Valid(list.Select(p => p.Id).Distinct().Count() == list.Count);
        return list;
    }

    public async Task<EmendaPractice> AddPracticeAsync(Guid item, string studentId, string answer, bool isCorrect, string? comments, CancellationToken ct = default)
    {
        Id(item); Student(studentId); Input(!string.IsNullOrWhiteSpace(answer) && answer.Length <= 8000 && (comments?.Length ?? 0) <= 2000);
        var practice = await ReadAsync<EmendaPractice>(HttpMethod.Post, $"api/mistakes/{item:D}/practices",
            JsonContent.Create(new { mistakeItemId = item.ToString(), studentId, studentAnswer = answer, isCorrect, comments, imagePaths = Array.Empty<string>() }), ct);
        Practice(practice, item); Valid(practice.StudentId == studentId); return practice;
    }

    private static void Practice(EmendaPractice practice, Guid item)
    {
        Valid(practice.Id != Guid.Empty && practice.MistakeItemId == item && !string.IsNullOrWhiteSpace(practice.StudentId)
            && practice.StudentId.Length <= 36 && practice.PracticeDate != default && practice.ImagePaths != null
            && practice.StudentAnswer != null && practice.StudentAnswer.Length <= 8000 && practice.Comments != null && practice.Comments.Length <= 2000);
    }

    private async Task<T> ReadAsync<T>(HttpMethod method, string path, HttpContent? content, CancellationToken ct, string? assertion = null)
    {
        EnsureEnabled(); ct.ThrowIfCancellationRequested();
        using var budget = Budget(ct, method == HttpMethod.Get ? 30 : 120);
        using var request = Request(method, path, content);
        if (assertion != null) request.Headers.Add("X-Emenda-Student-Assertion", assertion);
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, budget.Token);
            if (!response.IsSuccessStatusCode) throw Status((int)response.StatusCode);
            Valid(response.StatusCode == System.Net.HttpStatusCode.OK || (method == HttpMethod.Post && response.StatusCode == System.Net.HttpStatusCode.Accepted));
            Valid(response.Content.Headers.ContentType?.MediaType == "application/json");
            await using var stream = await response.Content.ReadAsStreamAsync(budget.Token);
            var bytes = await BoundedAsync(stream, JsonLimit, budget.Token);
            using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 64 });
            var envelope = document.RootElement;
            Valid(envelope.ValueKind == JsonValueKind.Object && envelope.TryGetProperty("success", out var success) && success.ValueKind is JsonValueKind.True or JsonValueKind.False);
            Valid(envelope.EnumerateObject().Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() == envelope.EnumerateObject().Count());
            if (!envelope.GetProperty("success").GetBoolean()) throw Failure(502, "EMENDA_DEPENDENCY_FAILED");
            Valid(envelope.TryGetProperty("data", out var data) && data.ValueKind != JsonValueKind.Null);
            return Deserialize<T>(envelope.GetProperty("data"));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw new OperationCanceledException(ct); }
        catch (OperationCanceledException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (HttpRequestException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (IOException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (JsonException) { throw Failure(502, "EMENDA_INVALID_RESPONSE"); }
    }

    private async Task<EmendaImage> ReadImageAsync(string path, string type, long length, string sha256, int limit, CancellationToken caller, CancellationToken ct)
    {
        EnsureEnabled(); caller.ThrowIfCancellationRequested();
        using var request = Request(HttpMethod.Get, path, null);
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode) throw Status((int)response.StatusCode);
            Valid(response.StatusCode == System.Net.HttpStatusCode.OK && response.Content.Headers.ContentType?.MediaType == type);
            Valid(response.Content.Headers.ContentLength is null || response.Content.Headers.ContentLength == length);
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var bytes = await BoundedAsync(stream, limit, ct);
            Valid(bytes.LongLength == length && Convert.ToHexStringLower(SHA256.HashData(bytes)) == sha256);
            Valid(type == "image/png" ? bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) : bytes.Length >= 3 && bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255);
            return new EmendaImage(bytes, type);
        }
        catch (OperationCanceledException) when (caller.IsCancellationRequested) { throw new OperationCanceledException(caller); }
        catch (OperationCanceledException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (HttpRequestException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (IOException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
    }

    private HttpRequestMessage Request(HttpMethod method, string path, HttpContent? content)
    {
        var request = new HttpRequestMessage(method, new Uri(new Uri(options.BaseUrl.TrimEnd('/') + "/"), path)) { Content = content };
        request.Headers.Add("X-Emenda-Api-Key", options.ApiKey);
        return request;
    }

    private void EnsureEnabled()
    {
        options.Validate();
        if (!options.Enabled) throw Failure(503, "EMENDA_UNAVAILABLE");
    }

    private static T Deserialize<T>(JsonElement element)
    {
        EmendaWireValidation.Shape(element, typeof(T));
        return element.Deserialize<T>(Json) ?? throw Failure(502, "EMENDA_INVALID_RESPONSE");
    }

    private static async Task<byte[]> BoundedAsync(Stream stream, int limit, CancellationToken ct)
    {
        using var result = new MemoryStream();
        var buffer = new byte[81920];
        while (true)
        {
            var read = await stream.ReadAsync(buffer, ct);
            if (read == 0) break;
            Valid(result.Length + read <= limit);
            await result.WriteAsync(buffer.AsMemory(0, read), ct);
        }
        return result.ToArray();
    }

    private static CancellationTokenSource Budget(CancellationToken ct, int seconds)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(ct);
        source.CancelAfter(TimeSpan.FromSeconds(seconds)); return source;
    }

    private static EmendaFailureException Status(int status) => status switch
    {
        400 => Failure(400, "EMENDA_INVALID_REQUEST"), 404 => Failure(404, "EMENDA_NOT_FOUND"),
        409 => Failure(409, "EMENDA_CONFLICT"), 413 => Failure(413, "EMENDA_TOO_LARGE"),
        415 => Failure(415, "EMENDA_UNSUPPORTED_IMAGE"), 503 => Failure(503, "EMENDA_UNAVAILABLE"),
        _ => Failure(502, "EMENDA_DEPENDENCY_FAILED")
    };
    private static void Id(Guid id) => Input(id != Guid.Empty);
    private static void Student(string id) => Input(EmendaStudentAssertionSigner.ValidStudent(id));
    private static void Input([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool condition) { if (!condition) throw Failure(400, "EMENDA_INVALID_REQUEST"); }
    internal static void Valid([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool condition) { if (!condition) throw Failure(502, "EMENDA_INVALID_RESPONSE"); }
    private static EmendaFailureException Failure(int status, string code) => new(status, code);
}
