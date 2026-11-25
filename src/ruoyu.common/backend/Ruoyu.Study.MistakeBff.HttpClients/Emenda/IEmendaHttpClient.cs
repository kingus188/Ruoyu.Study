using Microsoft.AspNetCore.Http;

namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public interface IEmendaHttpClient
{
    Task<List<EmendaJob>> ListJobsAsync(string studentId, int page, CancellationToken ct = default);
    Task<EmendaJob> GetJobAsync(Guid id, CancellationToken ct = default);
    Task<EmendaJob> UploadAsync(string studentId, IReadOnlyList<IFormFile> images, CancellationToken ct = default);
    Task<EmendaJob> ReviseAsync(EmendaJob job, Guid key, string reason, List<EmendaQuestion> questions, CancellationToken ct);
    Task<EmendaJob> RetryAsync(Guid id, Guid requestKey, CancellationToken ct = default);
    Task<EmendaSnapshot> GetVersionAsync(Guid id, int version, CancellationToken ct = default);
    Task<EmendaImage> ReadSourceAsync(Guid job, Guid source, CancellationToken ct = default);
    Task<EmendaImage> ReadCropAsync(Guid job, Guid question, int version, int index, CancellationToken ct = default);
    /// <summary>A display variant (medium/small/thumbnail JPEG) of a retained original; the caller checks job ownership first.</summary>
    Task<EmendaImage> ReadSourceVariantAsync(Guid job, Guid source, string size, CancellationToken ct = default);
    /// <summary>A display variant of a current crop; the caller checks job ownership and subject first.</summary>
    Task<EmendaImage> ReadCropVariantAsync(Guid job, Guid question, int version, int index, string size, CancellationToken ct = default);
    /// <summary>Any picture of a mistake (extraction, conversation or legacy) at a display size; the caller checks the item first.</summary>
    Task<EmendaImage> ReadMistakeImageAsync(Guid item, int index, string size, CancellationToken ct = default);
    /// <summary>Deletes an upload task with its unconfirmed mistakes and all images; 409 while a mistake is confirmed.</summary>
    Task<EmendaDeletion> DeleteJobAsync(Guid id, CancellationToken ct = default);
    Task<MistakeItemDto?> GetMistakeAsync(Guid id, CancellationToken ct = default);
    Task<ReviewMistakeItemResult> ReviewAsync(Guid job, Guid question, int expectedVersion, Guid item, int reviewStatus, string reviewerId, string? rootCause, string? returnReason, CancellationToken ct = default);
    Task<List<EmendaPractice>> GetPracticesAsync(Guid item, CancellationToken ct = default);
    Task<EmendaPractice> AddPracticeAsync(Guid item, string studentId, string answer, bool isCorrect, string? comments, CancellationToken ct = default);
}
