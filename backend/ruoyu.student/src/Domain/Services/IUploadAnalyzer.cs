using System.Collections.Generic;
using System.Threading.Tasks;

namespace Ruoyu.Study.Student.Domain.Services;

public enum UploadClassification
{
    Unknown = 0,
    Homework = 1,
    Mistake = 2
}

public interface IUploadAnalyzer
{
    Task<UploadClassification> AnalyzeAsync(string studentId, List<string> imagePaths);
}

public class PlaceholderUploadAnalyzer : IUploadAnalyzer
{
    public Task<UploadClassification> AnalyzeAsync(string studentId, List<string> imagePaths)
    {
        return Task.FromResult(UploadClassification.Unknown);
    }
}
