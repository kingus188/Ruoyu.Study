using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeReviewBff.Shared;
using System.Security.Claims;

namespace Ruoyu.Study.Bff.Shared.TestHost.TestInfrastructure;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public Mock<IMistakeHttpClient> MockMistakeClient { get; } = new();
    public Mock<IStudentHttpClient> MockStudentClient { get; } = new();
    public Mock<ISubjectResolver> MockSubjectResolver { get; } = new();

    public CustomWebApplicationFactory()
    {
        MockSubjectResolver
            .Setup(r => r.GetSubjectIdsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(TestSubjectResolver.DefaultSubjects);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll(typeof(IMistakeHttpClient));
            services.AddSingleton(MockMistakeClient.Object);

            services.RemoveAll(typeof(IStudentHttpClient));
            services.AddSingleton(MockStudentClient.Object);

            services.RemoveAll(typeof(ISubjectResolver));
            services.AddSingleton(MockSubjectResolver.Object);

            services.AddAuthentication(TestAuthHandler.AuthenticationScheme)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.AuthenticationScheme, null);
        });
    }
}
