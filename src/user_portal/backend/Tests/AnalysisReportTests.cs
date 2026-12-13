using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Xunit;

namespace WebApi.Tests;

[Collection("AI Tutor environment")]
public sealed class AnalysisReportTests
{
    [Fact]
    public async Task OnlyLinkedStudentsCanReadAndNoBrowserCredentialsAreForwarded()
    {
        using var factory = new AiTutorFactory();
        var student = Guid.NewGuid();
        factory.Students.Add(new StudentInfo { Id = student.ToString() });
        var handler = new AiTutorFactory.AiTutorHandler();
        var key = Guid.NewGuid().ToString("N");
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddHttpClient("AnalysisArchive").ConfigurePrimaryHttpMessageHandler(() => handler)));
        using var client = host.CreateClient();
        host.Services.GetRequiredService<IConfiguration>()["AnalysisArchive:PortalKey"] = key;
        client.DefaultRequestHeaders.Authorization = new("Bearer", AiTutorFactory.Token());
        var path = $"/api/students/{student}/analysis-reports";
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/students/{Guid.NewGuid()}/analysis-reports")).StatusCode);
        Assert.Empty(handler.Calls);
        handler.Respond = (req, _) =>
        {
            Assert.Equal("Bearer " + key, req.Headers.Authorization!.ToString());
            Assert.Equal("student", req.Headers.GetValues("X-Archive-Audience").Single());
            Assert.Equal(path + "?page=1&subject=2", req.RequestUri!.PathAndQuery);
            return Task.FromResult(new HttpResponseMessage { Content = JsonContent.Create(new { studentId = student, items = new[] { new { subject = 2 } } }) });
        };
        (await client.GetAsync(path + "?subject=2")).EnsureSuccessStatusCode();
        handler.Respond = (_, _) => Task.FromResult(new HttpResponseMessage { Content = JsonContent.Create(new { studentId = student, items = new[] { new { subject = 3 } } }) });
        Assert.Equal(HttpStatusCode.BadGateway, (await client.GetAsync(path + "?subject=2")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/students/{Guid.NewGuid()}/analysis-reports/{Guid.NewGuid()}/revisions/1/files/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(2, handler.Calls.Count);
    }
}
