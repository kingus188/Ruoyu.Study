using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Ruoyu.Study.Testing;

/// <summary>
/// 集成测试 WebApplicationFactory 基类，封装认证替换 + SQLite InMemory DB 配置。
/// </summary>
public class CustomWebApplicationFactory<TProgram> : WebApplicationFactory<TProgram>
    where TProgram : class
{
    /// <summary>配置认证替换和测试服务</summary>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            // 替换认证为 TestAuthHandler
            services.AddAuthentication(TestAuthHandler.AuthenticationScheme)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.AuthenticationScheme, null);

            // 子类可重写 ConfigureTestServices 添加更多替换
            ConfigureTestServices(services);
        });

        builder.UseEnvironment("Testing");
    }

    /// <summary>子类重写此方法配置测试服务替换（如 gRPC 客户端、DB 等）</summary>
    protected virtual void ConfigureTestServices(IServiceCollection services)
    {
    }
}
