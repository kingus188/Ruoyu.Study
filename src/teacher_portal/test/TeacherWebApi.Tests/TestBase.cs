using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using Moq;
using TeacherWebApi.Database;
using TeacherWebApi.Controllers;
using QuantumZhou.Identity.Contract.Protos;
using Ruoyu.Study.Mistake.Contract.Protos;
using StudentProto = Ruoyu.Study.Student.Contract.Protos;

namespace TeacherWebApi.Tests;

public class TestBase
{
    protected Mock<AuthGrpcService.AuthGrpcServiceClient> _mockAuthClient;
    protected Mock<StudentProto.StudentManagementGrpcService.StudentManagementGrpcServiceClient> _mockStudentClient;
    protected Mock<MistakeGrpcService.MistakeGrpcServiceClient> _mockMistakeClient;
    protected Mock<StudentProto.StudentLearningGrpcService.StudentLearningGrpcServiceClient> _mockStudentLearningClient;
    protected Mock<TeacherDbService> _mockTeacherDbService;
    protected Mock<ILogger<AuthController>> _mockAuthLogger;
    protected Mock<ILogger<MistakeController>> _mockMistakeLogger;
    protected Mock<ILogger<TeacherDbService>> _mockTeacherDbLogger;
    protected Mock<IServiceProvider> _mockServiceProvider;
    protected Mock<IConfiguration> _mockConfiguration;

    public TestBase()
    {
        _mockAuthClient = new Mock<AuthGrpcService.AuthGrpcServiceClient>();
        _mockStudentClient = new Mock<StudentProto.StudentManagementGrpcService.StudentManagementGrpcServiceClient>();
        _mockMistakeClient = new Mock<MistakeGrpcService.MistakeGrpcServiceClient>();
        _mockStudentLearningClient = new Mock<StudentProto.StudentLearningGrpcService.StudentLearningGrpcServiceClient>();
        _mockAuthLogger = new Mock<ILogger<AuthController>>();
        _mockMistakeLogger = new Mock<ILogger<MistakeController>>();
        _mockTeacherDbLogger = new Mock<ILogger<TeacherDbService>>();
        _mockServiceProvider = new Mock<IServiceProvider>();
        _mockConfiguration = new Mock<IConfiguration>();
        
        // 使用构造函数参数创建 TeacherDbService 的 mock
        _mockTeacherDbService = new Mock<TeacherDbService>(_mockServiceProvider.Object, _mockTeacherDbLogger.Object);
    }
}
