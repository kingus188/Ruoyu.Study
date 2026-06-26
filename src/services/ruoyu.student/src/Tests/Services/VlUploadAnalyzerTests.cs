using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Host.Services.VlImageAnalysis;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

public class VlUploadAnalyzerTests
{
    private readonly Mock<IOssService> _ossService;
    private readonly Mock<IHttpClientFactory> _httpClientFactory;
    private readonly VlAnalyzerOptions _options;
    private readonly Mock<ILogger<VlUploadAnalyzer>> _logger;

    public VlUploadAnalyzerTests()
    {
        _ossService = new Mock<IOssService>();
        _httpClientFactory = new Mock<IHttpClientFactory>();
        _options = new VlAnalyzerOptions
        {
            ApiKey = "test-key",
            Model = "test-model",
            ApiBaseUrl = "http://localhost:8000",
            Temperature = 0.1,
            RequestTimeoutSeconds = 30,
            MaxRetries = 0,
            RetryDelayMs = 0
        };
        _logger = new Mock<ILogger<VlUploadAnalyzer>>();

        // Default: return a valid small JPEG from OSS
        _ossService.Setup(x => x.DownloadAsync(It.IsAny<string>()))
            .ReturnsAsync(() =>
            {
                using var image = new Image<Rgba32>(100, 100);
                var ms = new MemoryStream();
                image.SaveAsJpeg(ms);
                ms.Position = 0;
                return ms;
            });
    }

    private VlUploadAnalyzer CreateAnalyzer(HttpResponseMessage httpResponse)
    {
        var handler = new MockHttpMessageHandler(httpResponse);
        var httpClient = new HttpClient(handler);
        _httpClientFactory.Setup(x => x.CreateClient("VlAnalyzer"))
            .Returns(httpClient);

        return new VlUploadAnalyzer(
            _ossService.Object,
            _httpClientFactory.Object,
            Options.Create(_options),
            _logger.Object);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenContentIsString_ShouldParseGroups()
    {
        // Arrange - simulate the actual API response format (content as plain string)
        var apiResponse = @"{
            ""id"": ""test-id"",
            ""choices"": [{
                ""finish_reason"": ""stop"",
                ""index"": 0,
                ""message"": {
                    ""content"": ""[\n  { \""imageIndices\"": [0], \""subject\"": 3, \""grade\"": 8, \""description\"": \""英语音标与词汇练习\"" },\n  { \""imageIndices\"": [1], \""subject\"": 3, \""grade\"": 9, \""description\"": \""英语动物主题阅读理解\"" }\n]"",
                    ""role"": ""assistant""
                }
            }],
            ""model"": ""mimo-v2-5"",
            ""object"": ""chat.completion""
        }";

        var analyzer = CreateAnalyzer(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(apiResponse, Encoding.UTF8, "application/json")
        });

        // Act
        var result = await analyzer.AnalyzeAsync("student-1", new List<string> { "img1.jpg", "img2.jpg" });

        // Assert
        Assert.False(result.Skipped);
        Assert.Equal(2, result.Groups.Count);
        Assert.Equal(new List<int> { 0 }, result.Groups[0].ImageIndices);
        Assert.Equal(3, result.Groups[0].Subject);
        Assert.Equal(8, result.Groups[0].Grade);
        Assert.Equal("英语音标与词汇练习", result.Groups[0].Description);
        Assert.Equal(new List<int> { 1 }, result.Groups[1].ImageIndices);
        Assert.Equal(3, result.Groups[1].Subject);
        Assert.Equal(9, result.Groups[1].Grade);
        Assert.NotNull(result.Prompt);
        Assert.Contains("任务说明", result.Prompt);
        Assert.Equal(2, result.CompressedImages.Count);
        Assert.All(result.CompressedImages, img => Assert.StartsWith("data:image/jpeg;base64,", img));
    }

    [Fact]
    public async Task AnalyzeAsync_WhenContentIsArray_ShouldParseGroups()
    {
        // Arrange - simulate content as array of content parts (common in some VL models)
        var apiResponse = @"{
            ""id"": ""test-id"",
            ""choices"": [{
                ""finish_reason"": ""stop"",
                ""index"": 0,
                ""message"": {
                    ""content"": [
                        {""type"": ""text"", ""text"": ""[\n  { \""imageIndices\"": [0, 1], \""subject\"": 1, \""grade\"": 7, \""description\"": \""语文阅读理解\"" }\n]""}
                    ],
                    ""role"": ""assistant""
                }
            }],
            ""model"": ""test-vl-model"",
            ""object"": ""chat.completion""
        }";

        var analyzer = CreateAnalyzer(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(apiResponse, Encoding.UTF8, "application/json")
        });

        // Act
        var result = await analyzer.AnalyzeAsync("student-1", new List<string> { "img1.jpg", "img2.jpg" });

        // Assert
        Assert.False(result.Skipped);
        Assert.Single(result.Groups);
        Assert.Equal(new List<int> { 0, 1 }, result.Groups[0].ImageIndices);
        Assert.Equal(1, result.Groups[0].Subject);
        Assert.Equal(7, result.Groups[0].Grade);
        Assert.Equal("语文阅读理解", result.Groups[0].Description);
        Assert.NotNull(result.Prompt);
        Assert.Equal(2, result.CompressedImages.Count);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenContentIsNull_ShouldReturnEmptyGroups()
    {
        // Arrange
        var apiResponse = @"{
            ""id"": ""test-id"",
            ""choices"": [{
                ""finish_reason"": ""stop"",
                ""index"": 0,
                ""message"": {
                    ""content"": null,
                    ""role"": ""assistant""
                }
            }],
            ""model"": ""test-vl-model"",
            ""object"": ""chat.completion""
        }";

        var analyzer = CreateAnalyzer(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(apiResponse, Encoding.UTF8, "application/json")
        });

        // Act
        var result = await analyzer.AnalyzeAsync("student-1", new List<string> { "img1.jpg" });

        // Assert
        Assert.Empty(result.Groups);
        Assert.False(result.Skipped);
        Assert.NotNull(result.Prompt);
        Assert.Single(result.CompressedImages);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenContentIsEmptyString_ShouldReturnEmptyGroups()
    {
        // Arrange
        var apiResponse = @"{
            ""id"": ""test-id"",
            ""choices"": [{
                ""finish_reason"": ""stop"",
                ""index"": 0,
                ""message"": {
                    ""content"": """",
                    ""role"": ""assistant""
                }
            }],
            ""model"": ""test-vl-model"",
            ""object"": ""chat.completion""
        }";

        var analyzer = CreateAnalyzer(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(apiResponse, Encoding.UTF8, "application/json")
        });

        // Act
        var result = await analyzer.AnalyzeAsync("student-1", new List<string> { "img1.jpg" });

        // Assert
        Assert.Empty(result.Groups);
        Assert.NotNull(result.Prompt);
        Assert.Single(result.CompressedImages);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenContentIsArrayWithMultipleTextParts_ShouldUseFirstTextPart()
    {
        // Arrange - some models return multiple text parts in the array
        var apiResponse = @"{
            ""id"": ""test-id"",
            ""choices"": [{
                ""finish_reason"": ""stop"",
                ""index"": 0,
                ""message"": {
                    ""content"": [
                        {""type"": ""text"", ""text"": ""[\n  { \""imageIndices\"": [0], \""subject\"": 2, \""grade\"": 10, \""description\"": \""数学函数题\"" }\n]""},
                        {""type"": ""text"", ""text"": ""additional notes""}
                    ],
                    ""role"": ""assistant""
                }
            }],
            ""model"": ""test-vl-model"",
            ""object"": ""chat.completion""
        }";

        var analyzer = CreateAnalyzer(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(apiResponse, Encoding.UTF8, "application/json")
        });

        // Act
        var result = await analyzer.AnalyzeAsync("student-1", new List<string> { "img1.jpg" });

        // Assert
        Assert.Single(result.Groups);
        Assert.Equal(2, result.Groups[0].Subject);
        Assert.Equal(10, result.Groups[0].Grade);
        Assert.Equal("数学函数题", result.Groups[0].Description);
        Assert.NotNull(result.Prompt);
        Assert.Single(result.CompressedImages);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenContentIsArrayWithNoTextType_ShouldReturnEmptyGroups()
    {
        // Arrange - array content but no element with type=text
        var apiResponse = @"{
            ""id"": ""test-id"",
            ""choices"": [{
                ""finish_reason"": ""stop"",
                ""index"": 0,
                ""message"": {
                    ""content"": [
                        {""type"": ""image_url"", ""url"": ""data:image/jpeg;base64,abc""}
                    ],
                    ""role"": ""assistant""
                }
            }],
            ""model"": ""test-vl-model"",
            ""object"": ""chat.completion""
        }";

        var analyzer = CreateAnalyzer(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(apiResponse, Encoding.UTF8, "application/json")
        });

        // Act
        var result = await analyzer.AnalyzeAsync("student-1", new List<string> { "img1.jpg" });

        // Assert
        Assert.Empty(result.Groups);
        Assert.NotNull(result.Prompt);
        Assert.Single(result.CompressedImages);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenOverlappingIndices_ShouldRemoveOverlapKeepRest()
    {
        // Arrange - Group 0 uses [0,1], Group 1 uses [1,2] -> Group 1 keeps [2] after removing overlap
        var apiResponse = @"{
            ""id"": ""test-id"",
            ""choices"": [{
                ""finish_reason"": ""stop"",
                ""index"": 0,
                ""message"": {
                    ""content"": ""[\n  { \""imageIndices\"": [0, 1], \""subject\"": 1, \""grade\"": 7, \""description\"": \""语文阅读\"" },\n  { \""imageIndices\"": [1, 2], \""subject\"": 2, \""grade\"": 8, \""description\"": \""数学计算\"" }\n]"",
                    ""role"": ""assistant""
                }
            }],
            ""model"": ""test-vl-model"",
            ""object"": ""chat.completion""
        }";

        var analyzer = CreateAnalyzer(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(apiResponse, Encoding.UTF8, "application/json")
        });

        // Act
        var result = await analyzer.AnalyzeAsync("student-1", new List<string> { "img1.jpg", "img2.jpg", "img3.jpg" });

        // Assert
        Assert.Equal(2, result.Groups.Count);
        // Group 0 keeps all its indices
        Assert.Equal(new List<int> { 0, 1 }, result.Groups[0].ImageIndices);
        Assert.Equal(1, result.Groups[0].Subject);
        // Group 1 has index 1 removed (overlapping with Group 0), keeps index 2
        Assert.Equal(new List<int> { 2 }, result.Groups[1].ImageIndices);
        Assert.Equal(2, result.Groups[1].Subject);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenAllIndicesOverlap_ShouldSkipGroup()
    {
        // Arrange - Group 0 uses [0], Group 1 uses [0] -> Group 1 is fully skipped
        var apiResponse = @"{
            ""id"": ""test-id"",
            ""choices"": [{
                ""finish_reason"": ""stop"",
                ""index"": 0,
                ""message"": {
                    ""content"": ""[\n  { \""imageIndices\"": [0], \""subject\"": 1, \""grade\"": 7, \""description\"": \""语文阅读\"" },\n  { \""imageIndices\"": [0], \""subject\"": 2, \""grade\"": 8, \""description\"": \""数学计算\"" }\n]"",
                    ""role"": ""assistant""
                }
            }],
            ""model"": ""test-vl-model"",
            ""object"": ""chat.completion""
        }";

        var analyzer = CreateAnalyzer(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(apiResponse, Encoding.UTF8, "application/json")
        });

        // Act
        var result = await analyzer.AnalyzeAsync("student-1", new List<string> { "img1.jpg" });

        // Assert - only Group 0 is kept, Group 1 is skipped (all indices overlap)
        Assert.Single(result.Groups);
        Assert.Equal(new List<int> { 0 }, result.Groups[0].ImageIndices);
        Assert.Equal(1, result.Groups[0].Subject);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenContentIsEmptyWithFinishReasonContentFilter_ShouldSaveRawResponse()
    {
        // Arrange — simulate safety filter blocking output (finish_reason="content_filter")
        var apiResponse = @"{
            ""id"": ""test-id"",
            ""choices"": [{
                ""finish_reason"": ""content_filter"",
                ""index"": 0,
                ""message"": {
                    ""content"": """",
                    ""role"": ""assistant""
                }
            }],
            ""model"": ""test-vl-model"",
            ""object"": ""chat.completion""
        }";

        var analyzer = CreateAnalyzer(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(apiResponse, Encoding.UTF8, "application/json")
        });

        // Act
        var result = await analyzer.AnalyzeAsync("student-1", new List<string> { "img1.jpg" });

        // Assert — empty content should result in empty groups, but raw response should be saved
        Assert.Empty(result.Groups);
        Assert.False(result.Skipped);
        Assert.NotNull(result.Prompt);
        Assert.Single(result.CompressedImages);
        // Raw response should be saved so admin can investigate
        Assert.NotNull(result.RawResponse);
        Assert.Contains("content_filter", result.RawResponse);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenContentIsNullWithFinishReasonLength_ShouldSaveRawResponse()
    {
        // Arrange — simulate max_tokens too low, model generates 0 tokens (finish_reason="length")
        var apiResponse = @"{
            ""id"": ""test-id"",
            ""choices"": [{
                ""finish_reason"": ""length"",
                ""index"": 0,
                ""message"": {
                    ""content"": null,
                    ""role"": ""assistant""
                }
            }],
            ""model"": ""test-vl-model"",
            ""object"": ""chat.completion""
        }";

        var analyzer = CreateAnalyzer(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(apiResponse, Encoding.UTF8, "application/json")
        });

        // Act
        var result = await analyzer.AnalyzeAsync("student-1", new List<string> { "img1.jpg" });

        // Assert
        Assert.Empty(result.Groups);
        Assert.False(result.Skipped);
        Assert.NotNull(result.RawResponse); // Full response saved for debugging
        Assert.Contains("length", result.RawResponse);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenContentIsEmptyStringWithStopReason_ShouldHandleGracefully()
    {
        // Arrange — finish_reason="stop" but content is empty string (API anomaly)
        var apiResponse = @"{
            ""id"": ""test-id"",
            ""choices"": [{
                ""finish_reason"": ""stop"",
                ""index"": 0,
                ""message"": {
                    ""content"": """",
                    ""role"": ""assistant""
                }
            }],
            ""model"": ""test-vl-model"",
            ""object"": ""chat.completion""
        }";

        var analyzer = CreateAnalyzer(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(apiResponse, Encoding.UTF8, "application/json")
        });

        // Act
        var result = await analyzer.AnalyzeAsync("student-1", new List<string> { "img1.jpg" });

        // Assert
        Assert.Empty(result.Groups);
        Assert.False(result.Skipped);
        Assert.NotNull(result.RawResponse);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenContentIsArrayWithContentPropertyInsteadOfText_ShouldParseGroups()
    {
        // Arrange — some proxy APIs use "content" property instead of "text" in array elements
        var apiResponse = @"{
            ""id"": ""test-id"",
            ""choices"": [{
                ""finish_reason"": ""stop"",
                ""index"": 0,
                ""message"": {
                    ""content"": [
                        {""type"": ""text"", ""content"": ""[\n  { \""imageIndices\"": [0], \""subject\"": 3, \""grade\"": 9, \""description\"": \""英语阅读理解\"" }\n]""}
                    ],
                    ""role"": ""assistant""
                }
            }],
            ""model"": ""test-vl-model"",
            ""object"": ""chat.completion""
        }";

        var analyzer = CreateAnalyzer(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(apiResponse, Encoding.UTF8, "application/json")
        });

        // Act
        var result = await analyzer.AnalyzeAsync("student-1", new List<string> { "img1.jpg" });

        // Assert — should handle array with "content" property (fallback strategy)
        Assert.Single(result.Groups);
        Assert.Equal(3, result.Groups[0].Subject);
        Assert.Equal("英语阅读理解", result.Groups[0].Description);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenChoicesArrayIsEmpty_ShouldReturnEmptyGroups()
    {
        // Arrange — API returns 200 with empty choices array
        var apiResponse = @"{
            ""id"": ""test-id"",
            ""choices"": [],
            ""model"": ""test-vl-model"",
            ""object"": ""chat.completion""
        }";

        var analyzer = CreateAnalyzer(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(apiResponse, Encoding.UTF8, "application/json")
        });

        // Act
        var result = await analyzer.AnalyzeAsync("student-1", new List<string> { "img1.jpg" });

        // Assert
        Assert.Empty(result.Groups);
        Assert.False(result.Skipped);
    }

    [Fact]
    public async Task AnalyzeAsync_WhenFinishReasonIsMissing_ShouldDefaultToUnknown()
    {
        // Arrange — Some API versions don't include finish_reason in choices
        var apiResponse = @"{
            ""id"": ""test-id"",
            ""choices"": [{
                ""index"": 0,
                ""message"": {
                    ""content"": ""[\n  { \""imageIndices\"": [0], \""subject\"": 3, \""grade\"": 9, \""description\"": \""英语阅读理解\"" }\n]"",
                    ""role"": ""assistant""
                }
            }],
            ""model"": ""test-vl-model"",
            ""object"": ""chat.completion""
        }";

        var analyzer = CreateAnalyzer(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(apiResponse, Encoding.UTF8, "application/json")
        });

        // Act
        var result = await analyzer.AnalyzeAsync("student-1", new List<string> { "img1.jpg" });

        // Assert — should handle missing finish_reason gracefully
        Assert.Single(result.Groups);
        Assert.Equal("英语阅读理解", result.Groups[0].Description);
    }

    [Fact]
    public async Task AnalyzeAsync_RequestBody_ShouldIncludeMaxTokens()
    {
        // Arrange — see HumanReview HR-05: request body must include max_tokens
        // for reasoning VL models (mimo-v2.5, step-3.7-flash) so their internal
        // reasoning_content does not exhaust the token budget and leave content empty.
        var handler = new CapturingHttpMessageHandler();
        var httpClient = new HttpClient(handler);
        _httpClientFactory.Setup(x => x.CreateClient("VlAnalyzer")).Returns(httpClient);
        var analyzer = new VlUploadAnalyzer(
            _ossService.Object,
            _httpClientFactory.Object,
            Options.Create(_options),
            _logger.Object);

        // Act
        await analyzer.AnalyzeAsync("student-1", new List<string> { "img1.jpg" });

        // Assert
        Assert.NotNull(handler.CapturedRequestBody);
        using var doc = System.Text.Json.JsonDocument.Parse(handler.CapturedRequestBody!);
        Assert.True(doc.RootElement.TryGetProperty("max_tokens", out var maxTokensProp),
            "request body must include max_tokens for reasoning VL models (mimo, stepfun)");
        Assert.Equal(4096, maxTokensProp.GetInt32());
    }

    /// <summary>
    /// Captures the outgoing request body so the max_tokens test can assert
    /// the JSON shape. Mirrors the same helper used in the Mistake service tests.
    /// </summary>
    private class CapturingHttpMessageHandler : HttpMessageHandler
    {
        public string? CapturedRequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.Content != null)
            {
                CapturedRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
            }
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(@"{
                    ""choices"": [{
                        ""finish_reason"": ""stop"",
                        ""index"": 0,
                        ""message"": { ""role"": ""assistant"", ""content"": ""[]"" }
                    }]
                }", Encoding.UTF8, "application/json")
            };
        }
    }

    /// <summary>
    /// Mock HttpMessageHandler that returns a predefined response.
    /// </summary>
    private class MockHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpResponseMessage _response;

        public MockHttpMessageHandler(HttpResponseMessage response)
        {
            _response = response;
        }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(_response);
        }
    }
}
