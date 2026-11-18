using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Moq;
using WebApi.Controllers;
using WebApi.Services;
using Xunit;

namespace WebApi.Tests;

public sealed class AiTutorCollectionAuthorizationTests
{
    private const string Student = "11111111-1111-4111-8111-111111111111";
    private const string Key = "collection-fixture-key-at-least-thirty-two-characters";
    private static string Owner => "ruoyu:student:" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Student)));
    private static AiTutorCollectionAuthorizationController Controller(HttpMessageHandler handler, bool enabled = true)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["CollectMistakes"] = enabled.ToString(), ["CollectionKey"] = Key }).Build();
        var clients = new Mock<IHttpClientFactory>();
        clients.Setup(c => c.CreateClient("AiTutorCollectionAuthorization")).Returns(() => new HttpClient(handler, false) { BaseAddress = new Uri("https://student.invalid/") });
        var controller = new AiTutorCollectionAuthorizationController(new AiTutorOptions("https://tutor.invalid/", config), clients.Object)
        { ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() } };
        controller.Request.Headers["X-Question-Collection-Key"] = Key;
        controller.Request.Headers.Authorization = "Bearer browser-must-not-forward";
        return controller;
    }

    [Theory]
    [InlineData("Origin")]
    [InlineData("Sec-Fetch-Site")]
    [InlineData("wrong-key")]
    [InlineData("disabled")]
    public async Task RejectsBrowserWrongKeyAndDisabledBeforeLookingUpStudent(string kind)
    {
        using var transport = new Handler(_ => throw new InvalidOperationException("Must not call Student"));
        var controller = Controller(transport, kind != "disabled");
        if (kind == "wrong-key") controller.Request.Headers["X-Question-Collection-Key"] = new string('x', Key.Length);
        else if (kind != "disabled") controller.Request.Headers[kind] = "fixture";
        Assert.IsType<UnauthorizedResult>(await controller.AuthorizeAsync(new("actor", Student, Owner), default));
        Assert.Equal(0, transport.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CurrentAssociationAndCanonicalOwnerAreRequired(bool linked)
    {
        using var transport = new Handler(request =>
        {
            Assert.Null(request.Headers.Authorization);
            Assert.Equal("/api/accounts/actor/students", request.RequestUri!.AbsolutePath);
            return new(HttpStatusCode.OK) { Content = JsonContent.Create(new { success = true, data = new { students = linked ? new[] { new { id = Student } } : [] } }) };
        });
        var controller = Controller(transport);
        async Task<bool> Authorized(string owner)
        {
            var result = Assert.IsType<OkObjectResult>(await controller.AuthorizeAsync(new("actor", Student, owner), default));
            return JsonSerializer.SerializeToElement(result.Value).GetProperty("authorized").GetBoolean();
        }
        Assert.Equal(linked, await Authorized(Owner));
        Assert.False(await Authorized("another-owner"));
    }

    [Theory]
    [InlineData(503, "{\"success\":true,\"data\":{\"students\":[]}}")]
    [InlineData(200, "{\"success\":false,\"data\":{\"students\":[]}}")]
    [InlineData(200, "{\"success\":true,\"data\":{}}")]
    [InlineData(200, "{\"success\":true,\"data\":{\"students\":null}}")]
    [InlineData(200, "not-json")]
    public async Task UpstreamFailureAndMalformedAssociationAreRetryableNotRevocation(int status, string body)
    {
        using var transport = new Handler(_ => new((HttpStatusCode)status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        var controller = Controller(transport);
        var result = Assert.IsType<ObjectResult>(await controller.AuthorizeAsync(new("actor", Student, Owner), default));
        Assert.Equal((int)HttpStatusCode.BadGateway, result.StatusCode);
        Assert.DoesNotContain("authorized", JsonSerializer.Serialize(result.Value));
    }

    [Fact]
    public async Task TransportOutageDoesNotBecomeAnEmptyAssociation()
    {
        using var transport = new Handler(_ => throw new HttpRequestException("private endpoint"));
        var result = Assert.IsType<ObjectResult>(await Controller(transport).AuthorizeAsync(new("actor", Student, Owner), default));
        Assert.Equal(502, result.StatusCode);
        Assert.DoesNotContain("private endpoint", JsonSerializer.Serialize(result.Value));
    }

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        { Calls++; return Task.FromResult(respond(request)); }
    }
}
