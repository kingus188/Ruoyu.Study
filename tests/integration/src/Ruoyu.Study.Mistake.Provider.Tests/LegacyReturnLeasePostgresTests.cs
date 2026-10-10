using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Ruoyu.Study.Mistake.Database;
using Ruoyu.Study.Mistake.Domain.Services;
using Ruoyu.Study.Mistake.Host.Services.Intake;
using Ruoyu.Study.Mistake.Service.Intake;

namespace Ruoyu.Study.Mistake.Service.Tests;

public sealed class LegacyReturnLeasePostgresTests
{
    [Theory]
    [InlineData("Prepared")]
    [InlineData("Sending")]
    public async Task StageReadCannotAdoptSuccessorLeaseAndAuthenticRetryRecoversAsync(string phase)
    {
        await using var f = await SourceIntakeFixture.CreateAsync(sourceStrict: true);
        f.Copy = (source, target) => f.Source.Files.CopyObjectAsync(source, target);
        var id = await LegacyReturnPostgresTests.ReadyAsync(f);
        var pause = new StageReadPause(f, phase);
        var database = new DbContextOptionsBuilder<MistakeDbContext>().UseNpgsql(f.Connection)
            .AddInterceptors(f.Fault, pause).Options;
        var old = new LegacyReturnService(database, new LegacyReturnOptions(true), f.Oss.Object,
            new SourceReturnClient(f.SnapshotHttp, f.Identity)).ReturnAsync(id, f.Actor.ToString(), null, null, 0, 0);
        await pause.Entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
        var journal = new LegacyReturnJournal(f.DatabaseOptions);
        var original = (await journal.GetAsync(id))!;
        await f.SqlAsync($"UPDATE legacy_return SET lease_until=NULL WHERE item_id='{id}'");
        var successor = (await journal.AcquireAsync(id))!;
        Assert.NotEqual(original.OwnerId, successor.OwnerId);
        Assert.Equal(original.Fence + 1, successor.Fence);
        var facts = await FactsAsync(f);
        var reads = f.Reads.Count;
        var effects = f.SideEffects.Count;
        var requests = f.Source.Requests.Count;
        pause.Release.SetResult();
        var failure = await Assert.ThrowsAsync<SourceIntakeException>(() => old);
        Assert.Equal("lease_lost", failure.ErrorKind);
        Assert.Equal(409, failure.StatusCode);
        // Include the exact lease, candidate identities, selections, payload/receipt,
        // item, original history and final logs; even releasing the successor is a failure.
        Assert.Equal(facts, await FactsAsync(f));
        Assert.Equal(reads, f.Reads.Count);
        Assert.Equal(effects, f.SideEffects.Count);
        Assert.Equal(requests, f.Source.Requests.Count);
        await using (var student = f.Source.Context()) Assert.Empty(await student.ReturnedRecordOperations.ToListAsync());

        // Only the legitimate successor releases its lease. A real new call acquires
        // its own next fence and resumes the original operation, rather than adopting it.
        Assert.True(await journal.ReleaseAsync(id, successor.OwnerId, successor.Fence));
        var resumed = await f.LegacyService().ResumeAsync(id);
        Assert.True(resumed.Success);
        Assert.Equal(original.OperationId, resumed.OperationId);
        var completed = (await journal.GetAsync(id))!;
        Assert.NotEqual(successor.OwnerId, completed.OwnerId);
        Assert.Equal(successor.Fence + 1, completed.Fence);
        Assert.Equal("Completed", completed.Phase);
        await using var db = f.Context();
        Assert.Equal(3, (await db.MistakeItems.SingleAsync(i => i.Id == id)).ReviewStatus);
        Assert.Single(await db.LegacyReturns.ToListAsync());
        Assert.Equal(1, await db.ProcessLogs.CountAsync(l => l.MistakeItemId == id && l.Action == 4));
        Assert.Equal(1, await db.ProcessLogs.CountAsync(l => l.MistakeItemId == id && l.Action == 1));
        Assert.Equal(1, await db.MistakePractices.CountAsync(p => p.MistakeItemId == id));
        await using var sourceDb = f.Source.Context();
        var receipt = await sourceDb.ReturnedRecordOperations.SingleAsync();
        Assert.Equal(original.OperationId, receipt.OperationId);
        Assert.Equal(completed.ConfirmedRecordId, receipt.UploadRecordId);
        Assert.Equal(completed.PayloadDigest, receipt.PayloadDigest);
        Assert.Equal(1, await sourceDb.ImageUploadRecords.CountAsync(r => r.Id == receipt.UploadRecordId));
        Assert.Equal(1, f.Source.Requests.Count(r => r.Method == "POST"));
        Assert.DoesNotContain("delete", f.SideEffects);
        Assert.Empty(f.Source.Deletes);
        Assert.True((await f.LegacyService().ResumeAsync(id)).Success);
        Assert.Equal(1, f.Source.Requests.Count(r => r.Method == "POST"));
        Assert.Equal(1, await sourceDb.ReturnedRecordOperations.CountAsync());
        Assert.Equal(1, await db.ProcessLogs.CountAsync(l => l.MistakeItemId == id && l.Action == 4));
    }

    private static Task<string> FactsAsync(SourceIntakeFixture f) => f.ScalarAsync<string>("""
        SELECT jsonb_build_object(
            'operation',(SELECT jsonb_agg(to_jsonb(t) ORDER BY item_id) FROM legacy_return t),
            'objects',(SELECT jsonb_agg(to_jsonb(t) ORDER BY item_id,position) FROM legacy_return_object t),
            'attempts',(SELECT jsonb_agg(to_jsonb(t) ORDER BY attempt_id) FROM legacy_return_attempt t),
            'items',(SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM mistake_item t),
            'logs',(SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM process_log t),
            'practice',(SELECT jsonb_agg(to_jsonb(t) ORDER BY id) FROM mistake_practice t))::text
        """);

    private sealed class StageReadPause(SourceIntakeFixture f, string phase) : DbCommandInterceptor
    {
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _blocked;

        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData data, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            if (_blocked == 0 && command.CommandText.StartsWith("SELECT", StringComparison.Ordinal)
                && command.CommandText.Contains(phase == "Prepared" ? "FROM legacy_return_object" : "FROM legacy_return AS", StringComparison.Ordinal)
                && await f.ScalarAsync<string>("SELECT coalesce((SELECT phase FROM legacy_return LIMIT 1),'none')") == phase
                && Interlocked.CompareExchange(ref _blocked, 1, 0) == 0)
            {
                Entered.SetResult();
                await Release.Task.WaitAsync(ct);
            }
            return result;
        }
    }
}
