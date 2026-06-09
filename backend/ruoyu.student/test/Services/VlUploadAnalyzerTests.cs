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
