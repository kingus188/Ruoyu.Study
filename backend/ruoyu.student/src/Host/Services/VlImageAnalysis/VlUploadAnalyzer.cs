using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Common.Constants;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Domain.Services;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;

namespace Ruoyu.Study.Student.Host.Services.VlImageAnalysis;

public class VlUploadAnalyzer : IUploadAnalyzer
{
    private readonly IOssService _ossService;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly VlAnalyzerOptions _options;
    private readonly ILogger<VlUploadAnalyzer> _logger;

    public VlUploadAnalyzer(
        IOssService ossService,
        IHttpClientFactory httpClientFactory,
        IOptions<VlAnalyzerOptions> options,
        ILogger<VlUploadAnalyzer> logger)
    {
        _ossService = ossService;
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
    }

    private const int MaxImageLongSide = 768;

    public async Task<AnalysisResult> AnalyzeAsync(string studentId, List<string> imagePaths)
    {
        if (imagePaths == null || imagePaths.Count == 0)
        {
            _logger.LogWarning("No image paths provided for analysis, studentId={StudentId}", studentId);
            return new AnalysisResult
            {
                Groups = new List<ImageGroup>(),
                Skipped = true
            };
        }

        _logger.LogInformation("Starting VL analysis for studentId={StudentId}, imageCount={ImageCount}", studentId, imagePaths.Count);

        var imageDataList = await LoadImagesAsBase64Async(imagePaths);

        var prompt = BuildPrompt(imagePaths.Count);
        var requestBody = BuildRequestBody(prompt, imageDataList);

        var responseContent = await SendRequestWithRetryAsync(requestBody);

        var result = ParseResponse(responseContent, imagePaths.Count);
        result.Prompt = prompt;
        result.CompressedImages = imageDataList;
        return result;
    }

    private async Task<List<string>> LoadImagesAsBase64Async(List<string> imagePaths)
    {
        var results = new List<string>();
        for (int i = 0; i < imagePaths.Count; i++)
        {
            var path = imagePaths[i];
            try
            {
                using var stream = await _ossService.DownloadAsync(path);
                using var ms = new MemoryStream();
                await stream.CopyToAsync(ms);
                var bytes = ms.ToArray();

                var compressedBytes = CompressImage(bytes);
                var base64 = Convert.ToBase64String(compressedBytes);
                var mimeType = "image/jpeg"; // 压缩后统一为 JPEG
                results.Add($"data:{mimeType};base64,{base64}");
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Failed to load image {i} from OSS: {path}", ex);
            }
        }
        return results;
    }

    private static byte[] CompressImage(byte[] imageData)
    {
        using var image = SixLabors.ImageSharp.Image.Load(imageData);

        if (image.Width > MaxImageLongSide || image.Height > MaxImageLongSide)
        {
            image.Mutate(x => x.Resize(new ResizeOptions
            {
                Size = new SixLabors.ImageSharp.Size(MaxImageLongSide, MaxImageLongSide),
                Mode = ResizeMode.Max
            }));
        }

        using var ms = new MemoryStream();
        image.SaveAsJpeg(ms, new SixLabors.ImageSharp.Formats.Jpeg.JpegEncoder { Quality = 85 });
        return ms.ToArray();
    }

    private static string BuildPrompt(int totalImageCount)
    {
        var subjectList = string.Join("\n", SubjectConstants.DisplayNames.Select(kv => $"{kv.Key}={kv.Value}"));
        var gradeList = string.Join("\n", GradeConstants.DisplayNames.Select(kv => $"{kv.Key}={kv.Value}"));

        return $@"【任务说明】
你将看到学生上传的 {totalImageCount} 张图片。请分析这些图片，判断它们属于哪些错题，并将图片按""同一道错题""拆分为多个组。

【拆分原则】
- 属于同一道错题的多张图片（题目+解答、连续步骤、关联图等）必须放在同一组。
- 不同学科/不同题目的图片必须分到不同组。
- 拆分的并集必须覆盖全部 {totalImageCount} 张图片（索引从 0 开始），不能遗漏也不能重复。

【可选学科】
{subjectList}

【可选年级】
{gradeList}

【输出要求】
必须且只能返回一个 JSON 数组，不要包含任何其他文字说明。
JSON 格式示例（假设 3 张图片，其中前 2 张是同一道错题）：
[
  {{ ""imageIndices"": [0, 1], ""subject"": 1, ""grade"": 7, ""description"": ""语文现代文阅读"" }},
  {{ ""imageIndices"": [2],    ""subject"": 3, ""grade"": 7, ""description"": ""英语完形填空"" }}
]

【字段规则】
1. imageIndices: 整数数组，表示该组包含的图片原始索引（0-based）。所有组的 imageIndices 并集 = [0, {totalImageCount - 1}]。
2. subject: 学科编号（1-9）。
3. grade: 年级编号（1-12）。
4. description: 该组错题的一句话描述（不超过 50 字）。

【重要提示】
- 只能返回合法的 1-9 学科编号和 1-12 年级编号。
- 如果某张图片无法判断学科/年级，选择最可能的选项，不要返回 0。
- 返回的 JSON 必须是标准数组格式，确保可以正常解析。";
    }

    private string BuildRequestBody(string prompt, List<string> imageDataList)
    {
        var contentParts = new List<object>();

        contentParts.Add(new { type = "text", text = prompt });

        foreach (var dataUri in imageDataList)
        {
            contentParts.Add(new
            {
                type = "image_url",
                image_url = new { url = dataUri }
            });
        }

        var body = new
        {
            model = _options.Model,
            messages = new[]
            {
                new
                {
                    role = "user",
                    content = contentParts
                }
            },
            temperature = _options.Temperature,
            stream = false
        };

        return JsonSerializer.Serialize(body, new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        });
    }

    private async Task<string> SendRequestWithRetryAsync(string requestBody)
    {
        Exception? lastException = null;
        var client = _httpClientFactory.CreateClient("VlAnalyzer");
        client.Timeout = TimeSpan.FromSeconds(_options.RequestTimeoutSeconds);

        for (int attempt = 0; attempt <= _options.MaxRetries; attempt++)
        {
            if (attempt > 0)
            {
                _logger.LogInformation("Retrying VL analysis, attempt {Attempt}/{MaxRetries}", attempt, _options.MaxRetries);
                await Task.Delay(_options.RetryDelayMs * attempt);
            }

            try
            {

                var request = new HttpRequestMessage(HttpMethod.Post, $"{_options.ApiBaseUrl}/chat/completions");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
                request.Content = new StringContent(requestBody, Encoding.UTF8, "application/json");

                var response = await client.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    _logger.LogInformation("VL analysis API response: {Response}", content);
                    return content;
                }

                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("VL analysis API returned status {StatusCode}: {Error}", response.StatusCode, errorContent);

                if ((int)response.StatusCode >= 400 && (int)response.StatusCode < 500 && response.StatusCode != System.Net.HttpStatusCode.TooManyRequests)
                {
                    throw new InvalidOperationException($"VL API client error ({response.StatusCode}): {errorContent}");
                }

                lastException = new InvalidOperationException($"VL API returned {response.StatusCode}: {errorContent}");
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "VL analysis HTTP request failed, attempt {Attempt}", attempt + 1);
                lastException = ex;
            }
            catch (OperationCanceledException ex) when (ex.InnerException is TimeoutException)
            {
                _logger.LogWarning("VL analysis request timed out, attempt {Attempt}", attempt + 1);
                lastException = ex;
            }
            catch (OperationCanceledException)
            {
                throw; // 正常取消（非超时）不应重试，直接向上传播
            }
        }

        throw lastException ?? new InvalidOperationException("VL analysis failed after retries");
    }

    private AnalysisResult ParseResponse(string responseContent, int totalImageCount)
    {
        var result = new AnalysisResult
        {
            Groups = new List<ImageGroup>(),
            Skipped = false
        };

        try
        {
            var apiResponse = JsonSerializer.Deserialize<VlApiResponse>(responseContent, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
            });

            if (apiResponse?.Choices == null || apiResponse.Choices.Count == 0)
            {
                _logger.LogWarning("VL API returned empty choices");
                return result;
            }

            var content = apiResponse.Choices[0].Message?.Content;
            if (string.IsNullOrWhiteSpace(content))
            {
                _logger.LogWarning("VL API returned empty message content");
                return result;
            }

            result.RawResponse = content;

            var groups = TryParseGroups(content, totalImageCount);
            if (groups == null)
            {
                _logger.LogWarning("Failed to extract groups JSON from VL response: {Content}", content);
                return result;
            }

            result.Groups = groups;
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse VL API response");
        }

        return result;
    }

    private List<ImageGroup>? TryParseGroups(string content, int totalImageCount)
    {
        var startIdx = content.IndexOf('[');
        if (startIdx < 0) return null;

        var endIdx = content.LastIndexOf(']');
        if (endIdx < startIdx) return null;

        var jsonStr = content.Substring(startIdx, endIdx - startIdx + 1);

        var rawGroups = JsonSerializer.Deserialize<List<VlGroupDto>>(jsonStr, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        });

        if (rawGroups == null) return null;

        var groups = new List<ImageGroup>();
        var usedIndices = new HashSet<int>();
        foreach (var raw in rawGroups)
        {
            if (raw.ImageIndices == null || raw.ImageIndices.Count == 0) continue;
            var validIndices = raw.ImageIndices
                .Where(i => i >= 0 && i < totalImageCount)
                .Distinct()
                .ToList();
            if (validIndices.Count == 0) continue;
            if (validIndices.Any(i => usedIndices.Contains(i))) continue;

            foreach (var i in validIndices) usedIndices.Add(i);

            var subject = raw.Subject > 0 && raw.Subject <= 9 ? raw.Subject : 1;
            var grade = raw.Grade > 0 && raw.Grade <= 12 ? raw.Grade : 7;

            groups.Add(new ImageGroup
            {
                ImageIndices = validIndices,
                Subject = subject,
                Grade = grade,
                Description = raw.Description
            });
        }

        if (groups.Count == 0)
        {
            if (rawGroups.Count > 0)
                _logger.LogWarning("All {RawCount} groups from VL response were filtered out (invalid indices or duplicates)", rawGroups.Count);
            return null;
        }

        if (usedIndices.Count < totalImageCount)
            _logger.LogWarning("VL analysis groups cover {CoveredCount}/{TotalCount} images, some images are not assigned to any group", usedIndices.Count, totalImageCount);

        return groups;
    }

    private class VlApiResponse
    {
        [JsonPropertyName("choices")]
        public List<VlChoice>? Choices { get; set; }
    }

    private class VlChoice
    {
        [JsonPropertyName("message")]
        public VlMessage? Message { get; set; }
    }

    private class VlMessage
    {
        [JsonPropertyName("content")]
        [JsonConverter(typeof(MessageContentConverter))]
        public string? Content { get; set; }
    }

    /// <summary>
    /// Handles both string and array formats for the message content field.
    /// Some VL models return content as a plain string, others as an array of content parts.
    /// </summary>
    private class MessageContentConverter : JsonConverter<string?>
    {
        public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String)
            {
                return reader.GetString();
            }

            if (reader.TokenType == JsonTokenType.StartArray)
            {
                using var doc = JsonDocument.ParseValue(ref reader);
                foreach (var element in doc.RootElement.EnumerateArray())
                {
                    if (element.TryGetProperty("type", out var typeProp) &&
                        typeProp.GetString() == "text" &&
                        element.TryGetProperty("text", out var textProp))
                    {
                        return textProp.GetString();
                    }
                }

                // Fallback: concatenate plain string elements
                var texts = new List<string>();
                foreach (var element in doc.RootElement.EnumerateArray())
                {
                    if (element.ValueKind == JsonValueKind.String)
                    {
                        var text = element.GetString();
                        if (!string.IsNullOrEmpty(text)) texts.Add(text);
                    }
                }
                return texts.Count > 0 ? string.Join("\n", texts) : null;
            }

            reader.Skip();
            return null;
        }

        public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
        {
            writer.WriteStringValue(value);
        }
    }

    private class VlGroupDto
    {
        [JsonPropertyName("imageIndices")]
        public List<int>? ImageIndices { get; set; }

        [JsonPropertyName("subject")]
        public int Subject { get; set; }

        [JsonPropertyName("grade")]
        public int Grade { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }
    }
}
