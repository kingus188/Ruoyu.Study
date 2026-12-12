using System.Security.Claims;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Emenda;

namespace Ruoyu.Study.MistakeReviewBff.Shared;

internal static class ExtractionReviewScope
{
    internal static bool IsExtraction(MistakeItemDto item) =>
        item.SourceKind == MistakeSourceKind.Extraction || item.SourceUploadId?.StartsWith("extract:", StringComparison.Ordinal) == true;

    internal static async Task<bool> AllowsItemAsync(MistakeItemDto item, ClaimsPrincipal user, IStudentHttpClient students, CancellationToken ct) =>
        !IsExtraction(item)
            || (await LinkedStudentsAsync(user, students, ct)).Contains(item.StudentId);

    internal static async Task<HashSet<string>> LinkedStudentsAsync(ClaimsPrincipal user, IStudentHttpClient students, CancellationToken ct)
    {
        var account = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(account)) throw new EmendaResourceException(403, "EMENDA_FORBIDDEN");
        StudentsByAccountResult mapping;
        try
        {
            mapping = await students.GetStudentsByIdentityAccountIdStrictAsync(account, ct);
            if (mapping?.Students is null) throw new InvalidDataException();
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception) { throw new EmendaResourceException(503, "EMENDA_STUDENT_SCOPE_UNAVAILABLE"); }
        return mapping.Students.Select(student => student.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
