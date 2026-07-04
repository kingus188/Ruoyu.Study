using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Ruoyu.Study.Mistake.Contract.Protos;
using Ruoyu.Study.MistakeReviewBff.Shared;
using Ruoyu.Study.Student.Contract.Protos;
using System.Security.Claims;

namespace Ruoyu.Study.Bff.Shared.TestHost.TestInfrastructure;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public Mock<MistakeGrpcService.MistakeGrpcServiceClient> MockMistakeClient { get; } = new();
    public Mock<StudentLearningGrpcService.StudentLearningGrpcServiceClient> MockStudentClient { get; } = new();
    public Mock<ISubjectResolver> MockSubjectResolver { get; } = new();

    public CustomWebApplicationFactory()
    {
        MockSubjectResolver
            .Setup(r => r.GetSubjectIds(It.IsAny<ClaimsPrincipal>()))
            .Returns(TestSubjectResolver.DefaultSubjects);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll(typeof(MistakeGrpcService.MistakeGrpcServiceClient));
            services.AddSingleton(MockMistakeClient.Object);

            services.RemoveAll(typeof(StudentLearningGrpcService.StudentLearningGrpcServiceClient));
            services.AddSingleton(MockStudentClient.Object);

            services.RemoveAll(typeof(ISubjectResolver));
            services.AddSingleton(MockSubjectResolver.Object);

            services.AddAuthentication(TestAuthHandler.AuthenticationScheme)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.AuthenticationScheme, null);
        });
    }
}
