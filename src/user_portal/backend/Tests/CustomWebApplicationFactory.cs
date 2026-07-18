using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;

namespace WebApi.Tests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public Mock<HttpMessageHandler> MockIdentityHttpHandler { get; } = new();
    public Mock<IStudentHttpClient> MockStudentClient { get; } = new();
    public Mock<IMistakeHttpClient> MockMistakeClient { get; } = new();

    public CustomWebApplicationFactory()
    {
        // Program.cs 强校验 IdentityService:AppId/AppSecret, 测试需注入占位值避免启动 throw.
        // 必须用环境变量而非 UseSetting, 因为 Program.cs 的校验在 builder.Build() 之前执行,
        // UseSetting 通过 ConfigureAppConfiguration 注入, 时机太晚.
        Environment.SetEnvironmentVariable("IdentityService__AppId", "test-app-id");
        Environment.SetEnvironmentVariable("IdentityService__AppSecret", "test-app-secret");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.AddHttpClient("IdentityService")
                .ConfigurePrimaryHttpMessageHandler(() => MockIdentityHttpHandler.Object);

            services.RemoveAll(typeof(IStudentHttpClient));
            services.AddSingleton(MockStudentClient.Object);

            services.RemoveAll(typeof(IMistakeHttpClient));
            services.AddSingleton(MockMistakeClient.Object);

            services.AddAuthentication(TestAuthHandler.AuthenticationScheme)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.AuthenticationScheme, null);
        });
    }
}
