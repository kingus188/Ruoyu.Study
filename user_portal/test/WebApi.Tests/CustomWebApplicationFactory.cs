using Grpc.Core;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using QuantumZhou.Identity.Contract.Protos;
using Ruoyu.Study.Common.Oss;
using Ruoyu.Study.Mistake.Contract.Protos;
using Ruoyu.Study.Student.Contract.Protos;

namespace WebApi.Tests;

public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    public Mock<AuthGrpcService.AuthGrpcServiceClient> MockAuthClient { get; } = new();
    public Mock<StudentLearningGrpcService.StudentLearningGrpcServiceClient> MockStudentLearningClient { get; } = new();
    public Mock<StudentManagementGrpcService.StudentManagementGrpcServiceClient> MockStudentManagementClient { get; } = new();
    public Mock<MistakeGrpcService.MistakeGrpcServiceClient> MockMistakeClient { get; } = new();
    public Mock<IOssService> MockOssService { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll(typeof(AuthGrpcService.AuthGrpcServiceClient));
            services.AddSingleton(MockAuthClient.Object);

            services.RemoveAll(typeof(StudentLearningGrpcService.StudentLearningGrpcServiceClient));
            services.AddSingleton(MockStudentLearningClient.Object);

            services.RemoveAll(typeof(StudentManagementGrpcService.StudentManagementGrpcServiceClient));
            services.AddSingleton(MockStudentManagementClient.Object);

            services.RemoveAll(typeof(MistakeGrpcService.MistakeGrpcServiceClient));
            services.AddSingleton(MockMistakeClient.Object);

            services.RemoveAll(typeof(IOssService));
            services.AddSingleton(MockOssService.Object);

            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.TokenValidationParameters = new Microsoft.IdentityModel.Tokens.TokenValidationParameters
                {
                    ValidateIssuer = false,
                    ValidateAudience = false,
                    ValidateLifetime = false,
                    ValidateIssuerSigningKey = false,
                    SignatureValidator = (token, parameters) => new System.IdentityModel.Tokens.Jwt.JwtSecurityToken(token)
                };
            });
        });
    }
}
