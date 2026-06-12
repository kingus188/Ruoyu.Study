using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Ruoyu.Study.Student.Domain.Services;

public interface IUploadDispatcher
{
    Task<bool> IsHomeworkServiceAvailableAsync();
    Task<bool> IsMistakeServiceAvailableAsync();
    Task<bool> DispatchToHomeworkAsync(string studentId, int subject, int grade, List<string> imagePaths, string? comments);
    Task<bool> DispatchToMistakeAsync(string studentId, int subject, int grade, List<string> imagePaths, string? comments, string sourceUploadId);
    Task<MistakeSubmitResult> SubmitMistakeUploadAsync(
        string studentId,
        int subject,
        int grade,
        IReadOnlyList<string> imagePaths,
        string? comments,
        string sourceUploadId,
        CancellationToken cancellationToken);
}

public class MistakeSubmitResult
{
    public bool Success { get; init; }
    public string ErrorMessage { get; init; } = string.Empty;
    public List<string> CreatedItemIds { get; init; } = new();
}
