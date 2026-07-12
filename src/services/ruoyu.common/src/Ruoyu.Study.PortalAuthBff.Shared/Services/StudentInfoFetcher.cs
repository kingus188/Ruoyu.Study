using Microsoft.Extensions.Logging;
using Ruoyu.Study.Common.Constants;
using Ruoyu.Study.MistakeBff.GrpcClients;
using Ruoyu.Study.PortalAuthBff.Shared.Models;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

/// <summary>
/// Default <see cref="IStudentInfoFetcher"/> implementation backed by
/// <c>IStudentHttpClient</c>. Encapsulates the HTTP call, grade-name mapping,
/// and error fallback that was previously duplicated across all three portals.
/// </summary>
public class StudentInfoFetcher : IStudentInfoFetcher
{
    private readonly IStudentHttpClient _studentClient;
    private readonly ILogger<StudentInfoFetcher> _logger;

    public StudentInfoFetcher(
        IStudentHttpClient studentClient,
        ILogger<StudentInfoFetcher> logger)
    {
        _studentClient = studentClient;
        _logger = logger;
    }

    public async Task<List<StudentInfo>> FetchAsync(string userId, CancellationToken cancellationToken = default)
    {
        try
        {
            var studentResponse = await _studentClient.GetStudentsByIdentityAccountIdAsync(userId, cancellationToken);

            if (studentResponse.Students.Count == 0)
            {
                return [];
            }

            return studentResponse.Students.Select(p => new StudentInfo
            {
                Id = p.Id,
                Name = p.Name,
                Grade = p.Grade,
                GradeName = GradeConstants.DisplayNames.TryGetValue(p.Grade, out var name) ? name : "其他",
                IsDefault = p.IsDefault
            }).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "学生服务查询失败, UserId: {UserId}", userId ?? "unknown");
            return [];
        }
    }
}
