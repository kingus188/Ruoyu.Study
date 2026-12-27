using Microsoft.AspNetCore.Http;

namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public interface IEmendaHttpClient
{
    Task<EmendaCollectionResponse> ReportAsync(ExamReportCall call, CancellationToken ct);
    Task<EmendaCollectionResponse> CollectionAsync(Guid student, HttpMethod method, string resource,
        HttpContent? body, bool image, CancellationToken ct);
    Task<List<EmendaJob>> ListJobsAsync(string studentId, int page, CancellationToken ct = default);
    Task<EmendaJob> WithResultSummaryAsync(EmendaJob job, CancellationToken ct, IReadOnlySet<int>? subjects = null);
    Task<EmendaJob> GetJobAsync(Guid id, CancellationToken ct = default);
    Task<EmendaJob> SubmitPagesAsync(string studentId, Guid[] pages, CancellationToken ct = default);
    Task<EmendaJob> UploadAsync(string studentId, IReadOnlyList<IFormFile> images, CancellationToken ct = default);
    Task<string> AdjustQuestionAsync(EmendaJob job, EmendaQuestionView target, int expectedVersion, Guid key, string instruction, CancellationToken ct);
    Task<string> ReanalyzeAsync(EmendaJob job, int expectedVersion, Guid requestKey, string instruction, int[] allowedSubjects, CancellationToken ct);
    Task<(bool JobArchived, bool JobDeleted)> RemoveMistakeAsync(EmendaJob job, EmendaQuestionView target, CancellationToken ct);
    /// <summary>Queues an upload waiting in AwaitingStart; an already started job is returned unchanged.</summary>
    Task<EmendaJob> StartAsync(Guid id, CancellationToken ct = default);
    Task<EmendaJob> RetryAsync(Guid id, Guid requestKey, CancellationToken ct = default);
    Task<EmendaImage> ReadSourceAsync(Guid job, Guid source, CancellationToken ct = default);
    Task<EmendaImage> ReadCropAsync(Guid job, Guid question, int version, int index, CancellationToken ct = default);
    /// <summary>A display variant (medium/small/thumbnail JPEG) of a retained original; the caller checks job ownership first.</summary>
    Task<EmendaImage> ReadSourceVariantAsync(Guid job, Guid source, string size, CancellationToken ct = default);
    /// <summary>A display variant of a current crop; the caller checks job ownership and subject first.</summary>
    Task<EmendaImage> ReadCropVariantAsync(Guid job, Guid question, int version, int index, string size, CancellationToken ct = default);
    /// <summary>Any picture of a mistake (extraction or legacy) at a display size; the caller checks the item first.</summary>
    Task<EmendaImage> ReadMistakeImageAsync(Guid item, int index, string size, CancellationToken ct = default);
    Task<Dictionary<Guid, EmendaReviewItem>> GetReviewItemsAsync(EmendaJob job, CancellationToken ct);
    Task<MistakeItemDto?> GetMistakeAsync(Guid id, CancellationToken ct = default);
    Task<ReviewMistakeItemResult> ReviewAsync(Guid job, Guid question, int expectedVersion, Guid item, int reviewStatus, string reviewerId, string? returnReason, CancellationToken ct = default);
}
