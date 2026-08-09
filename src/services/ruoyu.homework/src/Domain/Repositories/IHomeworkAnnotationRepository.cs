using Ruoyu.Study.Homework.Domain.Models;

namespace Ruoyu.Study.Homework.Domain.Repositories;

public interface IHomeworkAnnotationRepository
{
    Task<List<HomeworkAnnotationModel>> GetByHomeworkIdAsync(Guid homeworkId);
    Task<HomeworkAnnotationModel?> GetByHomeworkAndSourceAsync(Guid homeworkId, string sourceImagePath);
    Task AddAsync(HomeworkAnnotationModel annotation);
    Task<bool> TryUpdateAsync(HomeworkAnnotationModel annotation, Guid expectedEditToken);
}
