using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalBoundary.Tests;

namespace Ruoyu.Study.MistakeReviewBff.Shared.Tests;

public sealed class MistakePortalBoundaryTests : MistakePortalBoundaryScenarios
{
    protected override bool IsUser => false;
    protected override BoundarySession Open(MistakeBoundaryWire wire)
    {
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

                ConfigureBoundary(services, wire, student, logs, true);
                services.AddAuthentication(Ruoyu.Study.Bff.Shared.TestHost.TestInfrastructure.TestAuthHandler.AuthenticationScheme)
                    .AddScheme<AuthenticationSchemeOptions, Ruoyu.Study.Bff.Shared.TestHost.TestInfrastructure.TestAuthHandler>(Ruoyu.Study.Bff.Shared.TestHost.TestInfrastructure.TestAuthHandler.AuthenticationScheme, null);
            });
        }
    }
}
