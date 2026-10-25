using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class AiTutorModelTests
{
    private const string Chat = "/api/ai-tutor/tutoring/chat";
    private const string Recognize = "/api/ai-tutor/problems/recognize";
    private const string Solve = "/api/ai-tutor/problems/solve";
    private const string Models = "/api/ai-tutor/models";
    private const string Messages = "\"messages\":[{\"role\":\"user\",\"content\":\"input-canary\"}]";

    private static HttpRequestMessage Post(string path, string body, bool token = true)
    {
        var r = new HttpRequestMessage(HttpMethod.Post, path) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        if (token) r.Headers.Authorization = new("Bearer", AiTutorFactory.Token());
        return r;
    }

    private static HttpRequestMessage Get(string path, bool token = true)
    {
        var r = new HttpRequestMessage(HttpMethod.Get, path);
        if (token) r.Headers.Authorization = new("Bearer", AiTutorFactory.Token());
        return r;
    }

    [Theory]
    [InlineData("{\"model\":\"qwen\"," + Messages + "}", "{" + Messages + ",\"model\":\"qwen\"}")]
    [InlineData("{\"reasoning\":true,\"model\":\"doubao-2\"," + Messages + "}", "{" + Messages + ",\"reasoning\":true,\"model\":\"doubao-2\"}")]
    [InlineData("{" + Messages + "}", "{" + Messages + "}")]
    public async Task ChatForwardsAnOptionalModelIdAfterMessagesAsync(string body, string projected)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("答案", media: "text/plain"));
        using var r = Post(Chat, body); using var response = await client.SendAsync(r);
        Assert.Equal(200, (int)response.StatusCode);
        Assert.Equal(projected, Assert.Single(f.Handler.Calls).Body);
    }

    [Theory]
    [InlineData(Recognize, "{\"text\":\"1+1\",\"model\":\"qwen\",\"extra\":1}", "{\"text\":\"1+1\",\"model\":\"qwen\"}")]
    [InlineData(Solve, "{\"subject\":\"数学\",\"question\":\"1+1\",\"model\":\"qwen\"}", "{\"subject\":\"\\u6570\\u5b66\",\"question\":\"1+1\",\"model\":\"qwen\"}")]
    public async Task RecognizeAndSolveForwardAnOptionalModelIdAsync(string path, string body, string projected)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        using var r = Post(path, body); using var response = await client.SendAsync(r);
        Assert.Equal(200, (int)response.StatusCode);
        Assert.Equal(projected, Assert.Single(f.Handler.Calls).Body);
    }

    [Theory]
    [InlineData("\"Qwen\"")] [InlineData("\"\"")] [InlineData("\"a b\"")] [InlineData("\"-qwen\"")] [InlineData("\"qwen\\n\"")]
    [InlineData("\"abcdefghijklmnopqrstuvwxyz0123456\"")] [InlineData("1")] [InlineData("null")] [InlineData("{}")]
    public async Task InvalidModelIdsAreRejectedBeforeUpstreamAsync(string model)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        foreach (var (path, rest) in new[] { (Chat, Messages), (Recognize, "\"text\":\"1+1\""), (Solve, "\"subject\":\"\",\"question\":\"1+1\"") })
        {
            using var r = Post(path, "{\"model\":" + model + "," + rest + "}"); using var response = await client.SendAsync(r);
            Assert.Equal(400, (int)response.StatusCode);
        }
        Assert.Empty(f.Handler.Calls);
    }

    [Theory]
    [InlineData(Chat, "{\"model\":\"glm\"," + Messages + "}")]
    [InlineData(Recognize, "{\"text\":\"1+1\",\"model\":\"glm\"}")]
    [InlineData(Solve, "{\"subject\":\"\",\"question\":\"1+1\",\"model\":\"glm\"}")]
    public async Task ProviderModelUnavailableIsReturnedAsIsAsync(string path, string body)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("{\"error\":{\"code\":\"MODEL_UNAVAILABLE\",\"message\":\"所选模型不可用\",\"detail\":\"private-canary\"}}", 400));
        using var r = Post(path, body); using var response = await client.SendAsync(r);
        Assert.Equal(400, (int)response.StatusCode);
        var text = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("canary", text);
        using var json = JsonDocument.Parse(text);
        Assert.Equal("MODEL_UNAVAILABLE", json.RootElement.GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task ModelListForwardsOnlyIdsAndLabelsAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response("{\"models\":[{\"id\":\"qwen\",\"label\":\"通义 VL\",\"baseURL\":\"https://url-canary\",\"apiKey\":\"key-canary\"},{\"id\":\"doubao\",\"label\":\"豆包\"}],\"extra\":\"canary\"}"));
        using var r = Get(Models); using var response = await client.SendAsync(r);
        Assert.Equal(200, (int)response.StatusCode);
        Assert.True(response.Headers.CacheControl!.NoStore);
        Assert.Equal("{\"models\":[{\"id\":\"qwen\",\"label\":\"通义 VL\"},{\"id\":\"doubao\",\"label\":\"豆包\"}]}", await response.Content.ReadAsStringAsync());
        var call = Assert.Single(f.Handler.Calls);
        Assert.Equal("https://provider.example.test/prefix/api/v1/models", call.Uri.AbsoluteUri);
        Assert.Equal(HttpMethod.Get, call.Original.Method);
        Assert.Equal(new[] { "Accept" }, call.Headers.Keys);
    }

    [Fact]
    public async Task ModelListRequiresLoginAndConfigurationAsync()
    {
        using (var f = new AiTutorFactory())
        using (var client = f.CreateClient())
        {
            using var r = Get(Models, token: false); using var response = await client.SendAsync(r);
            Assert.Equal(401, (int)response.StatusCode); Assert.Empty(f.Handler.Calls);
        }
        using (var f = new AiTutorFactory { Url = null })
        using (var client = f.CreateClient())
        {
            using var r = Get(Models); using var response = await client.SendAsync(r);
            Assert.Equal(503, (int)response.StatusCode); Assert.Empty(f.Handler.Calls);
        }
    }

    [Theory]
    [InlineData("{\"error\":{\"code\":\"NOT_FOUND\",\"message\":\"接口不存在\"}}", 404, "application/json")]
    [InlineData("{\"models\":[{\"id\":\"Qwen\",\"label\":\"x\"}]}", 200, "application/json")]
    [InlineData("{\"models\":[{\"id\":\"qwen\"}]}", 200, "application/json")]
    [InlineData("{\"models\":{}}", 200, "application/json")]
    [InlineData("[]", 200, "application/json")]
    [InlineData("{\"models\":[]}", 200, "text/html")]
    [InlineData("not json", 200, "application/json")]
    public async Task UnusableModelListsBecomeSafeUpstreamErrorsAsync(string body, int status, string media)
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response(body, status, media));
        using var r = Get(Models); using var response = await client.SendAsync(r);
        Assert.Equal(502, (int)response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("AI_TUTOR_UPSTREAM_ERROR", json.RootElement.GetProperty("error").GetProperty("code").GetString());
    }

    [Fact]
    public async Task ModelListLimitsCountAndLabelLengthAsync()
    {
        using var f = new AiTutorFactory(); using var client = f.CreateClient();
        var many = "{\"models\":[" + string.Join(",", Enumerable.Range(0, 51).Select(i => $"{{\"id\":\"m{i}\",\"label\":\"m\"}}")) + "]}";
        var longLabel = "{\"models\":[{\"id\":\"qwen\",\"label\":\"" + new string('长', 61) + "\"}]}";
        var edge = "{\"models\":[{\"id\":\"qwen\",\"label\":\"" + new string('长', 60) + "\"}]}";
        foreach (var (body, expected) in new[] { (many, 502), (longLabel, 502), (edge, 200) })
        {
            f.Handler.Respond = (_, _) => Task.FromResult(AiTutorFactory.Response(body));
            using var r = Get(Models); using var response = await client.SendAsync(r);
            Assert.Equal(expected, (int)response.StatusCode);
        }
    }
}
