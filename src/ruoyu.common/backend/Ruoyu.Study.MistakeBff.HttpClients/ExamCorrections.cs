using System.Text.Json;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace Ruoyu.Study.MistakeBff.HttpClients;

public static class ExamCorrections
{
    public const int PageSize = 20;

    public static async Task<object> ReadAsync(IMistakeHttpClient client, Guid student, Guid exam, int subject,
        int page, CancellationToken ct)
    {
        var result = await client.GetMistakeItemListAsync(student.ToString("D"), subject, 0,
            MistakeReviewStatus.Confirmed, page, PageSize, ct, exam);
        if (result?.ExamId != exam) throw new EmendaFailureException(503, "EXAM_FILTER_UNSUPPORTED");
        if (result is not { PageMeta: { TotalCount: >= 0, Size: PageSize } meta, Items: not null } ||
            meta.Page != page || meta.TotalPages != (meta.TotalCount + (long)PageSize - 1) / PageSize ||
            result.Items.Count != Math.Clamp(meta.TotalCount - (long)(page - 1) * PageSize, 0, PageSize))
            throw new JsonException();
        var ids = new HashSet<Guid>();
        var items = result.Items.Select(item =>
        {
            if (item is not { ReviewStatus: MistakeReviewStatus.Confirmed, Content: { } content } ||
                !Guid.TryParse(item.Id, out var id) || id == Guid.Empty || !ids.Add(id) ||
                !Guid.TryParse(item.StudentId, out var owner) || owner != student || item.Subject != subject ||
                item.SourceExam is { } source && source.Id != exam) throw new JsonException();
            return new { id, content.Statement, content.StudentAnswer, content.ReferenceAnswer, content.Explanation };
        }).ToArray();
        return new { success = true, data = new { examId = exam, items, pageMeta = meta, hasMore = page < meta.TotalPages } };
    }
}
