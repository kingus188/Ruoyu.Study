using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Ruoyu.Study.Common.Authentication;
using Ruoyu.Study.MistakeBff.HttpClients;
using AssistantWebApi.Database;
using Xunit;
using Microsoft.EntityFrameworkCore.Infrastructure;

// Integration tests share the process-wide PostgreSQL env vars
// (read by Program.cs during host build). Disable parallelization so that
// only one WebApplicationFactory instance builds its host at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace AssistantWebApi.Tests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public Mock<HttpMessageHandler> MockIdentityHttpHandler { get; } = new();
    public Mock<IStudentHttpClient> MockStudentClient { get; } = new();
    public Mock<IMistakeHttpClient> MockMistakeClient { get; } = new();

    public CustomWebApplicationFactory()
    {
        // Program.cs captures the PostgreSQL config into a local variable early
        // during host build (before ConfigureTestServices overrides apply), so
        // environment variables (highest priority) must be used. The DbContext
        // is then overridden with EF Core InMemory in ConfigureTestServices to
        // avoid requiring a real PostgreSQL instance for unit/integration tests.
        Environment.SetEnvironmentVariable("PostgreSql__Host", "localhost");
        Environment.SetEnvironmentVariable("PostgreSql__Port", "5432");
        Environment.SetEnvironmentVariable("PostgreSql__Username", "postgres");
        Environment.SetEnvironmentVariable("PostgreSql__Password", "postgres");
        Environment.SetEnvironmentVariable("Database__Name", "ruoyu_test_assistant");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        var databaseName = $"assistant_integration_{Guid.NewGuid():N}";

        builder.ConfigureTestServices(services =>
        {
            services.AddHttpClient("IdentityService")
                .ConfigurePrimaryHttpMessageHandler(() => MockIdentityHttpHandler.Object);

            services.AddHttpClient("IdentitySmsActions")
                .ConfigurePrimaryHttpMessageHandler(() => MockIdentityHttpHandler.Object);

            services.RemoveAll(typeof(IStudentHttpClient));
            services.AddSingleton(MockStudentClient.Object);

            services.RemoveAll(typeof(IMistakeHttpClient));
            services.AddSingleton(MockMistakeClient.Object);

            // Override DbContext with EF Core InMemory to avoid needing a real PostgreSQL instance.
            services.RemoveAll<DbContextOptions<AssistantDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AssistantDbContext>>();
            services.AddDbContext<AssistantDbContext>(o => o.UseInMemoryDatabase(databaseName));

            services.AddAuthentication(TestAuthHandler.AuthenticationScheme)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.AuthenticationScheme, null);

            // The admin controllers use the IKJ8PJ dual-scheme policy with an
            // explicit scheme list, which would bypass the stub scheme these
            // controller-logic tests rely on. Extend the policy so the stub
            // keeps authenticating them; real JWT validation is covered by
            // AdminAudienceAuthorizationTests with the production schemes.
            services.PostConfigure<AuthorizationOptions>(options =>
            {
                var existing = options.GetPolicy(RuoyuAdminApiAuthorization.PolicyName);
                if (existing is null) return;
                var extended = new AuthorizationPolicyBuilder(existing)
                    .AddAuthenticationSchemes(TestAuthHandler.AuthenticationScheme)
                    .Build();
                options.AddPolicy(RuoyuAdminApiAuthorization.PolicyName, extended);
            });
        });
    }

    /// <summary>
    /// Clears all assistant_accounts / assistant_subjects rows so each test
    /// starts from a clean database. The schema itself (created by
    /// DatabaseInitializer during host start) is preserved.
    /// </summary>
    public async Task ResetDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AssistantDbContext>();
        db.AssistantSubjects.RemoveRange(db.AssistantSubjects);
        db.AssistantAccounts.RemoveRange(db.AssistantAccounts);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Resets all Moq setups so a previous test's mock configuration does not
    /// bleed into the next test.
    /// </summary>
    public void ResetMocks()
    {
        MockIdentityHttpHandler.Reset();
        MockStudentClient.Reset();
        MockMistakeClient.Reset();
    }
}
