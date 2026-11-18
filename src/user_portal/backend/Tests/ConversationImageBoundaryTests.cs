using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class ConversationImageBoundaryTests
{
    private const string Student = "11111111-1111-4111-8111-111111111111";
    private const string Item = "22222222-2222-4222-8222-222222222222";
    private const string Path = "mistakes/conversation/caller/student/conversation/evidence.jpg";
    private static AiTutorFactory Factory()
    {
        var factory = new AiTutorFactory();
        factory.Students.Add(new StudentInfo { Id = Student });
        factory.Mistakes.Setup(m => m.GetMistakeItemAsync(Item, It.IsAny<CancellationToken>())).ReturnsAsync(new MistakeItemDto {
            Id = Item, StudentId = Student, Subject = 2, ReviewStatus = MistakeReviewStatus.Confirmed, CreatedAt = "2026-11-18T00:00:00Z",
            ConversationSource = new global::Emenda.HttpContracts.ConversationQuestionSnapshot { Statement = "Question" },
            SourceRegions = [new() { SourceImagePath = Path }] });
        factory.Mistakes.Setup(m => m.GetPresignedUrlAsync(Path, 60, "full", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MistakePresignedUrlResult { Url = "https://storage.invalid/private-signed" });
        factory.Images.Respond = (request, _) => {
            Assert.Null(request.Headers.Authorization);
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([255, 216, 255, 217]) };
            response.Content.Headers.ContentType = new("image/jpeg"); return Task.FromResult(response);
        };
        return factory;
    }

    [Fact]
    public async Task OwnedBytesReauthorizeEveryReadAndDoNotExposeSignedUrlAfterUnlink()
    {
        using var f = Factory(); using var client = f.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        var route = $"/api/mistake/{Item}/images/0?studentId={Student.ToUpperInvariant()}";
        using var owned = await client.GetAsync(route);
        Assert.Equal(HttpStatusCode.OK, owned.StatusCode);
        Assert.Equal("image/jpeg", owned.Content.Headers.ContentType?.MediaType);
        Assert.Equal("no-store", owned.Headers.CacheControl?.ToString());
        Assert.Null(owned.Headers.Location);
        Assert.Equal(new byte[] { 255, 216, 255, 217 }, await owned.Content.ReadAsByteArrayAsync());
        f.Students.Clear();
        using var revoked = await client.GetAsync(route);
        Assert.Equal(HttpStatusCode.Forbidden, revoked.StatusCode);
        Assert.Single(f.Images.Calls);
        f.Mistakes.Verify(m => m.GetPresignedUrlAsync(Path, 60, "full", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("mistakes/conversation/caller/image.jpg")]
    [InlineData("mistakes//conversation/caller/image.jpg")]
    [InlineData("mistakes\\conversation\\caller\\image.jpg")]
    [InlineData("mistakes%2Fconversation%2Fcaller%2Fimage.jpg")]
    [InlineData("MISTAKES/CONVERSATION/caller/image_small.jpg")]
    public async Task AnonymousSigningRejectsNormalizedConversationNamespace(string path)
    {
        using var f = Factory(); using var client = f.CreateClient();
        using var response = await client.GetAsync("/api/image?path=" + Uri.EscapeDataString(path));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(f.Mistakes.Invocations); Assert.Empty(f.Images.Calls);
    }

    [Fact]
    public async Task SourceReturnsOnlyExactOwnedByteRouteAndForeignSelectionCannotReadIt()
    {
        using var f = Factory(); using var client = f.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        using var source = await client.GetAsync($"/api/ai-tutor/tutoring/mistakes/{Item}?studentId={Student}");
        Assert.Equal(HttpStatusCode.OK, source.StatusCode);
        using var json = JsonDocument.Parse(await source.Content.ReadAsStringAsync());
        var route = Assert.Single(json.RootElement.GetProperty("imageUrls").EnumerateArray()).GetString();
        Assert.Equal($"/api/mistake/{Item}/images/0?studentId={Student}", route);
        Assert.DoesNotContain(Path, await source.Content.ReadAsStringAsync());
        using var denied = await client.GetAsync($"/api/mistake/{Item}/images/0?studentId=other");
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode); Assert.Empty(f.Images.Calls);
        client.DefaultRequestHeaders.Authorization = null;
        using var anonymous = await client.GetAsync(route);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }
}
