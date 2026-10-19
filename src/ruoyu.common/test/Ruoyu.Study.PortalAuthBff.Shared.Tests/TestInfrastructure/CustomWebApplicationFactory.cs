using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using Xunit;

// Disable test parallelization so only one WebApplicationFactory builds its host at a time
// (avoids port/config collisions in CI).
[assembly: CollectionBehavior(DisableTestParallelization = true)]

// Bypass UseSolutionRelativeContentRoot (which fails because the solution uses .slnx, not .sln).
// Since Program.cs lives in the TEST project (not a separate TestHost), the MvcTestingAppManifest
// doesn't include the test assembly. This attribute tells the factory where to find the content root
// by checking that Program.cs exists at the test project's source directory.
[assembly: WebApplicationFactoryContentRoot(
    key: "Ruoyu.Study.PortalAuthBff.Shared.Tests",
    contentRootPath: "../../../",
    contentRootTest: "Program.cs",
    priority: "0")]

namespace Ruoyu.Study.PortalAuthBff.Shared.Tests.TestInfrastructure;

/// <summary>
/// WebApplicationFactory for PortalAuthBff.Shared tests. Registers mocks for
/// Identity HTTP handler, IStudentHttpClient, and IRoleStore, plus
/// mutable <see cref="EnumOptions"/> / <see cref="IdentitySettings"/> instances
/// that tests can modify per-scenario (modifications are visible to controllers
/// because <see cref="Options.Create{TOptions}"/> wraps the instance by reference).
/// </summary>
public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public Mock<HttpMessageHandler> MockIdentityHttpHandler { get; } = new();
    public Mock<IStudentHttpClient> MockStudentClient { get; } = new();
    public Mock<IRoleStore> MockRoleStore { get; } = new();

    /// <summary>Mutable <see cref="EnumOptionsSettings"/> — tests can change properties per-scenario.</summary>
    public EnumOptionsSettings EnumOptions { get; } = new();

    /// <summary>Mutable <see cref="IdentitySmsSettings"/> — tests can change properties per-scenario.</summary>
    public IdentitySmsSettings IdentitySettings { get; } = new()
    {
        Authority = "http://identity-test",
        AppId = "test-app-id",
        AppSecret = "test-app-secret"
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseContentRoot(AppContext.BaseDirectory);
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            // HttpClient "IdentityService" → MockIdentityHttpHandler
            services.AddHttpClient("IdentitySmsActions")
                .ConfigurePrimaryHttpMessageHandler(() => MockIdentityHttpHandler.Object);

            services.AddHttpClient(IdentityPasswordChangeClient.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => MockIdentityHttpHandler.Object);

            services.AddHttpClient(IdentityLoginOptionsClient.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => MockIdentityHttpHandler.Object);

            // IStudentHttpClient mock (replaces former gRPC client)
            services.RemoveAll(typeof(IStudentHttpClient));
            services.AddSingleton(MockStudentClient.Object);

            // IRoleStore mock
            services.RemoveAll(typeof(IRoleStore));
            services.AddSingleton(MockRoleStore.Object);

            // Mutable IOptions<EnumOptionsSettings> — wraps the instance by reference
            services.RemoveAll<IOptions<EnumOptionsSettings>>();
            services.AddSingleton<IOptions<EnumOptionsSettings>>(_ => Options.Create(EnumOptions));

            // Mutable IOptions<IdentitySmsSettings>
            services.RemoveAll<IOptions<IdentitySmsSettings>>();
            services.AddSingleton<IOptions<IdentitySmsSettings>>(_ => Options.Create(IdentitySettings));

            // Test authentication (replaces JwtBearer)
            services.AddAuthentication(TestAuthHandler.AuthenticationScheme)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.AuthenticationScheme, null);
            services.AddAuthorization();
        });
    }

    /// <summary>
    /// Resets all Moq setups and restores default mutable-settings values
    /// so a previous test's configuration does not bleed into the next test.
    /// </summary>
    public void ResetMocks()
    {
        MockIdentityHttpHandler.Reset();
        MockStudentClient.Reset();
        MockRoleStore.Reset();

        EnumOptions.IncludeClassifications = false;
        EnumOptions.UseFullGradeDisplayNames = false;

        IdentitySettings.Authority = "http://identity-test";
        IdentitySettings.AppId = "test-app-id";
        IdentitySettings.AppSecret = "test-app-secret";
    }
}
