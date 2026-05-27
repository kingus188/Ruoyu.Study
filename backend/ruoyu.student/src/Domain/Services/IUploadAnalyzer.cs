using System.Collections.Generic;
using System.Threading.Tasks;

namespace Ruoyu.Study.Student.Domain.Services;

public enum UploadClassification
{
    Unknown = 0,
    Homework = 1,
    Mistake = 2
}

public class AnalysisResult
{
    public UploadClassification Classification { get; set; } = UploadClassification.Unknown;
    public int Subject { get; set; }
    public int Grade { get; set; }
    public string? RawResponse { get; set; }
    public bool Skipped { get; set; }
}

public interface IUploadAnalyzer
{
    Task<AnalysisResult> AnalyzeAsync(string studentId, List<string> imagePaths);
}

public class PlaceholderUploadAnalyzer : IUploadAnalyzer
{
    public Task<AnalysisResult> AnalyzeAsync(string studentId, List<string> imagePaths)
    {
        return Task.FromResult(new AnalysisResult
        {
            Classification = UploadClassification.Unknown,
            Subject = 0,
            Grade = 0,
            Skipped = true
        });
    }
}
