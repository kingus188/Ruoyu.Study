using Npgsql;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// ADR-0027 vocab_notebook_item：真实 PostgreSQL 上的迁移结构、CHECK 约束、键唯一与学生级联删除。
/// A rejected item (status 3) keeps its submission ID without a location; only it, or a revised ready item, may carry a
/// review comment, and only a revised ready item carries the original text.
/// </summary>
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
            var rejected = Item(f.StudentId, VocabNotebookItemStatus.Rejected, "qwzx");
            rejected.ReviewComment = "不是英文单词";
            await repository.AddAsync(rejected);
            var revised = Item(f.StudentId, VocabNotebookItemStatus.Ready, "zeal");
            revised.Original = new VocabNotebookOriginal("zeal", null, "热情心");
            revised.ReviewComment = "改为常用释义";
            await repository.AddAsync(revised);
            await context.SaveChangesAsync();
            var listed = await repository.ListAsync(f.StudentId);
            Assert.Equal(4, listed.Count);
            var stored = Assert.Single(listed, item => item.Status == VocabNotebookItemStatus.Rejected);
            Assert.Equal(("submission", "不是英文单词", (string?)null), (stored.SubmissionId, stored.ReviewComment, stored.BookId));
            Assert.Null(stored.Original);
            var marked = Assert.Single(listed, item => item.Original is not null);
            Assert.Equal((revised.Id, new VocabNotebookOriginal("zeal", null, "热情心"), "改为常用释义"), (marked.Id, marked.Original, marked.ReviewComment));
        }

        var student = f.StudentId;
        await AssertViolationAsync(f, $"INSERT INTO vocab_notebook_item VALUES ('{Guid.NewGuid()}','{student}','w','m','w',NULL,'m',1,NULL,NULL,NULL,'s',1,NULL,now(),now())", "23514");
        await AssertViolationAsync(f, $"INSERT INTO vocab_notebook_item VALUES ('{Guid.NewGuid()}','{student}','w2','m','w',NULL,'m',2,NULL,NULL,NULL,'s',2,NULL,now(),now())", "23514");
        await AssertViolationAsync(f, $"INSERT INTO vocab_notebook_item VALUES ('{Guid.NewGuid()}','{student}','apple','苹果','w',NULL,'m',2,NULL,NULL,NULL,'s',1,NULL,now(),now())", "23505");
        // Rejected: a submission ID is required and a location is not; a review comment only on rejected items.
        await AssertViolationAsync(f, $"INSERT INTO vocab_notebook_item VALUES ('{Guid.NewGuid()}','{student}','w3','m','w',NULL,'m',3,NULL,NULL,NULL,NULL,1,NULL,now(),now(),NULL)", "23514");
        await AssertViolationAsync(f, $"INSERT INTO vocab_notebook_item VALUES ('{Guid.NewGuid()}','{student}','w4','m','w',NULL,'m',3,'b','w','m','s',1,NULL,now(),now(),NULL)", "23514");
        await AssertViolationAsync(f, $"INSERT INTO vocab_notebook_item VALUES ('{Guid.NewGuid()}','{student}','w5','m','w',NULL,'m',2,NULL,NULL,NULL,'s',1,NULL,now(),now(),'reason')", "23514");
        await AssertViolationAsync(f, $"INSERT INTO vocab_notebook_item VALUES ('{Guid.NewGuid()}','{student}','w6','m','w',NULL,'m',1,'b','w','m',NULL,1,NULL,now(),now(),'reason')", "23514");
        await AssertViolationAsync(f, $"INSERT INTO vocab_notebook_item VALUES ('{Guid.NewGuid()}','{student}','w7','m','w',NULL,'m',4,NULL,NULL,NULL,'s',1,NULL,now(),now(),NULL)", "23514");
        await f.ExecuteAsync($"INSERT INTO vocab_notebook_item VALUES ('{Guid.NewGuid()}','{student}','w8','m','w',NULL,'m',3,NULL,NULL,NULL,'s',2,'{Guid.NewGuid()}',now(),now(),NULL)");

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
        SubmissionId = status == VocabNotebookItemStatus.Ready ? null : "submission",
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
