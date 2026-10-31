using Npgsql;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>ADR-0027 vocab_notebook_item：真实 PostgreSQL 上的迁移结构、CHECK 约束、键唯一与学生级联删除。</summary>
public sealed class VocabularyNotebookPostgresTests
{
    [Fact]
    public async Task NotebookTableEnforcesLocationOwnerAndKeyAndCascadesWithTheStudent()
    {
        await using var f = await FreeReviewFixture.CreateAsync();
        await using (var context = f.Context())
        {
            var repository = new VocabNotebookRepository(context);
            await repository.AddAsync(Item(f.StudentId, VocabNotebookItemStatus.Ready));
            await repository.AddAsync(Item(f.StudentId, VocabNotebookItemStatus.Pending, "other"));
            await context.SaveChangesAsync();
            var listed = await repository.ListAsync(f.StudentId);
            Assert.Equal(2, listed.Count);
        }

        var student = f.StudentId;
        await AssertViolationAsync(f, $"INSERT INTO vocab_notebook_item VALUES ('{Guid.NewGuid()}','{student}','w','m','w',NULL,'m',1,NULL,NULL,NULL,'s',1,NULL,now(),now())", "23514");
        await AssertViolationAsync(f, $"INSERT INTO vocab_notebook_item VALUES ('{Guid.NewGuid()}','{student}','w2','m','w',NULL,'m',2,NULL,NULL,NULL,'s',2,NULL,now(),now())", "23514");
        await AssertViolationAsync(f, $"INSERT INTO vocab_notebook_item VALUES ('{Guid.NewGuid()}','{student}','apple','苹果','w',NULL,'m',2,NULL,NULL,NULL,'s',1,NULL,now(),now())", "23505");

        await f.ExecuteAsync($"DELETE FROM student_profile WHERE id='{student}'");
        Assert.Equal("0", await f.ScalarAsync("SELECT count(*) FROM vocab_notebook_item"));
    }

    private static VocabNotebookItemModel Item(Guid studentId, VocabNotebookItemStatus status, string word = "apple") => new()
    {
        Id = Guid.NewGuid(),
        StudentId = studentId,
        WordKey = word,
        MeaningKey = "苹果",
        Word = word,
        Meaning = "苹果",
        Status = status,
        BookId = status == VocabNotebookItemStatus.Ready ? "book" : null,
        WordId = status == VocabNotebookItemStatus.Ready ? "word" : null,
        MeaningId = status == VocabNotebookItemStatus.Ready ? "meaning" : null,
        SubmissionId = status == VocabNotebookItemStatus.Pending ? "submission" : null,
        AddedBy = VocabNotebookActorType.Student,
        AddedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };

    private static async Task AssertViolationAsync(FreeReviewFixture f, string sql, string sqlState)
    {
        var error = await Assert.ThrowsAsync<PostgresException>(() => f.ExecuteAsync(sql));
        Assert.Equal(sqlState, error.SqlState);
    }
}
