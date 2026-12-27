using Microsoft.Extensions.Configuration;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared;
using Ruoyu.Study.PortalAuthBff.Shared.Emenda;

namespace Ruoyu.Study.MistakeReviewBff.Shared;

public sealed class TeacherAnalysisReportsController(
    ISubjectResolver subjects, IStudentHttpClient students, IHttpClientFactory clients, IConfiguration config)
    : AnalysisReportsControllerBase(clients, config, "teacher")
{
    protected override async Task<bool> MayReadAsync(Guid student, int? subject, CancellationToken ct)
    {
        if (!subject.HasValue || !(await subjects.GetSubjectIdsAsync(User, ct)).Contains(subject.Value)) return false;
        try
        {
            return (await ExtractionReviewScope.LinkedStudentsAsync(User, students, ct)).Contains(student.ToString("D"));
        }
        catch (EmendaResourceException ex) when (ex.StatusCode == 403) { return false; }
        catch (EmendaResourceException ex) { throw new HttpRequestException("Student access check unavailable.", ex); }
    }
}
