using Microsoft.AspNetCore.Http;

namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public interface IEmendaHttpClient
{
    Task<List<EmendaJob>> ListJobsAsync(string studentId, int page, CancellationToken ct = default);
    Task<EmendaJob> GetJobAsync(Guid id, CancellationToken ct = default);
    Task<EmendaJob> UploadAsync(string studentId, int grade, string sourceKey, IReadOnlyList<IFormFile> images, CancellationToken ct = default);
    Task<EmendaJob> ReviseAsync(EmendaJob job, Guid key, string reason, List<EmendaQuestion> questions, CancellationToken ct);
    Task<EmendaJob> RetryAsync(Guid id, Guid requestKey, CancellationToken ct = default);
    Task<EmendaSnapshot> GetVersionAsync(Guid id, int version, CancellationToken ct = default);
    Task<EmendaImage> ReadSourceAsync(Guid job, Guid source, CancellationToken ct = default);
    Task<EmendaImage> ReadCropAsync(Guid job, Guid question, int version, int index, CancellationToken ct = default);
    Task<MistakeItemDto?> GetMistakeAsync(Guid id, CancellationToken ct = default);
    Task<ReviewMistakeItemResult> ReviewAsync(Guid job, Guid question, int expectedVersion, Guid item, int reviewStatus, string reviewerId, string? rootCause, string? returnReason, CancellationToken ct = default);
    Task<List<EmendaPractice>> GetPracticesAsync(Guid item, CancellationToken ct = default);
    Task<EmendaPractice> AddPracticeAsync(Guid item, string studentId, string answer, bool isCorrect, string? comments, CancellationToken ct = default);
}
