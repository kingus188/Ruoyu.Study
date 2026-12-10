using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class AiTutorSharedOriginalTests
{
    private const string Student = "11111111-1111-1111-1111-111111111111";
    private const string Conversation = "22222222-2222-2222-2222-222222222222";
    private const string ImageId = "33333333-3333-3333-3333-333333333333";
    private const string Image = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAIAAACQd1PeAAAADElEQVR4nGP4//8/AAX+Av4N70a4AAAAAElFTkSuQmCC";
    private const string Shared = "X-Ruoyu-Shared-Originals", Capability = "X-Ruoyu-Learning-Token";
    private static AiTutorFactory Factory(bool enabled)
    {
        var f = new AiTutorFactory();
        f.Students.Add(new StudentInfo { Id = Student });
        f.OriginalsConfiguration["SharedOriginals:PortalKey"] = "fixture-service-only-key-at-least-32-bytes";
        if (enabled) f.OriginalsConfiguration["SharedOriginals:EnabledStudents:0"] = Student;
        return f;
    }
    private static HttpRequestMessage Request(string path, object? body = null)
    {
        var request = new HttpRequestMessage(body == null ? HttpMethod.Get : HttpMethod.Post, "/api/ai-tutor/tutoring/" + path);
        request.Headers.Authorization = new("Bearer", AiTutorFactory.Token());
        request.Headers.Add(Shared, "forged"); request.Headers.Add(Capability, "forged");
        if (body != null) request.Content = JsonContent.Create(body);
        return request;
    }
    private static async Task<HttpResponseMessage> Callback(HttpClient client, string path, string token, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/ai-tutor/learning/" + path) { Content = JsonContent.Create(body) };
        request.Headers.Add(Capability, token); return await client.SendAsync(request);
    }
    [Theory]
    [InlineData("http://student.internal:8080", 40)]
    [InlineData("https://person@localhost:5005", 40)]
    [InlineData("https://localhost:5005?token=x", 40)]
    [InlineData("https://localhost:5005", 31)]
    public async Task InvalidServiceDestinationOrKeyNeverEnablesSharedWrites(string target, int keyLength)
    {
        using var f = Factory(true); f.OriginalsConfiguration["StudentService:Url"] = target;
        f.OriginalsConfiguration["SharedOriginals:PortalKey"] = new string('x', keyLength); using var client = f.CreateClient();
        f.Handler.Respond = (req, _) =>
        {
            Assert.False(req.Headers.Contains(Shared)); Assert.False(req.Headers.Contains(Capability));
            return Task.FromResult(AiTutorFactory.Response($$"""{"id":"{{Conversation}}","title":"t","createdAt":"now","updatedAt":"now","messages":[]}"""));
        };
        using var response = await client.SendAsync(Request($"conversations/{Conversation}?studentId={Student}"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.Empty(f.Originals.Calls);
    }

    [Theory]
    [InlineData("uploads/originals/private-original.png")]
    [InlineData("UPLOADS%2foriginals%2fprivate-original.png")]
    public async Task AnonymousGalleryNeverSignsAConversationOriginal(string path)
    {
        using var f = Factory(false); using var client = f.CreateClient();
        using var response = await client.GetAsync($"/api/image?path={Uri.EscapeDataString(path)}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(f.Uploads.Invocations); Assert.Empty(f.Originals.Calls);
    }

    [Fact]
    public async Task ChatAttachesVerifiedBytesWithoutCreatingAnUploadRecord()
    {
        using var f = Factory(true); using var client = f.CreateClient();
        var bytes = Convert.FromBase64String(Image.Split(',')[1]);
        f.Originals.Respond = async (request, ct) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal($"/api/students/{Student}/conversations/{Conversation}/originals", request.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer fixture-service-only-key-at-least-32-bytes", request.Headers.Authorization?.ToString());
            Assert.Equal(bytes, await request.Content!.ReadAsByteArrayAsync(ct));
            Assert.Equal("image/png", request.Content.Headers.ContentType?.MediaType);
            return AiTutorFactory.Response(JsonSerializer.Serialize(new { success = true, data = new { imageId = ImageId, byteLength = bytes.Length, mimeType = "image/png", sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)) } }));
        };
        f.Handler.Respond = async (request, _) =>
        {
            Assert.Equal("1", request.Headers.GetValues(Shared).Single());
            var token = request.Headers.GetValues(Capability).Single();
            using var rejected = await Callback(client, "originals/attach", token, new { conversationId = Conversation, imageId = ImageId });
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
            using var malformed = await Callback(client, "originals/attach", token, new { conversationId = Conversation, image = "data:image/png;base64,iVBORw0KGgo=" });
            Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
            using var attached = await Callback(client, "originals/attach", token, new { conversationId = Conversation, image = Image });
            Assert.Equal(HttpStatusCode.OK, attached.StatusCode);
            Assert.Equal(ImageId, (await attached.Content.ReadFromJsonAsync<Dictionary<string,string>>())!["imageId"]);
            var sse = AiTutorFactory.Response("event: done\ndata: {}\n\n", media: "text/event-stream");
            sse.Headers.Add("X-Conversation-Id", Conversation); sse.Headers.Add("X-Execution-Id", ImageId); return sse;
        };
        using var response = await client.SendAsync(Request($"chat?studentId={Student}", new { messages = new[] { new { role = "user", content = "explain", image = Image } } }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode); Assert.Single(f.Originals.Calls); Assert.Empty(f.Uploads.Invocations);
    }

    [Theory]
    [InlineData("assets")] [InlineData("execution")] [InlineData("stop")] [InlineData("resume")]
    public async Task RestoreIssuesAFreshCapabilityThatCannotAttach(string operation)
    {
        using var f = Factory(true); using var client = f.CreateClient();
        HttpStatusCode? attachStatus = null;
        f.Handler.Respond = async (req, _) =>
        {
            var token = req.Headers.GetValues(Capability).Single();
            using var attach = await Callback(client, "originals/attach", token, new { conversationId = Conversation, image = Image });
            attachStatus = attach.StatusCode;
            return AiTutorFactory.Response("{}", 404);
        };
        var path = operation == "assets" ? $"conversations/{Conversation}/assets/{ImageId}" : $"executions/{ImageId}" + (operation == "execution" ? "" : "/" + operation);
        using var response = await client.SendAsync(Request(path + $"?studentId={Student}", operation is "stop" or "resume" ? new { } : null));
        Assert.False(Assert.Single(f.Handler.Calls).Headers.ContainsKey(Shared));
        Assert.Equal(HttpStatusCode.Forbidden, attachStatus);
        Assert.Empty(f.Originals.Calls); Assert.Empty(f.Uploads.Invocations);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DetailReadsOnlyTheBoundConversationWithAFreshReadOnlyLease(bool enabled)
    {
        using var f = Factory(enabled); using var client = f.CreateClient();
        string? issued = null;
        f.Originals.Respond = (request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal($"/api/students/{Student}/conversations/{Conversation}/originals/{ImageId}", request.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer fixture-service-only-key-at-least-32-bytes", request.Headers.Authorization?.ToString());
            Assert.False(request.Headers.Contains(Capability)); Assert.False(request.Headers.Contains("Cookie"));
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Convert.FromBase64String(Image.Split(',')[1])) };
            response.Content.Headers.ContentType = new("image/png"); return Task.FromResult(response);
        };
        f.Handler.Respond = async (request, _) =>
        {
            Assert.False(request.Headers.Contains(Shared));
            issued = request.Headers.GetValues(Capability).Single(); Assert.NotEqual("forged", issued);
            using var mismatch = await Callback(client, "originals/read", issued, new { conversationId = Guid.NewGuid(), imageId = ImageId });
            Assert.Equal(HttpStatusCode.Forbidden, mismatch.StatusCode);
            using var read = await Callback(client, "originals/read", issued, new { conversationId = Conversation, imageId = ImageId });
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
            Assert.Contains(Image, await read.Content.ReadAsStringAsync());
            Assert.Equal(Image, (await read.Content.ReadFromJsonAsync<Dictionary<string,string>>())!["image"]);
            using var denied = await Callback(client, "originals/attach", issued, new { conversationId = Conversation, image = Image });
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            return AiTutorFactory.Response($$"""{"id":"{{Conversation}}","title":"t","createdAt":"now","updatedAt":"now","messages":[]}""");
        };
        using var response = await client.SendAsync(Request($"conversations/{Conversation}?studentId={Student}"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var expired = await Callback(client, "originals/read", issued!, new { conversationId = Conversation, imageId = ImageId });
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode); Assert.Single(f.Originals.Calls);
    }
}
