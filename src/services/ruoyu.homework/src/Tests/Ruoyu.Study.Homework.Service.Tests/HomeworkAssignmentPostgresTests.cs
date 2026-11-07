using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Ruoyu.Study.Homework.Database;
using Ruoyu.Study.Homework.Database.Entities;
using Ruoyu.Study.Homework.Database.Repositories;
using Ruoyu.Study.Homework.Domain.Models;
using Ruoyu.Study.Homework.Domain.Repositories;
using Ruoyu.Study.Homework.Domain.Services;

namespace Ruoyu.Study.Homework.Service.Tests;

public sealed class HomeworkAssignmentPostgresTests
{
    [HomeworkPostgresFact]
    public async Task Migration_PreservesOldHomeworkAndSubmissionImages_AndIsRepeatable()
    {
        await WithDatabase(async options =>
        {
            await using var db = new HomeworkDbContext(options);
            var homework = await SeedAsync(db);
            var detail = await db.HomeworkDetails.SingleAsync();
            detail.ImagePaths = new() { "old/submission.jpg" };
            detail.SubmittedAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlRawAsync("DROP TABLE homework_attachment; DROP TABLE homework_image_cleanup; ALTER TABLE homework DROP COLUMN deleted_at, DROP COLUMN assignment_version");
            db.ChangeTracker.Clear();
            await DatabaseInitializer.InitializeAsync(db, NullLoggerFactory.Instance);
            await DatabaseInitializer.InitializeAsync(db, NullLoggerFactory.Instance);
            var original = await db.Homeworks.SingleAsync();
            original.Id.Should().Be(homework.Id);
            original.AssignmentVersion.Should().Be(0);
            original.DeletedAt.Should().BeNull();
            (await db.HomeworkDetails.SingleAsync()).ImagePaths.Should().Equal("old/submission.jpg");
            (await db.HomeworkAttachments.CountAsync()).Should().Be(0);
            var delete = () => Service(db).DeleteAssignmentAsync(homework.Id, homework.TeacherId!.Value);
            await delete.Should().ThrowAsync<HomeworkValidationException>().Where(e => e.ErrorCode == "HOMEWORK_ALREADY_SUBMITTED");
        });
    }

    [HomeworkPostgresFact]
    public async Task SubmissionWinsRace_DeleteRollsBackAttachmentRemovalAndCleanupQueue()
    {
        await WithDatabase(async options =>
        {
            await using var deleting = new HomeworkDbContext(options);
            var homework = await SeedAsync(deleting);
            deleting.HomeworkAttachments.Add(new() { HomeworkId = homework.Id, Kind = "image",
                ImagePath = $"uploads/homework_assignments/{homework.Id:D}/{homework.StudentId}/{Guid.NewGuid():N}.jpg" });
            await deleting.SaveChangesAsync();
            await using var submitting = new HomeworkDbContext(options);
            var gate = new BeforeSave(deleting, async () =>
                (await Service(submitting).SubmitHomeworkAsync(homework.Id, homework.StudentId, null, "Student answer")).Should().BeTrue());
            var delete = () => Service(deleting, gate).DeleteAssignmentAsync(homework.Id, homework.TeacherId!.Value);
            await delete.Should().ThrowAsync<HomeworkValidationException>().Where(e => e.ErrorCode == "HOMEWORK_CONFLICT");
            await using var verify = new HomeworkDbContext(options);
            (await verify.Homeworks.SingleAsync()).Status.Should().Be(2);
            (await verify.HomeworkDetails.SingleAsync()).SubmissionComments.Should().Be("Student answer");
            (await verify.HomeworkAttachments.CountAsync()).Should().Be(1);
            (await verify.HomeworkImageCleanup.CountAsync()).Should().Be(0);
        });
    }

    [HomeworkPostgresFact]
    public async Task DeletionWinsRace_StudentSubmissionCannotResurrectDeletedHomework()
    {
        await WithDatabase(async options =>
        {
            await using var submitting = new HomeworkDbContext(options);
            var homework = await SeedAsync(submitting);
            await using var deleting = new HomeworkDbContext(options);
            var gate = new BeforeSave(submitting, async () =>
                await Service(deleting).DeleteAssignmentAsync(homework.Id, homework.TeacherId!.Value));
            var submit = () => Service(submitting, gate).SubmitHomeworkAsync(homework.Id, homework.StudentId, null, "Student answer");
            await submit.Should().ThrowAsync<HomeworkValidationException>().Where(e => e.ErrorCode == "HOMEWORK_CONFLICT");
            await using var verify = new HomeworkDbContext(options);
            (await verify.Homeworks.CountAsync()).Should().Be(0);
            (await verify.HomeworkDetails.IgnoreQueryFilters().SingleAsync()).SubmittedAt.Should().BeNull();
            (await verify.HomeworkProcessLogs.IgnoreQueryFilters().CountAsync(log => log.Action == 2)).Should().Be(0);
        });
    }

    [HomeworkPostgresFact]
    public async Task DailySubmissionWinsRace_DeleteCannotRemoveCheckInTask()
    {
        await WithDatabase(async options =>
        {
            await using var deleting = new HomeworkDbContext(options);
            var homework = await SeedAsync(deleting, "PeriodicCheckIn");
            await using var submitting = new HomeworkDbContext(options);
            var gate = new BeforeSave(deleting, async () => await Service(submitting).DailySubmitAsync(
                homework.Id, Guid.Parse(homework.StudentId), DateOnly.FromDateTime(DateTime.UtcNow),
                new() { $"uploads/homework/{homework.Id:D}/{homework.StudentId}/{Guid.NewGuid():N}.jpg" }, 0));
            var delete = () => Service(deleting, gate).DeleteAssignmentAsync(homework.Id, homework.TeacherId!.Value);
            await delete.Should().ThrowAsync<HomeworkValidationException>().Where(e => e.ErrorCode == "HOMEWORK_CONFLICT");
            await using var verify = new HomeworkDbContext(options);
            (await verify.Homeworks.CountAsync()).Should().Be(1);
            (await verify.HomeworkDailySubmissions.CountAsync()).Should().Be(1);
        });
    }

    private static HomeworkDomainService Service(HomeworkDbContext db, IUnitOfWork? unitOfWork = null) =>
        new(new HomeworkRepository(db), new HomeworkDetailRepository(db), new HomeworkProcessLogRepository(db),
            new HomeworkDailySubmissionRepository(db), unitOfWork ?? new UnitOfWork(db),
            NullLogger<HomeworkDomainService>.Instance, null, new HomeworkAttachmentRepository(db));

    private static async Task<HomeworkModel> SeedAsync(HomeworkDbContext db, string type = "Normal")
    {
        var homework = new HomeworkModel { StudentId = Guid.NewGuid().ToString(), TeacherId = Guid.NewGuid(),
            Subject = 1, Title = "Historical assignment", HomeworkType = type };
        if (type == "Normal") await Service(db).CreateHomeworkAsync(homework, null, "Original instructions");
        else await Service(db).CreatePeriodicTaskAsync(new() { homework.StudentId }, homework.TeacherId!.Value,
            1, homework.Title, 7, DateOnly.FromDateTime(DateTime.UtcNow), null, homework.Id);
        return homework;
    }

    private static async Task WithDatabase(Func<DbContextOptions<HomeworkDbContext>, Task> action)
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable(HomeworkPostgresFactAttribute.Variable))
            { Database = "homework_attachments_" + Guid.NewGuid().ToString("N") };
        var options = new DbContextOptionsBuilder<HomeworkDbContext>().UseNpgsql(connection.ConnectionString).Options;
        await using var db = new HomeworkDbContext(options);
        try { await db.Database.EnsureCreatedAsync(); await action(options); }
        finally { await db.Database.EnsureDeletedAsync(); }
    }

    private sealed class BeforeSave(HomeworkDbContext db, Func<Task> otherWrite) : IUnitOfWork
    {
        public async Task<int> SaveChangesAsync() { await otherWrite(); return await new UnitOfWork(db).SaveChangesAsync(); }
    }
}
