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

    /// <summary>
    /// 发送给 VL 模型的提示词
    /// </summary>
    public string? Prompt { get; set; }

    /// <summary>
    /// 压缩后的图片 base64 数据 URI 列表（data:image/jpeg;base64,...）
    /// </summary>
    public List<string> CompressedImages { get; set; } = new();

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
