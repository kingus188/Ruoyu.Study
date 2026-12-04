using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Ruoyu.Study.PortalBoundary.Tests;

namespace WebApi.Tests;

public sealed class MistakePortalBoundaryTests : MistakePortalBoundaryScenarios
{
    protected override bool IsUser => true;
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
                services.AddHttpClient("TeacherPortal").ConfigurePrimaryHttpMessageHandler(() => new LearnerMembershipHandler());

                ConfigureBoundary(services, wire, student, logs, false);
                // The boundary actor owns every student the shared scenarios use; the stub keeps
                // the ownership lookup off IStudentHttpClient, which the scenarios assert is unused.
                services.RemoveAll<IStudentInfoFetcher>();
                services.AddSingleton<IStudentInfoFetcher>(new OwnedStudentsFetcher());
                services.AddAuthentication(TestAuthHandler.AuthenticationScheme)
                    .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.AuthenticationScheme, null);
            });
        }
    }

    private sealed class OwnedStudentsFetcher : IStudentInfoFetcher
    {
        private static readonly string[] OwnedStudentIds = { "student", "good", "bad", "synthetic-student" };

        public Task<List<StudentInfo>> FetchStrictAsync(string userId, CancellationToken cancellationToken) =>
            FetchAsync(userId, cancellationToken);

        public Task<List<StudentInfo>> FetchAsync(string userId, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(OwnedStudentIds.Select(id => new StudentInfo { Id = id, Name = id }).ToList());
        }
    }
}
