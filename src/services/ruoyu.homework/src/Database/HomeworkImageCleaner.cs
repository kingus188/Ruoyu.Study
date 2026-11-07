using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.Homework.Domain.Repositories;

namespace Ruoyu.Study.Homework.Database;

public class HomeworkImageCleaner(HomeworkDbContext db, HttpClient client, ILogger<HomeworkImageCleaner> logger)
    : IHomeworkImageCleaner
{
    public async Task<bool> CleanAsync(Guid? homeworkId = null, CancellationToken cancellationToken = default)
    {
        var query = db.HomeworkImageCleanup.AsQueryable();
        if (homeworkId.HasValue) query = query.Where(item => item.HomeworkId == homeworkId);
        var now = DateTimeOffset.UtcNow;
        var pending = await query.Where(item => item.NextAttemptAt == null || item.NextAttemptAt <= now)
            .OrderBy(item => item.CreatedAt).Take(100).ToListAsync(cancellationToken);
        foreach (var group in pending.GroupBy(item => new { item.HomeworkId, item.StudentId }))
        {
            try
            {
                var paths = group.Select(item => item.ImagePath).Distinct().ToList();
                var referenced = await db.HomeworkAttachments.Where(a => paths.Contains(a.ImagePath!))
                    .Select(a => a.ImagePath).ToListAsync(cancellationToken);
                var removable = group.Where(item => !referenced.Contains(item.ImagePath)).ToList();
                // A retained reference supersedes this cleanup request; a future removal queues a new one.
                db.HomeworkImageCleanup.RemoveRange(group.Except(removable));
                if (removable.Count == 0) { await db.SaveChangesAsync(cancellationToken); continue; }
                using var response = await client.PostAsJsonAsync("api/oss/homework-assignment-images/delete", new
                {
                    homeworkId = group.Key.HomeworkId, studentId = group.Key.StudentId,
                    imagePaths = removable.Select(item => item.ImagePath).Distinct().ToList()
                }, cancellationToken);
                response.EnsureSuccessStatusCode();
                db.HomeworkImageCleanup.RemoveRange(removable);
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                // Keep the durable records; a later worker pass retries all paths idempotently.
                logger.LogWarning(ex, "Assignment image cleanup deferred for homework {HomeworkId}", group.Key.HomeworkId);
                // A persistently failing group must not starve later work in the queue.
                foreach (var item in group)
                {
                    db.Entry(item).State = EntityState.Unchanged;
                    item.NextAttemptAt = DateTimeOffset.UtcNow.AddMinutes(1);
                }
                await db.SaveChangesAsync(cancellationToken);
            }
        }
        return !await query.AnyAsync(cancellationToken);
    }
}
