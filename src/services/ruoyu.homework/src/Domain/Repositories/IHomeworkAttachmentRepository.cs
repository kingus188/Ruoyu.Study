using Ruoyu.Study.Homework.Domain.Models;

namespace Ruoyu.Study.Homework.Domain.Repositories;

public interface IHomeworkAttachmentRepository
{
    Task<List<HomeworkAttachmentModel>> GetAsync(Guid homeworkId);
    Task RegisterUploadsAsync(Guid homeworkId, string studentId, List<string> paths);
    Task ReplaceAsync(HomeworkModel homework, List<HomeworkAttachmentModel> attachments);
}
