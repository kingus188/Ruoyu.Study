using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using Moq;
using Moq.Protected;
using System.Net.Http.Json;
using TeacherWebApi.Database;
using TeacherWebApi.Controllers;
using TeacherWebApi.Models;
using Ruoyu.Study.Mistake.Contract.Protos;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using StudentProto = Ruoyu.Study.Student.Contract.Protos;

namespace TeacherWebApi.Tests;

public class TestBase
{
    protected Mock<HttpMessageHandler> _mockIdentityHttpHandler;
    protected Mock<IHttpClientFactory> _mockHttpClientFactory;
    protected HttpClient _mockIdentityHttpClient;
    protected Mock<StudentProto.StudentLearningGrpcService.StudentLearningGrpcServiceClient> _mockStudentClient;
    protected Mock<MistakeGrpcService.MistakeGrpcServiceClient> _mockMistakeClient;
    protected Mock<StudentProto.StudentLearningGrpcService.StudentLearningGrpcServiceClient> _mockStudentLearningClient;
    protected Mock<IStudentInfoFetcher> _mockStudentInfoFetcher;
    protected Mock<TeacherDbService> _mockTeacherDbService;
    protected Mock<ILogger<AuthController>> _mockAuthLogger;
    protected Mock<ILogger<TeacherDbService>> _mockTeacherDbLogger;
    protected Mock<IServiceProvider> _mockServiceProvider;
    protected Mock<IConfiguration> _mockConfiguration;

    public TestBase()
    {
        _mockIdentityHttpHandler = new Mock<HttpMessageHandler>();
        _mockIdentityHttpClient = new HttpClient(_mockIdentityHttpHandler.Object)
        {
            BaseAddress = new Uri("http://localhost:5002")
        };
        _mockHttpClientFactory = new Mock<IHttpClientFactory>();
        _mockHttpClientFactory
            .Setup(f => f.CreateClient("IdentityService"))
            .Returns(_mockIdentityHttpClient);

        _mockStudentClient = new Mock<StudentProto.StudentLearningGrpcService.StudentLearningGrpcServiceClient>();
        _mockMistakeClient = new Mock<MistakeGrpcService.MistakeGrpcServiceClient>();
        _mockStudentLearningClient = new Mock<StudentProto.StudentLearningGrpcService.StudentLearningGrpcServiceClient>();
        _mockStudentInfoFetcher = new Mock<IStudentInfoFetcher>();
        _mockAuthLogger = new Mock<ILogger<AuthController>>();
        _mockTeacherDbLogger = new Mock<ILogger<TeacherDbService>>();
        _mockServiceProvider = new Mock<IServiceProvider>();
        _mockConfiguration = new Mock<IConfiguration>();
        _mockConfiguration.Setup(c => c["IdentityService:Authority"]).Returns("http://localhost:5002");

        // 使用构造函数参数创建 TeacherDbService 的 mock
        _mockTeacherDbService = new Mock<TeacherDbService>(_mockServiceProvider.Object, _mockTeacherDbLogger.Object);
    }

    protected void SetupIdentityHttpSuccess(IdentityTokenResponse response)
    {
        _mockIdentityHttpHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = JsonContent.Create(response)
            });
    }

    protected void SetupIdentityHttpFailure(System.Net.HttpStatusCode statusCode)
    {
        _mockIdentityHttpHandler.Protected()
            .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
            .ReturnsAsync(new HttpResponseMessage(statusCode));
    }
}
