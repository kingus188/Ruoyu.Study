namespace Ruoyu.Study.Homework.Domain.Repositories;

public interface IHomeworkImageCleaner
{
    Task<bool> CleanAsync(Guid? homeworkId = null, CancellationToken cancellationToken = default);
}
