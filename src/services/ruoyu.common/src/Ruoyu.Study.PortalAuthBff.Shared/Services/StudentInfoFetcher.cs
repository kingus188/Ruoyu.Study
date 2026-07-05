using Grpc.Core;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Common.Constants;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.Student.Contract.Protos;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

/// <summary>
/// Default <see cref="IStudentInfoFetcher"/> implementation backed by
/// <c>StudentLearningGrpcServiceClient</c>. Encapsulates the gRPC call, grade-name mapping,
/// and <c>RpcException</c> fallback that was previously duplicated across all three portals.
/// </summary>
public class StudentInfoFetcher : IStudentInfoFetcher
{
    private readonly StudentLearningGrpcService.StudentLearningGrpcServiceClient _studentClient;
    private readonly ILogger<StudentInfoFetcher> _logger;

    public StudentInfoFetcher(
        StudentLearningGrpcService.StudentLearningGrpcServiceClient studentClient,
        ILogger<StudentInfoFetcher> logger)
    {
        _studentClient = studentClient;
        _logger = logger;
    }

    public async Task<List<StudentInfo>> FetchAsync(string userId, CancellationToken cancellationToken = default)
    {
        try
        {
            var studentResponse = await _studentClient.GetStudentsByIdentityAccountIdAsync(
                new GetStudentsByAccountIdRequest { AccountId = userId },
                cancellationToken: cancellationToken);

            if (studentResponse.Students.Count == 0)
            {
                return [];
            }

            return studentResponse.Students.Select(p => new StudentInfo
            {
                Id = p.Id,
                Name = p.Name,
                Grade = (int)p.Grade,
                GradeName = GradeConstants.DisplayNames.TryGetValue((int)p.Grade, out var name) ? name : "其他",
                IsDefault = p.IsDefault
            }).ToList();
        }
        catch (RpcException ex)
        {
            _logger.LogWarning(ex, "学生服务查询失败, UserId: {UserId}", userId ?? "unknown");
            return [];
        }
    }
}
