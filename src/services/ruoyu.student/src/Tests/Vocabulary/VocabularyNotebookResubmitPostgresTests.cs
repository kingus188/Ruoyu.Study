using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Services;
using Xunit;

namespace Ruoyu.Study.Student.Domain.Tests;

/// <summary>
/// Resubmitting a rejected notebook item on real PostgreSQL (ADR-0027): the in-place and changed-key writes commit,
/// and a request that loses a race to a concurrent write of the same row or the same new key answers
/// VocabNotebookItemNotRejectedException with the winner's committed state intact and no duplicate row.
/// </summary>
public sealed class VocabularyNotebookResubmitPostgresTests
{
    [Fact]
    public async Task InPlaceAndChangedKeyResubmissionsCommit()
    {
        await using var f = await FreeReviewFixture.CreateAsync();
        var same = await RejectedAsync(f, "qwzx", "乱码");
        var moved = await RejectedAsync(f, "gonna", "将要");
        await using var context = f.Context();
        var service = Service(context, new Catalog());

        var inPlace = await service.ResubmitAsync(f.StudentId, same, "qwzx", "n.", "乱码");
        var changed = await service.ResubmitAsync(f.StudentId, moved, "going to", null, "将要");

        Assert.Equal((same, "sub-new-qwzx"), (inPlace.Item.Id, inPlace.Item.SubmissionId));
        Assert.NotEqual(moved, changed.Item.Id);
        Assert.Equal(
            $"{same}|qwzx|2|sub-new-qwzx||1;{changed.Item.Id}|going to|2|sub-new-going to||1",
            await f.ScalarAsync("SELECT string_agg(concat_ws('|', id, word_key, status, submission_id, coalesce(review_comment, ''), added_by), ';' ORDER BY word_key DESC) FROM vocab_notebook_item"));
    }

    [Fact]
    public async Task ALosingWriteToTheSameRowAnswersNotRejected()
    {
        await using var f = await FreeReviewFixture.CreateAsync();
        var item = await RejectedAsync(f, "qwzx", "乱码");
        await using var winner = f.Context();
        await using var transaction = await winner.Database.BeginTransactionAsync();
        await winner.Database.ExecuteSqlAsync(
            $"UPDATE vocab_notebook_item SET status = 2, submission_id = 'sub-winner', review_comment = NULL WHERE id = {item}");
        await using var context = f.Context();

        // The loser reads the committed rejected row, then its update waits for the winner's row lock.
        var loser = Service(context, new Catalog()).ResubmitAsync(f.StudentId, item, "qwzx", null, "乱码");
        await WaitForLockAsync(f, loser);
        await transaction.CommitAsync();

        await Assert.ThrowsAsync<VocabNotebookItemNotRejectedException>(() => loser);
        Assert.Equal($"{item}|2|sub-winner|",
            await f.ScalarAsync("SELECT string_agg(concat_ws('|', id, status, submission_id, coalesce(review_comment, '')), ';') FROM vocab_notebook_item"));
    }

    [Fact]
    public async Task ALosingInsertOfTheNewKeyAnswersNotRejected()
    {
        await using var f = await FreeReviewFixture.CreateAsync();
        var item = await RejectedAsync(f, "gonna", "将要");
        var added = Guid.NewGuid();
        await using var winner = f.Context();
        await using var transaction = await winner.Database.BeginTransactionAsync();
        await winner.Database.ExecuteSqlRawAsync(Insert(added, f.StudentId, "going to", "将要", 2, "sub-winner", null));
        await using var context = f.Context();

        // The loser's snapshot has no row for the new key, so its insert waits for the winner's uncommitted one.
        var loser = Service(context, new Catalog()).ResubmitAsync(f.StudentId, item, "going to", null, "将要");
        await WaitForLockAsync(f, loser);
        await transaction.CommitAsync();

        await Assert.ThrowsAsync<VocabNotebookItemNotRejectedException>(() => loser);
        Assert.Equal($"{item}|gonna|3|sub-gonna|没通过;{added}|going to|2|sub-winner|",
            await f.ScalarAsync("SELECT string_agg(concat_ws('|', id, word_key, status, submission_id, coalesce(review_comment, '')), ';' ORDER BY status DESC) FROM vocab_notebook_item"));
    }

    private static VocabularyNotebookService Service(StudentDbContext context, IVocabularyNotebookCatalog catalog) => new(
        new StudentProfileRepository(context), new VocabNotebookRepository(context), new MemoryCardRepository(context), catalog, new UnitOfWork(context));

    private static async Task<Guid> RejectedAsync(FreeReviewFixture f, string word, string meaning)
    {
        var id = Guid.NewGuid();
        await f.ExecuteAsync(Insert(id, f.StudentId, word, meaning, 3, "sub-" + word, "没通过"));
        return id;
    }

    private static string Insert(Guid id, Guid student, string word, string meaning, int status, string submission, string? comment) =>
        "INSERT INTO vocab_notebook_item (id, student_id, word_key, meaning_key, word, meaning, status, submission_id, review_comment, added_by, added_at, updated_at) " +
        $"VALUES ('{id}', '{student}', '{word}', '{meaning}', '{word}', '{meaning}', {status}, '{submission}', {(comment is null ? "NULL" : $"'{comment}'")}, 1, now(), now())";

    /// <summary>Waits until a session of the test database waits for a lock, or fails if the request finished first.</summary>
    private static async Task WaitForLockAsync(FreeReviewFixture f, Task request)
    {
        for (var attempt = 0; attempt < 200; attempt++)
        {
            if (request.IsCompleted) await request;
            if (await f.ScalarAsync("SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'") != "0")
                return;
            await Task.Delay(50);
        }

        throw new TimeoutException("The resubmission never waited for the concurrent write.");
    }

    private sealed class Catalog : IVocabularyNotebookCatalog
    {
        public Task<IReadOnlyList<VocabCatalogMeaning>> SearchAsync(string keyword, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<VocabCatalogMeaning>>([]);

        public Task<VocabMeaningSubmission> SubmitAsync(string word, string? partOfSpeech, string meaning, CancellationToken cancellationToken = default) =>
            Task.FromResult(new VocabMeaningSubmission("sub-new-" + word, VocabSubmissionStatus.Pending, word, partOfSpeech, meaning,
                word.ToLowerInvariant(), meaning, false, null, null, null, null, null, null, null, null));

        public Task<IReadOnlyList<VocabMeaningSubmission>> LookupAsync(IReadOnlyCollection<string> ids, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<VocabMeaningSubmission>>([]);
    }
}
