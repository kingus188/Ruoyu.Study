using System.Collections.Generic;
using System.Threading.Tasks;

namespace Ruoyu.Study.Student.Domain.Services;

public class ImageGroup
{
    public List<int> ImageIndices { get; set; } = new();
    public int Subject { get; set; }
    public int Grade { get; set; }
    public string? Description { get; set; }
}

public class AnalysisResult
{
    public List<ImageGroup> Groups { get; set; } = new();
    public string? RawResponse { get; set; }
    public bool Skipped { get; set; }

    public bool HasGroups => Groups != null && Groups.Count > 0;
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
            Groups = new List<ImageGroup>(),
            Skipped = true
        });
    }
}
