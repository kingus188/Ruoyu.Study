using Grpc.Core;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using QuantumZhou.Identity.Contract.Protos;
using Ruoyu.Study.Mistake.Contract.Protos;
using Ruoyu.Study.Student.Contract.Protos;

namespace WebApi.Tests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public Mock<AuthGrpcService.AuthGrpcServiceClient> MockAuthClient { get; } = new();
    public Mock<StudentLearningGrpcService.StudentLearningGrpcServiceClient> MockStudentClient { get; } = new();
    public Mock<MistakeGrpcService.MistakeGrpcServiceClient> MockMistakeClient { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll(typeof(AuthGrpcService.AuthGrpcServiceClient));
            services.AddSingleton(MockAuthClient.Object);

            services.RemoveAll(typeof(StudentLearningGrpcService.StudentLearningGrpcServiceClient));
            services.AddSingleton(MockStudentClient.Object);

            services.RemoveAll(typeof(MistakeGrpcService.MistakeGrpcServiceClient));
            services.AddSingleton(MockMistakeClient.Object);

            services.AddAuthentication(TestAuthHandler.AuthenticationScheme)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.AuthenticationScheme, null);
        });
    }
}
