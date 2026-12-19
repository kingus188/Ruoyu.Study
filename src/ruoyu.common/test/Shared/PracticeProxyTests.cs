using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Ruoyu.Study.MistakeBff.HttpClients;
using Xunit;

namespace Ruoyu.Study.BoundaryTests;

public sealed class PracticeProxyTests
{
    private sealed class Downstream : HttpMessageHandler, IHttpClientFactory
    {
        public int Calls;
        public JsonElement Payload;
        public HttpClient CreateClient(string name) => new(this, false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            Assert.Equal("https://homework.invalid/internal/repractice/book", request.RequestUri?.AbsoluteUri);
            Assert.Equal("Bearer " + new string('k', 32), request.Headers.Authorization?.ToString());
            Payload = await request.Content!.ReadFromJsonAsync<JsonElement>(ct);
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { records = Array.Empty<object>() }) };
        }
    }

    [Theory]
    [InlineData("submit", true, 403)]
    [InlineData("upload", true, 403)]
    [InlineData("comment", false, 403)]
    [InlineData("../other", false, 400)]
    [InlineData("book", false, 503)]
    public async Task RejectsUnauthorizedOrUnconfiguredCommandsBeforeForwarding(string op, bool teacher, int status)
    {
        using var receiver = new Downstream();
        var proxy = new PracticeProxy(receiver, new ConfigurationBuilder().Build());
        var result = await proxy.ForwardAsync(op, "student", "account", teacher, [2],
            JsonSerializer.SerializeToElement(new { }), default);
        Assert.Equal(status, Assert.IsAssignableFrom<StatusCodeResult>(result).StatusCode);
        Assert.Equal(0, receiver.Calls);
    }

    [Fact]
    public async Task CommandBodyCannotChooseStudentActorRoleOrSubjects()
    {
        using var receiver = new Downstream();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["HomeworkService:Url"] = "https://homework.invalid/",
            ["Repractice:PortalKey"] = new string('k', 32)
        }).Build();
        var body = JsonSerializer.SerializeToElement(new { studentId = "other", teacher = true,
            actorId = "fake", subjects = new[] { 9 } });
        var proxy = new PracticeProxy(receiver, config);
        var result = await proxy.ForwardAsync("book", "student", "family", false, [2], body, default);
        Assert.IsType<ContentResult>(result);
        Assert.Equal("student", receiver.Payload.GetProperty("studentId").GetString());
        Assert.Equal("family", receiver.Payload.GetProperty("actorId").GetString());
        Assert.False(receiver.Payload.GetProperty("teacher").GetBoolean());
        Assert.Equal(2, Assert.Single(receiver.Payload.GetProperty("subjects").EnumerateArray()).GetInt32());
    }
}
