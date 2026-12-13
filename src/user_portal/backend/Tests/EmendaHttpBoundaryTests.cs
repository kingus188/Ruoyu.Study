using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

public sealed class EmendaHttpBoundaryTests
{
    private const string Student = "student-Alpha_1";

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task QuestionResponsesExposeOneOrderedImageList(bool hasPrimary, bool hasCrops)
    {
        var itemId = Guid.NewGuid();
        var first = new EmendaRegion(Guid.NewGuid(), 0, 0, 1, 1);
        var second = first with { SourceId = Guid.NewGuid() };
        var question = new EmendaQuestion(Guid.NewGuid(), "12", 2, "Question", null, "", "", "unknown", "", [first, second]);
        string ItemImage(int index) => $"/api/mistake/{itemId}/images/{index}?studentId={Student}";
        EmendaDisplayLinks Links(int index) => new(ItemImage(index) + "&size=small", ItemImage(index) + "&size=thumbnail",
            ItemImage(index) + "&size=small", ItemImage(index) + "&size=medium", ItemImage(index));
        var view = new EmendaQuestionView(question, itemId, false, hasCrops ?
            [new("first", 100, 25, first.SourceId, first, 30, "hash") { Links = Links(0) },
             new("second", 80, 35, second.SourceId, second, 40, "hash") { Links = Links(1) }] : [])
        {
            PrimaryImage = hasPrimary ? new("composed", 120, 60, 70, "hash", Links(0)) : null
        };
        var job = new EmendaJob(Guid.NewGuid(), Student, 7, "Succeeded", 1, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, [], [view]);
        var upstream = new Mock<IEmendaHttpClient>(MockBehavior.Strict);
        upstream.Setup(c => c.GetJobAsync(job.Id, It.IsAny<CancellationToken>())).ReturnsAsync(job);
        upstream.Setup(c => c.WithResultSummaryAsync(job, It.IsAny<CancellationToken>(), null)).ReturnsAsync(job);
        upstream.Setup(c => c.ListJobsAsync(Student, 1, It.IsAny<CancellationToken>())).ReturnsAsync([job]);
        using var fixture = new CustomWebApplicationFactory { AllowedStudents = [new StudentInfo { Id = Student }] };
        using var factory = Configure(fixture, upstream, new EmendaServiceOptions { Enabled = true });
        using var client = factory.CreateClient();
        SignIn(client);
        var detail = await client.GetFromJsonAsync<System.Text.Json.JsonElement>($"/api/emenda/extractions/{job.Id}?studentId={Student}");
        var list = await client.GetFromJsonAsync<System.Text.Json.JsonElement>($"/api/emenda/extractions?studentId={Student}");
        foreach (var result in new[] { detail.GetProperty("data"), list.GetProperty("data")[0] })
        {
            var entry = result.GetProperty("questions")[0];
            Assert.False(entry.TryGetProperty("primaryImage", out _));
            var images = entry.GetProperty("images").EnumerateArray().ToArray();
            int[] expectedWidths = hasPrimary ? [120] : hasCrops ? [100, 80] : [];
            Assert.Equal(expectedWidths, images.Select(image => image.GetProperty("width").GetInt32()));
            Assert.Equal(Enumerable.Range(0, expectedWidths.Length).Select(ItemImage),
                images.Select(image => image.GetProperty("links").GetProperty("originalUrl").GetString()));
        }
    }

    [Fact]
    public async Task AnonymousOptionsAndBusinessRequestsAreUnauthorizedAndUncacheable()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        foreach (var path in new[] { "/api/emenda/options", "/api/emenda/extractions?studentId=" + Student })
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
        }
    }

    [Fact]
    public async Task HistoricalExtractionRouteIsAbsent()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        SignIn(client);
        using var response = await client.GetAsync($"/api/emenda/extractions/{Guid.NewGuid()}/versions/1?studentId={Student}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static WebApplicationFactory<Program> Configure(CustomWebApplicationFactory fixture, Mock<IEmendaHttpClient> upstream, EmendaServiceOptions options) =>
        fixture.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<EmendaServiceOptions>(); services.AddSingleton(options);
            services.RemoveAll<IEmendaHttpClient>(); services.AddSingleton(upstream.Object);
        }));

    private static void SignIn(HttpClient client) => client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
        new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(claims: [new Claim("sub", "student-account")])));


    [Theory]
    [InlineData("")]
    [InlineData("/start")]
    [InlineData("/retry")]
    [InlineData("/reanalyze")]
    public async Task FamilyCannotDispatchAnalysis(string action)
    {
        using var signing = new EmendaBoundaryTests.SigningConfiguration();
        using var fixture = new CustomWebApplicationFactory { AllowedStudents = [new StudentInfo { Id = Student }] };
        var upstream = new Mock<IEmendaHttpClient>(MockBehavior.Strict);
        using var factory = Configure(fixture, upstream, signing.Options);
        using var client = factory.CreateClient();
        SignIn(client);
        var path = "/api/emenda/extractions" + (action.Length == 0 ? "" : "/" + Guid.NewGuid() + action);
        using var result = await client.PostAsJsonAsync(path, new { expectedVersion = 1, requestKey = Guid.NewGuid(), instruction = "test" });
        Assert.Contains(result.StatusCode, new[] { HttpStatusCode.MethodNotAllowed, HttpStatusCode.NotFound, HttpStatusCode.ServiceUnavailable });
        upstream.VerifyNoOtherCalls();
    }
}
