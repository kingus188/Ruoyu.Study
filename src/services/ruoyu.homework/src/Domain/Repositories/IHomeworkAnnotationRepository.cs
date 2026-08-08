using Ruoyu.Study.Homework.Domain.Models;

namespace Ruoyu.Study.Homework.Domain.Repositories;

public interface IHomeworkAnnotationRepository
{
    Task<List<HomeworkAnnotationModel>> GetByHomeworkIdAsync(Guid homeworkId);
    Task<HomeworkAnnotationModel?> GetByHomeworkAndSourceAsync(Guid homeworkId, string sourceImagePath);
    Task<HomeworkAnnotationModel?> GetByIdAsync(Guid id);
    Task<HomeworkAnnotationRevisionModel?> GetRevisionAsync(Guid revisionId);
    Task AddAsync(HomeworkAnnotationModel annotation);
    Task AddRevisionAsync(HomeworkAnnotationRevisionModel revision);
    Task UpdateAsync(HomeworkAnnotationModel annotation);
    Task<List<string>> GetRenderedImageReferencesAsync();
}
