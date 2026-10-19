using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using TeacherWebApi.Database;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace TeacherWebApi.Tests;

internal sealed class TeacherLoginWebApplicationFactory : WebApplicationFactory<Program>
{
    public Mock<IStudentHttpClient> Students { get; } = new();
    public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> IdentityResponse { get; set; } =
        (_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
    public int IdentityCalls { get; private set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        var databaseName = $"teacher_login_{Guid.NewGuid():N}";
        builder.ConfigureTestServices(services =>
        {
            services.AddHttpClient("IdentitySmsActions")
                .ConfigurePrimaryHttpMessageHandler(() => new LoginHandler(this));
            services.RemoveAll<IStudentHttpClient>();
            services.AddSingleton(Students.Object);
            services.RemoveAll<DbContextOptions<TeacherDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<TeacherDbContext>>();
            services.AddDbContext<TeacherDbContext>(options => options.UseInMemoryDatabase(databaseName));
        });
    }

    private sealed class LoginHandler(TeacherLoginWebApplicationFactory factory) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            factory.IdentityCalls++;
            return factory.IdentityResponse(request, ct);
        }
    }
}
