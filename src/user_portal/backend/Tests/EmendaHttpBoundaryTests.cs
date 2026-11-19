using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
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
    private const string Student = "10000000-0000-0000-0000-000000000001";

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

    [Theory]
    [InlineData(2)]
    [InlineData(30)]
    [InlineData(31)]
    public async Task MultipartUploadUsesTrustedStudentGradeAndServiceBoundAdmission(int count)
    {
        using var fixture = new CustomWebApplicationFactory { AllowedStudents = [new StudentInfo { Id = Student, Grade = 7 }] };
        var upstream = new Mock<IEmendaHttpClient>(MockBehavior.Strict);
        var jobId = Guid.NewGuid();
        var admitted = new EmendaJob(jobId, Student, 7, "Queued", 0, 0, null, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow, [], [], []);
        upstream.Setup(client => client.UploadAsync(Student, 7, "front-back-http", It.IsAny<IReadOnlyList<Microsoft.AspNetCore.Http.IFormFile>>(), It.IsAny<CancellationToken>())).ReturnsAsync(admitted);
        using var factory = fixture.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<EmendaServiceOptions>(); services.AddSingleton(new EmendaServiceOptions { Enabled = true });
            services.RemoveAll<IEmendaHttpClient>(); services.AddSingleton(upstream.Object);
        }));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(
            new JwtSecurityToken(claims: [new Claim("sub", "student-account")])));
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(Student), "studentId");
        form.Add(new StringContent("front-back-http"), "sourceKey");
        var names = Enumerable.Range(1, count).Select(i => $"page-{i}.png").ToArray();
        foreach (var name in names)
        {
            var image = new ByteArrayContent([1, 2, 3]); image.Headers.ContentType = new("image/png"); form.Add(image, "images", name);
        }
        using var response = await client.PostAsync("/api/emenda/extractions", form);
        if (count > 30)
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            upstream.VerifyNoOtherCalls();
            return;
        }
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        Assert.Equal(jobId, body.GetProperty("data").GetProperty("id").GetGuid());
        Assert.Equal("Queued", body.GetProperty("data").GetProperty("status").GetString());
        upstream.Verify(c => c.UploadAsync(Student, 7, "front-back-http", It.Is<IReadOnlyList<Microsoft.AspNetCore.Http.IFormFile>>(files => files.Select(f => f.FileName).SequenceEqual(names)), It.IsAny<CancellationToken>()), Times.Once);
    }
}
