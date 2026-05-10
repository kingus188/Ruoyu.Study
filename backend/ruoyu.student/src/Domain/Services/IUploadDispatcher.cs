using System.Collections.Generic;
using System.Threading.Tasks;

namespace Ruoyu.Study.Student.Domain.Services;

public interface IUploadDispatcher
{
    Task<bool> IsHomeworkServiceAvailableAsync();
    Task<bool> IsMistakeServiceAvailableAsync();
    Task<bool> DispatchToHomeworkAsync(string studentId, int subject, int grade, List<string> imagePaths, string? comments);
    Task<bool> DispatchToMistakeAsync(string studentId, int subject, int grade, List<string> imagePaths, string? comments, string sourceUploadId);
}
