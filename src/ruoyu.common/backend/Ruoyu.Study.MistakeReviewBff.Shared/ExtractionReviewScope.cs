using System.Security.Claims;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.PortalAuthBff.Shared.Emenda;

namespace Ruoyu.Study.MistakeReviewBff.Shared;

internal static class ExtractionReviewScope
{
    private static bool IsExtraction(PendingReviewUploadDto upload) =>
        upload.SourceUploadId?.StartsWith("extract:", StringComparison.Ordinal) == true;

    internal static async Task<List<PendingReviewUploadDto>> FilterAsync(List<PendingReviewUploadDto> uploads,
        ClaimsPrincipal user, IStudentHttpClient students, CancellationToken ct)
    {
        if (!uploads.Any(IsExtraction)) return uploads;
        var allowed = await LinkedStudentsAsync(user, students, ct);
        return uploads.Where(upload => !IsExtraction(upload) || allowed.Contains(upload.StudentId)).ToList();
    }

    /// <summary>Item reads apply the same staff-to-student association as the extraction queue and the Emenda routes.</summary>
    internal static async Task<bool> AllowsItemAsync(MistakeItemDto item, ClaimsPrincipal user, IStudentHttpClient students, CancellationToken ct) =>
        item.SourceUploadId?.StartsWith("extract:", StringComparison.Ordinal) != true
            || (await LinkedStudentsAsync(user, students, ct)).Contains(item.StudentId);

    private static async Task<HashSet<string>> LinkedStudentsAsync(ClaimsPrincipal user, IStudentHttpClient students, CancellationToken ct)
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

    internal static void VerifyItems(PendingReviewUploadDto upload, List<MistakeItemDto> items)
    {
        if (IsExtraction(upload) && items.Any(item => !string.Equals(item.StudentId, upload.StudentId, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(item.SourceUploadId, upload.SourceUploadId, StringComparison.Ordinal)))
            throw new EmendaResourceException(502, "EMENDA_INVALID_RESPONSE");
    }
}
