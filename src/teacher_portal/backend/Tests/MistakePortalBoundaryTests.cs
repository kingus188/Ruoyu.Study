using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalBoundary.Tests;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Microsoft.EntityFrameworkCore;
using TeacherWebApi.Database;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace TeacherWebApi.Tests;

public sealed class MistakePortalBoundaryTests : MistakePortalBoundaryScenarios
{
    [Xunit.Fact]
    public async Task TeacherCannotAccessUploadTasksAsync()
    {
        var wire = new MistakeBoundaryWire();
        using var session = Open(wire);
        var root = "/api/emenda/extractions";
        var job = $"{root}/{Guid.NewGuid()}";
        foreach (var path in new[] { root, job, $"{job}/sources/{Guid.NewGuid()}", $"{job}/reviews" })
        {
            using var response = await session.Client.GetAsync(path);
            Xunit.Assert.Equal(System.Net.HttpStatusCode.NotFound, response.StatusCode);
        }
        using var review = await session.Client.PostAsync($"{job}/questions/{Guid.NewGuid()}/review", null);
        Xunit.Assert.Equal(System.Net.HttpStatusCode.NotFound, review.StatusCode);
        Xunit.Assert.Equal(0, wire.Calls);
    }

    protected override bool IsUser => false;
    protected override BoundarySession Open(MistakeBoundaryWire wire)
    {
        Environment.SetEnvironmentVariable("IdentityService__AppId", "test-app-id");
        Environment.SetEnvironmentVariable("IdentityService__AppSecret", "test-app-secret");
        Environment.SetEnvironmentVariable("PostgreSql__Host", "localhost");
        Environment.SetEnvironmentVariable("PostgreSql__Port", "5432");
        Environment.SetEnvironmentVariable("PostgreSql__Username", "postgres");
        Environment.SetEnvironmentVariable("PostgreSql__Password", "postgres");
        Environment.SetEnvironmentVariable("Database__Name", "boundary-inmemory");
        var student = new Mock<IStudentHttpClient>(); var logs = new BoundaryLogCapture();
        var factory = new BoundaryFactory(wire, student, logs);
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Token());
        return new BoundarySession(client, factory, student, logs);
    }
    private sealed class BoundaryFactory(MistakeBoundaryWire wire, Mock<IStudentHttpClient> student, BoundaryLogCapture logs) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<DbContextOptions<TeacherDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<TeacherDbContext>>();
                services.AddDbContext<TeacherDbContext>(o => o.UseInMemoryDatabase("boundary-" + Guid.NewGuid()));
                ConfigureBoundary(services, wire, student, logs, false);
                // IKMFVO: the shared controllers now require a verified staff member; accept the scenario account.
                var roleStore = new Mock<IRoleStore>();
                roleStore.Setup(r => r.IsRoleByUserIdAsync("actor", It.IsAny<CancellationToken>())).ReturnsAsync(true);
                services.RemoveAll<IRoleStore>(); services.AddSingleton(roleStore.Object);
                services.AddAuthentication(BoundaryTestAuthHandler.AuthenticationScheme)
                    .AddScheme<AuthenticationSchemeOptions, BoundaryTestAuthHandler>(BoundaryTestAuthHandler.AuthenticationScheme, null);
            });
        }
    }
}
