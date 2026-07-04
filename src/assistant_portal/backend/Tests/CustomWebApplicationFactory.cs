using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Ruoyu.Study.Mistake.Contract.Protos;
using Ruoyu.Study.Student.Contract.Protos;
using AssistantWebApi.Database;
using Xunit;

// Integration tests share the process-wide ConnectionStrings__Default env var
// (read by Program.cs during host build). Disable parallelization so that
// only one WebApplicationFactory instance builds its host at a time.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace AssistantWebApi.Tests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath;

    public Mock<HttpMessageHandler> MockIdentityHttpHandler { get; } = new();
    public Mock<StudentLearningGrpcService.StudentLearningGrpcServiceClient> MockStudentClient { get; } = new();
    public Mock<MistakeGrpcService.MistakeGrpcServiceClient> MockMistakeClient { get; } = new();

    public CustomWebApplicationFactory()
    {
        // Program.cs captures the connection string into a local variable early
        // during host build (before ConfigureTestServices overrides apply), so
        // an environment variable (highest priority) must be used. Using a
        // unique temp file keeps each factory's database isolated.
        _dbPath = Path.Combine(Path.GetTempPath(), $"assistant_test_{Guid.NewGuid():N}.db");
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", $"Data Source={_dbPath}");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
        {
            services.AddHttpClient("IdentityService")
                .ConfigurePrimaryHttpMessageHandler(() => MockIdentityHttpHandler.Object);

            services.RemoveAll(typeof(StudentLearningGrpcService.StudentLearningGrpcServiceClient));
            services.AddSingleton(MockStudentClient.Object);

            services.RemoveAll(typeof(MistakeGrpcService.MistakeGrpcServiceClient));
            services.AddSingleton(MockMistakeClient.Object);

            services.AddAuthentication(TestAuthHandler.AuthenticationScheme)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.AuthenticationScheme, null);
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
