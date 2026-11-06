using System.Text.Json;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Common.Ai;
using Ruoyu.Study.Student.Domain.Models;

namespace Ruoyu.Study.Student.Service;

/// <summary>The AI provider for candidate sign-in lines (section <c>LoginQuoteAi</c>); optional.</summary>
public sealed class LoginQuoteAiOptions : AiClientOptions
{
    public const string SectionName = "LoginQuoteAi";

    public LoginQuoteAiOptions()
    {
        TimeoutSeconds = 30;
        MaxRetries = 1;
    }
}

public sealed class LoginQuoteGenerationException(string kind) : Exception(kind)
{
    public string Kind { get; } = kind;
}

/// <summary>
/// Asks the configured OpenAI-compatible model for candidate motivational lines for the student
/// sign-in page. Candidates are not stored: an administrator picks which ones join the pool.
/// </summary>
public sealed class LoginQuoteGenerator(OpenAiCompatibleClient? client, LoginQuoteAiOptions options, ILogger<LoginQuoteGenerator> logger)
{
    public const int MaxCount = 20;
    public const int MaxThemeLength = 60;

    public bool IsConfigured => client is not null && options.IsConfigured;

    public async Task<IReadOnlyList<string>> GenerateAsync(int count, string? theme, IReadOnlyCollection<string> existing, CancellationToken ct)
    {
        if (!IsConfigured) throw new LoginQuoteGenerationException("ai_not_configured");

        var prompt = $"""
            为一个面向中小学生的学习网站登录页写 {count} 句激励语。网站的功能是拍照上传错题、老师确认后订正、按计划背单词、听课文。
            要求：每句不超过 {LoginQuote.MaxLength} 个字，可以用一个逗号分成两个短句；语气温暖、具体、积极，不说教，不用感叹号堆砌；
            不涉及成绩排名、考试焦虑或家长压力；彼此不要重复。
            {(string.IsNullOrWhiteSpace(theme) ? "" : $"这一批的主题：{theme.Trim()}。")}
            只输出一个 JSON 字符串数组，不要任何其他文字。
            """;
        var body = new
        {
            model = options.Model,
            temperature = 0.9,
            messages = new object[]
            {
                new { role = "system", content = "你是一位擅长写简短中文激励语的教育产品文案。" },
                new { role = "user", content = prompt },
            },
        };

        string raw;
        try
        {
            raw = await client!.CallAsync(body, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning("Login quote generation failed: {Error}", ex.GetType().Name);
            throw new LoginQuoteGenerationException("ai_unavailable");
        }

        var lines = Parse(raw);
        if (lines is null)
        {
            logger.LogWarning("Login quote generation returned no readable list");
            throw new LoginQuoteGenerationException("ai_invalid_response");
        }

        var known = new HashSet<string>(existing, StringComparer.Ordinal);
        return lines.Select(LoginQuote.Normalize).OfType<string>().Where(known.Add).Take(count).ToList();
    }

    /// <summary>The strings of the first JSON array in the model's answer, or null when there is none.</summary>
    internal static IReadOnlyList<string>? Parse(string raw)
    {
        try
        {
            var content = JsonSerializer.Deserialize<OpenAiApiResponse>(raw)?.Choices?.FirstOrDefault()?.Message?.Content;
            if (string.IsNullOrWhiteSpace(content)) return null;
            var start = content.IndexOf('[');
            var end = content.LastIndexOf(']');
            if (start < 0 || end <= start) return null;
            using var array = JsonDocument.Parse(content[start..(end + 1)]);
            if (array.RootElement.ValueKind != JsonValueKind.Array) return null;
            return array.RootElement.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToList();
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
