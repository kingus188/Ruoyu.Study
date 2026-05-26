using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Host.Services;

public class VlUploadAnalyzer : IUploadAnalyzer
{
    private readonly IOssService _ossService;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly VlAnalyzerOptions _options;
    private readonly ILogger<VlUploadAnalyzer> _logger;

    private static readonly Dictionary<int, string> SubjectNames = new()
    {
        { 1, "语文" }, { 2, "数学" }, { 3, "英语" },
        { 4, "物理" }, { 5, "化学" }, { 6, "生物" },
        { 7, "历史" }, { 8, "地理" }, { 9, "政治" }
    };

    private static readonly Dictionary<int, string> GradeNames = new()
    {
        { 1, "一年级" }, { 2, "二年级" }, { 3, "三年级" },
        { 4, "四年级" }, { 5, "五年级" }, { 6, "六年级" },
        { 7, "初一" }, { 8, "初二" }, { 9, "初三" },
        { 10, "高一" }, { 11, "高二" }, { 12, "高三" }
    };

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

    public async Task<AnalysisResult> AnalyzeAsync(string studentId, List<string> imagePaths)
    {
        if (!_options.Enabled || string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            _logger.LogDebug("VL analyzer is disabled or API key is not configured");
            return new AnalysisResult
            {
                Classification = UploadClassification.Mistake,
                Subject = 0,
                Grade = 0
            };
        }

        if (imagePaths == null || imagePaths.Count == 0)
        {
            _logger.LogWarning("No image paths provided for analysis");
            return new AnalysisResult
            {
                Classification = UploadClassification.Mistake,
                Subject = 0,
                Grade = 0
            };
        }

        var imagesToAnalyze = imagePaths.Take(_options.MaxImagesPerRequest).ToList();

        try
        {
            var imageDataList = await LoadImagesAsBase64Async(imagesToAnalyze);

            var prompt = BuildPrompt();
            var requestBody = BuildRequestBody(prompt, imageDataList);

            var responseContent = await SendRequestWithRetryAsync(requestBody);

            return ParseResponse(responseContent);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "VL analysis failed for student {StudentId} with {ImageCount} images", studentId, imagesToAnalyze.Count);
            return new AnalysisResult
            {
                Classification = UploadClassification.Mistake,
                Subject = 0,
                Grade = 0
            };
        }
    }

    private async Task<List<string>> LoadImagesAsBase64Async(List<string> imagePaths)
    {
        var results = new List<string>();
        foreach (var path in imagePaths)
        {
            try
            {
                using var stream = await _ossService.DownloadAsync(path);
                using var ms = new MemoryStream();
                await stream.CopyToAsync(ms);
                var bytes = ms.ToArray();
                var base64 = Convert.ToBase64String(bytes);
                var mimeType = GetMimeType(path);
                results.Add($"data:{mimeType};base64,{base64}");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to load image from OSS: {Path}", path);
            }
        }
        return results;
    }

    private static string GetMimeType(string path)
    {
        var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        return ext switch
        {
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".bmp" => "image/bmp",
            _ => "image/jpeg"
        };
    }

    private static string BuildPrompt()
    {
        var subjectList = string.Join("、", SubjectNames.Values);
        var gradeList = string.Join("、", GradeNames.Values);

        return $@"请分析这些学生上传的图片，判断它们属于哪个学科和年级。

可选学科：{subjectList}
可选年级：{gradeList}

请严格按照以下JSON格式返回结果，不要返回任何其他内容：
{{""subject"":1,""grade"":7,""type"":""mistake""}}

字段说明：
- subject：学科编号（1=语文, 2=数学, 3=英语, 4=物理, 5=化学, 6=生物, 7=历史, 8=地理, 9=政治）
- grade：年级编号（1-6=小学1-6年级, 7=初一, 8=初二, 9=初三, 10=高一, 11=高二, 12=高三）
- type：类型，目前固定为 ""mistake""（错题）

如果无法确定学科或年级，对应字段设为0。";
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
            max_tokens = _options.MaxTokens,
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

        for (int attempt = 0; attempt <= _options.MaxRetries; attempt++)
        {
            if (attempt > 0)
            {
                _logger.LogInformation("Retrying VL analysis, attempt {Attempt}/{MaxRetries}", attempt, _options.MaxRetries);
                await Task.Delay(_options.RetryDelayMs * attempt);
            }

            try
            {
                var client = _httpClientFactory.CreateClient("VlAnalyzer");
                client.Timeout = TimeSpan.FromSeconds(_options.RequestTimeoutSeconds);

                var request = new HttpRequestMessage(HttpMethod.Post, $"{_options.ApiBaseUrl}/chat/completions");
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
                request.Content = new StringContent(requestBody, Encoding.UTF8, "application/json");

                var response = await client.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    var content = await response.Content.ReadAsStringAsync();
                    _logger.LogDebug("VL analysis API response: {Response}", content);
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
            catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
            {
                _logger.LogWarning("VL analysis request timed out, attempt {Attempt}", attempt + 1);
                lastException = ex;
            }
        }

        throw lastException ?? new InvalidOperationException("VL analysis failed after retries");
    }

    private AnalysisResult ParseResponse(string responseContent)
    {
        var result = new AnalysisResult
        {
            Classification = UploadClassification.Mistake,
            Subject = 0,
            Grade = 0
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

            var jsonStr = ExtractJson(content);
            if (jsonStr == null)
            {
                _logger.LogWarning("Failed to extract JSON from VL response: {Content}", content);
                return result;
            }

            var parsed = JsonSerializer.Deserialize<VlClassificationResult>(jsonStr);
            if (parsed == null)
            {
                _logger.LogWarning("Failed to parse VL classification result: {Json}", jsonStr);
                return result;
            }

            if (parsed.Subject > 0 && parsed.Subject <= 9)
            {
                result.Subject = parsed.Subject;
            }

            if (parsed.Grade > 0 && parsed.Grade <= 12)
            {
                result.Grade = parsed.Grade;
            }

            if (!string.IsNullOrWhiteSpace(parsed.Type) &&
                parsed.Type.Equals("homework", StringComparison.OrdinalIgnoreCase))
            {
                result.Classification = UploadClassification.Homework;
            }
            else
            {
                result.Classification = UploadClassification.Mistake;
            }

            _logger.LogInformation(
                "VL analysis result: classification={Classification}, subject={Subject}({SubjectName}), grade={Grade}({GradeName})",
                result.Classification,
                result.Subject, SubjectNames.GetValueOrDefault(result.Subject, "未知"),
                result.Grade, GradeNames.GetValueOrDefault(result.Grade, "未知"));
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse VL API response");
        }

        return result;
    }

    private static string? ExtractJson(string content)
    {
        var startIdx = content.IndexOf('{');
        if (startIdx < 0) return null;

        var endIdx = content.LastIndexOf('}');
        if (endIdx < startIdx) return null;

        return content.Substring(startIdx, endIdx - startIdx + 1);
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
        public string? Content { get; set; }
    }

    private class VlClassificationResult
    {
        [JsonPropertyName("subject")]
        public int Subject { get; set; }

        [JsonPropertyName("grade")]
        public int Grade { get; set; }

        [JsonPropertyName("type")]
        public string? Type { get; set; }
    }
}
