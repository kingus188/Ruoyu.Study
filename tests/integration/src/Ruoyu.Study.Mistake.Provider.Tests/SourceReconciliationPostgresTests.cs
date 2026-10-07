using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using Npgsql;
using Ruoyu.Study.Mistake.Database;
using Ruoyu.Study.Mistake.Domain.Models;
using Ruoyu.Study.Mistake.Domain.Services;
using Ruoyu.Study.Mistake.Host;
using Ruoyu.Study.Mistake.Host.Services.Intake;
using Ruoyu.Study.Mistake.Host.Services.VlImageAnalysis;
using Ruoyu.Study.Mistake.Service.Intake;
namespace Ruoyu.Study.Mistake.Service.Tests;

/// <summary>
/// IKJT7M provider acceptance: the read-only reconciliation report must agree
/// with the persisted state and the actual OSS bytes, stay strictly read-only,
/// and reuse the managed intake Admin authentication matrix.
/// </summary>
public sealed class SourceReconciliationPostgresTests
{
    private static SourceReconciliationService Reconciliation(SourceIntakeFixture f)=>new(f.DatabaseOptions,f.Oss.Object);

    private static async Task<Dictionary<string,int>> CountsAsync(SourceIntakeFixture f)
    {
        var tables=new[]{"mistake_item","mistake_practice","process_log","source_intake","source_intake_group","source_intake_request",
            "source_target_object","source_target_attempt","source_handoff","source_return","source_return_object","source_return_attempt"};
        var counts=new Dictionary<string,int>();
        foreach(var table in tables) counts[table]=await f.ScalarAsync<int>($"SELECT count(*)::int FROM {table}");
        return counts;
    }
    private static async Task<Dictionary<string,string>> FilesAsync(SourceIntakeFixture f)
    {
        var root=Path.Combine(f.Source.Root,"objects");
        if(!Directory.Exists(root)) return [];
        return Directory.EnumerateFiles(root,"*",SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToDictionary(
            file=>Path.GetRelativePath(root,file).Replace('\\','/'),
            file=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant());
    }
    private static async Task WriteObjectAsync(SourceIntakeFixture f,string key,string content)
    {
        var file=Path.Combine(f.Source.Root,"objects",key);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await File.WriteAllTextAsync(file,content);
    }

    [Fact]
    public async Task HealthyCompletedManagedChainCountsZeroAndProvesStrictReadOnlyAsync()
    {
        await using var f=await SourceHandoffPostgresTests.FixtureAsync();
        var record=await SourceHandoffPostgresTests.ReadyAsync(f);
        await f.Service().HandoffAsync(record.Id,record.ContentRevision,f.Actor.ToString());
        var counts=await CountsAsync(f);var files=await FilesAsync(f);
        var reads=f.Reads.Count;var ossCalls=f.Oss.Invocations.Count;var sideEffects=f.SideEffects.Count;
        var report=await Reconciliation(f).ReportAsync(null);
        void AssertEmpty<TEntry>(ReconciliationCategory<TEntry> category)
        {Assert.Equal(0,category.Count);Assert.False(category.Truncated);Assert.Empty(category.Entries);}
        AssertEmpty(report.DanglingReferences);AssertEmpty(report.PermanentConflicts);
        AssertEmpty(report.PendingRecovery);AssertEmpty(report.UnmanagedReferences);
        Assert.True(report.Scope.ReferenceKeyCount>=2);
        Assert.False(report.Scope.Filtered);
        Assert.Equal("unknown",report.RepairPreview.Classification);
        Assert.Equal(0,report.RepairPreview.UnmanagedCount);
        Assert.Empty(report.RepairPreview.RequiredInputs);
        // Read-only proof: identical table counts, identical OSS bytes, downloads only.
        Assert.Equal(counts,await CountsAsync(f));
        Assert.Equal(files,await FilesAsync(f));
        Assert.Equal(sideEffects,f.SideEffects.Count);
        Assert.Equal(reads+report.Scope.ReferenceKeyCount,f.Reads.Count);
        Assert.Equal(ossCalls+report.Scope.ReferenceKeyCount,f.Oss.Invocations.Count);
        Assert.All(f.Oss.Invocations.Skip(ossCalls),call=>Assert.Equal("DownloadAsync",call.Method.Name));
    }

    [Fact]
    public async Task RemovedAndCorruptedObjectsAreDangledWithOriginsWhileOssOutageFailsClosedAsync()
    {
        await using var f=await SourceIntakeFixture.CreateAsync();
        var record=await f.SeedAsync(["uploads/a.jpg","uploads/b.jpg"]);
        await f.ManualAsync(record);
        var service=Reconciliation(f);
        var item=await ItemAsync(f,record);
        File.Delete(Path.Combine(f.Source.Root,"objects","uploads","a.jpg"));
        var missing=await service.ReportAsync(null);
        Assert.Equal(2,missing.Scope.ReferenceKeyCount);
        var dangling=Assert.Single(missing.DanglingReferences.Entries);
        Assert.Equal("uploads/a.jpg",dangling.Key);
        Assert.Equal("missing",dangling.Reason);
        Assert.Null(dangling.ExpectedLength);
        Assert.False(dangling.ReferencesTruncated);
        Assert.Contains(dangling.References,origin=>origin.Table=="mistake_item"&&origin.Column=="source_regions"&&origin.Row==item.Id.ToString("D"));
        Assert.Contains(dangling.References,origin=>origin.Table=="source_intake"&&origin.Column=="manifest");
        Assert.Equal(0,missing.UnmanagedReferences.Count);
        await WriteObjectAsync(f,"uploads/b.jpg","tampered bytes");
        var corrupted=await service.ReportAsync(null);
        Assert.Equal(2,corrupted.DanglingReferences.Count);
        var conflict=corrupted.DanglingReferences.Entries.Single(entry=>entry.Key=="uploads/b.jpg");
        Assert.Equal("bytes_conflict",conflict.Reason);
        Assert.NotNull(conflict.ExpectedLength);
        Assert.NotNull(conflict.ExpectedSha256);
        // A full dependency outage never yields a partial report.
        f.Oss.Setup(o=>o.DownloadAsync(It.IsAny<string>())).ThrowsAsync(new IOException("Injected OSS outage."));
        var error=await Assert.ThrowsAsync<SourceIntakeException>(()=>service.ReportAsync(null));
        Assert.Equal(503,error.StatusCode);
        Assert.Equal("reconciliation_unavailable",error.ErrorKind);
    }

    [Fact]
    public async Task MultiExpectationBytesConflictDisplaysDeterministicRepresentativeAsync()
    {
        await using var f=await SourceIntakeFixture.CreateAsync();
        f.TargetsEnabled=true;f.Copy=(a,b)=>f.Source.Files.CopyObjectAsync(a,b);
        var record=await f.SeedAsync(["uploads/a.jpg"]);
        await f.ManualAsync(record);
        await f.Service().ResumeTargetsAsync(record.Id,record.ContentRevision);
        var service=Reconciliation(f);
        Assert.Equal(0,(await service.ReportAsync(null)).DanglingReferences.Count);
        var image=JsonNode.Parse(await f.ScalarAsync<string>("SELECT manifest FROM source_intake"))!["images"]![0]!;
        var actualLength=(long)image["length"]!;
        var actualSha256=(string)image["sha256"]!;
        // An out-of-band manifest rewrite (guard trigger disabled around the update) leaves the
        // same key with two distinct persisted expectations: the target object keeps the
        // original one while the manifest now disagrees with the actual bytes.
        async Task RewriteManifestAsync(long length,string sha256)
        {
            image["length"]=length;image["sha256"]=sha256;
            await f.SqlAsync("ALTER TABLE source_intake DISABLE TRIGGER trg_source_intake");
            await f.SqlAsync("UPDATE source_intake SET manifest=@manifest",new NpgsqlParameter("manifest",image.Root!.ToJsonString()));
            await f.SqlAsync("ALTER TABLE source_intake ENABLE TRIGGER trg_source_intake");
        }
        async Task<ReconciliationDanglingReference> ConflictAsync()
        {
            // Records embed a reference list, so repeat-run agreement is asserted member-wise.
            async Task<ReconciliationDanglingReference> SingleAsync()
            {
                var report=await service.ReportAsync(null);
                Assert.Equal(1,report.DanglingReferences.Count);
                var conflict=Assert.Single(report.DanglingReferences.Entries);
                Assert.Equal("uploads/a.jpg",conflict.Key);
                Assert.Equal("bytes_conflict",conflict.Reason);
                Assert.False(conflict.ReferencesTruncated);
                Assert.Contains(conflict.References,origin=>origin.Table=="source_intake"&&origin.Column=="manifest");
                Assert.Contains(conflict.References,origin=>origin.Table=="source_target_object"&&origin.Column=="source_path");
                Assert.Contains(conflict.References,origin=>origin.Table=="mistake_item"&&origin.Column=="source_regions");
                return conflict;
            }
            var first=await SingleAsync();var repeat=await SingleAsync();
            Assert.Equal(first.Key,repeat.Key);Assert.Equal(first.Reason,repeat.Reason);
            Assert.Equal(first.ExpectedLength,repeat.ExpectedLength);Assert.Equal(first.ExpectedSha256,repeat.ExpectedSha256);
            Assert.Equal(first.ReferencesTruncated,repeat.ReferencesTruncated);Assert.Equal(first.References,repeat.References);
            return first;
        }
        // A smaller fake expectation becomes the deterministic representative even though the
        // actual bytes still match the other persisted expectation, and repeat runs agree.
        await RewriteManifestAsync(actualLength-1,new string('a',64));
        var smaller=await ConflictAsync();
        Assert.Equal(actualLength-1,smaller.ExpectedLength);
        Assert.Equal(new string('a',64),smaller.ExpectedSha256);
        // A larger fake expectation leaves the byte-matching expectation as the representative
        // while the conflict is still reported: the judgment covers every persisted expectation.
        await RewriteManifestAsync(actualLength+1,new string('b',64));
        var larger=await ConflictAsync();
        Assert.Equal(actualLength,larger.ExpectedLength);
        Assert.Equal(actualSha256,larger.ExpectedSha256);
        // Equal lengths tie-break on the ordinal sha256 minimum.
        var tieSha256=new string('0',64);
        await RewriteManifestAsync(actualLength,tieSha256);
        var tie=await ConflictAsync();
        Assert.Equal(actualLength,tie.ExpectedLength);
        Assert.Equal(string.CompareOrdinal(tieSha256,actualSha256)<=0 ? tieSha256 : actualSha256,tie.ExpectedSha256);
    }

    [Fact]
    public async Task PermanentHandoffConflictIsListedWithZeroAdvancementAsync()
    {
        await using var f=await SourceHandoffPostgresTests.FixtureAsync();
        var record=await SourceHandoffPostgresTests.ReadyAsync(f);
        using var client=new HttpClient(new ReceiptIdentityFault{InnerHandler=new StudentServiceTokenHandler(f.Identity){InnerHandler=f.Source.CreateTrustedHandler()}}){BaseAddress=f.Source.Client!.BaseAddress};
        var service=new SourceIntakeService(f.DatabaseOptions,new(f.Enabled),f.Snapshots,f.Oss.Object,f.Analyzer.Object,
            Options.Create(new VlAnalyzerOptions()),new(f.TargetsEnabled),new(false),null,new(true),new(client,f.Identity));
        await Assert.ThrowsAsync<SourceIntakeException>(()=>service.HandoffAsync(record.Id,record.ContentRevision,f.Actor.ToString()));
        await using(var db=f.Context()) Assert.Equal("Conflict",(await db.SourceHandoffs.SingleAsync()).Phase);
        var sideEffects=f.SideEffects.Count;
        var report=await Reconciliation(f).ReportAsync(null);
        var conflict=Assert.Single(report.PermanentConflicts.Entries);
        Assert.Equal("handoff",conflict.Kind);
        Assert.Equal(record.Id,conflict.SourceUploadId);
        Assert.Equal(record.ContentRevision,conflict.ContentRevision);
        Assert.Contains("mistake-handoff:",conflict.OperationId);
        Assert.NotNull(conflict.ErrorKind);
        Assert.NotNull(conflict.SealedAt);
        Assert.Equal(0,report.PendingRecovery.Count);
        Assert.Equal(0,report.DanglingReferences.Count);
        Assert.Equal(0,report.UnmanagedReferences.Count);
        // The report never retries or unseals a permanent conflict.
        await using(var db=f.Context()) Assert.Equal("Conflict",(await db.SourceHandoffs.SingleAsync()).Phase);
        Assert.Equal(sideEffects,f.SideEffects.Count);
    }

    [Fact]
    public async Task NonTerminalStatesAreReportedWithStateOnlyAndNeverAdvancedAsync()
    {
        await using var f=await SourceIntakeFixture.CreateAsync();
        f.TargetsEnabled=true;f.HandoffsEnabled=true;f.ReturnsEnabled=true;
        var copyBroken=false;
        f.Copy=(a,b)=>copyBroken ? throw new IOException("Injected copy failure.") : f.Source.Files.CopyObjectAsync(a,b);
        // handoff Sending: the durable op exists but the provider never confirms a receipt.
        var handoffSource=await f.SeedAsync(["uploads/a.jpg"]);
        var confirmedItem=(await f.ManualAsync(handoffSource)).Single();
        await f.Service().ResumeTargetsAsync(handoffSource.Id,handoffSource.ContentRevision);
        await f.SqlAsync("UPDATE mistake_item SET review_status=2,reviewer_id=@reviewer,reviewed_at=now() WHERE id=@id",
            new NpgsqlParameter("reviewer",f.Actor.ToString()),new NpgsqlParameter("id",confirmedItem.Id));
        await f.Service().HandoffAsync(handoffSource.Id,handoffSource.ContentRevision,f.Actor.ToString());
        await using(var db=f.Context()) Assert.Equal("Sending",(await db.SourceHandoffs.SingleAsync()).Phase);
        // target attempt Unknown: an actual copy failure leaves the reservation unrecovered.
        var unknownSource=await f.SeedAsync(["uploads/c.jpg"]);
        await f.ManualAsync(unknownSource);
        copyBroken=true;
        await Assert.ThrowsAsync<SourceIntakeException>(()=>f.Service().ResumeTargetsAsync(unknownSource.Id,unknownSource.ContentRevision));
        copyBroken=false;
        // return Prepared: the durable intent exists while the object copy keeps failing.
        var returnSource=await f.SeedAsync(["uploads/e.jpg"]);
        var returnItem=(await f.ManualAsync(returnSource)).Single();
        await f.Service().ResumeTargetsAsync(returnSource.Id,returnSource.ContentRevision);
        copyBroken=true;
        await Assert.ThrowsAsync<SourceIntakeException>(()=>f.Service().ReturnAsync(returnItem.Id,f.Actor.ToString(),"damaged",null,7,1));
        copyBroken=false;
        await using(var db=f.Context()) Assert.Equal("Prepared",(await db.SourceReturns.SingleAsync()).Phase);
        // intake not materialized: a blocked automatic claim leaves the durable intake open.
        var pendingSource=await f.SeedAsync(["uploads/d.jpg"]);
        var blocking=true;
        var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.BeforeRead=async path=>{if(blocking && path=="uploads/d.jpg"){blocking=false;entered.TrySetResult();await release.Task;}};
        var automatic=f.Service().CreateAutomaticAsync(pendingSource.Id,pendingSource.ContentRevision);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var sideEffects=f.SideEffects.Count;
        var report=await Reconciliation(f).ReportAsync(null);
        var kinds=report.PendingRecovery.Entries.Select(entry=>entry.Kind).ToHashSet();
        Assert.Contains("handoff_sending",kinds);
        Assert.Contains("target_attempt_unknown",kinds);
        Assert.Contains("return_prepared",kinds);
        Assert.Contains("intake_not_materialized",kinds);
        var sending=report.PendingRecovery.Entries.Single(entry=>entry.Kind=="handoff_sending");
        Assert.Equal("Sending",sending.State);
        Assert.Equal(handoffSource.Id,sending.SourceUploadId);
        Assert.NotNull(sending.Since);
        Assert.NotNull(sending.AgeSeconds);
        var unknown=report.PendingRecovery.Entries.Single(entry=>entry.Kind=="target_attempt_unknown");
        Assert.Equal("Unknown",unknown.State);
        Assert.Equal(unknownSource.Id,unknown.SourceUploadId);
        var returned=report.PendingRecovery.Entries.Single(entry=>entry.Kind=="return_prepared");
        Assert.Equal("Prepared",returned.State);
        Assert.Equal(returnItem.Id,returned.ItemId);
        var open=report.PendingRecovery.Entries.Single(entry=>entry.Kind=="intake_not_materialized");
        Assert.Equal("NotMaterialized",open.State);
        Assert.Equal(pendingSource.Id,open.SourceUploadId);
        // Reserved-but-unwritten attempt keys (target copy and return copy) are dangling by definition.
        Assert.Equal(2,report.DanglingReferences.Count);
        Assert.Contains(report.DanglingReferences.Entries,entry=>entry.Key.StartsWith("mistakes/source-targets/",StringComparison.Ordinal)&&entry.Reason=="missing");
        Assert.Contains(report.DanglingReferences.Entries,entry=>entry.Key.StartsWith("uploads/mistake-returns/",StringComparison.Ordinal)&&entry.Reason=="missing");
        Assert.Equal(0,report.PermanentConflicts.Count);
        Assert.Equal(0,report.UnmanagedReferences.Count);
        // The report advanced none of the non-terminal states.
        await using(var db=f.Context())
        {
            Assert.Equal("Sending",(await db.SourceHandoffs.SingleAsync()).Phase);
            Assert.Equal("Unknown",(await db.SourceTargetAttempts.SingleAsync(a=>a.SourceUploadId==unknownSource.Id)).Phase);
            Assert.Equal("Prepared",(await db.SourceReturns.SingleAsync()).Phase);
        }
        await using(var connection=new NpgsqlConnection(f.Connection))
        {
            await connection.OpenAsync();
            await using var command=new NpgsqlCommand("SELECT materialized FROM source_intake WHERE source_upload_id=@source",connection);
            command.Parameters.AddWithValue("source",pendingSource.Id);
            Assert.False(await command.ExecuteScalarAsync() is true);
        }
        release.SetResult();
        await automatic;
        Assert.Equal(sideEffects,f.SideEffects.Count);
    }

    [Fact]
    public async Task LegacyUnmanagedRecordsAreUnknownWithRepairInputsWhileManagedChainIsNotMisreportedAsync()
    {
        await using var f=await SourceIntakeFixture.CreateAsync();
        var record=await f.SeedAsync(["uploads/a.jpg","uploads/b.jpg"]);
        var managed=(await f.ManualAsync(record)).Single();
        var legacySource=Guid.NewGuid().ToString();
        var legacyItem=Guid.NewGuid();
        await f.SqlAsync("INSERT INTO mistake_item(id,student_id,subject,grade,source_upload_id,source_regions,review_status,created_at) VALUES(@id,@student,1,7,@source,@regions::jsonb,2,now())",
            new NpgsqlParameter("id",legacyItem),new NpgsqlParameter("student",f.Student.ToString()),new NpgsqlParameter("source",legacySource),
            new NpgsqlParameter("regions",JsonSerializer.Serialize(new[]{new{sourceImagePath="mistakes/legacy.jpg"}})));
        await f.SqlAsync("INSERT INTO mistake_practice(id,mistake_item_id,student_id,practice_date,image_paths,is_correct) VALUES(@id,@item,@student,now(),@paths::jsonb,true)",
            new NpgsqlParameter("id",Guid.NewGuid()),new NpgsqlParameter("item",legacyItem),new NpgsqlParameter("student",f.Student.ToString()),
            new NpgsqlParameter("paths",JsonSerializer.Serialize(new[]{"uploads/legacy-practice.jpg","mistakes/legacy.jpg"})));
        await f.SqlAsync("INSERT INTO mistake_practice(id,mistake_item_id,student_id,practice_date,image_paths,is_correct) VALUES(@id,@item,@student,now(),@paths::jsonb,true)",
            new NpgsqlParameter("id",Guid.NewGuid()),new NpgsqlParameter("item",managed.Id),new NpgsqlParameter("student",f.Student.ToString()),
            new NpgsqlParameter("paths",JsonSerializer.Serialize(new[]{"mistakes/practice-managed.jpg"})));
        // Give every referenced legacy key real readable bytes so only attribution is under test.
        await WriteObjectAsync(f,"mistakes/legacy.jpg","legacy bytes");
        await WriteObjectAsync(f,"uploads/legacy-practice.jpg","practice bytes");
        await WriteObjectAsync(f,"mistakes/practice-managed.jpg","managed practice bytes");
        var report=await Reconciliation(f).ReportAsync(null);
        Assert.Equal(2,report.UnmanagedReferences.Count);
        var legacy=report.UnmanagedReferences.Entries.Single(entry=>entry.Kind=="item_without_intake");
        Assert.Equal(legacyItem.ToString(),legacy.Row);
        Assert.Equal(legacySource,legacy.SourceUploadId);
        Assert.Equal(["mistakes/legacy.jpg"],legacy.Keys);
        var legacyPractice=report.UnmanagedReferences.Entries.Single(entry=>entry.Kind=="practice_without_managed_item");
        Assert.Equal(legacySource,legacyPractice.SourceUploadId);
        Assert.Contains("uploads/legacy-practice.jpg",legacyPractice.Keys);
        // The fully managed item and its practice image are never misreported.
        Assert.DoesNotContain(report.UnmanagedReferences.Entries,entry=>entry.Row==managed.Id.ToString());
        Assert.Equal("unknown",report.RepairPreview.Classification);
        Assert.Equal(2,report.RepairPreview.UnmanagedCount);
        var inputs=Assert.Single(report.RepairPreview.RequiredInputs);
        Assert.Contains("owner",inputs);
        Assert.Equal(0,report.DanglingReferences.Count);
        Assert.Equal(0,report.PendingRecovery.Count);
    }

    [Fact]
    public async Task AdminMatrixScopeFilterAndUnknownOrMalformedQueryBehaveLikeManagedRoutesAsync()
    {
        await using var f=await SourceIntakeFixture.CreateAsync();
        var first=await f.SeedAsync(["uploads/a.jpg"]);
        await f.ManualAsync(first);
        var second=await f.SeedAsync(["uploads/b.jpg"]);
        await f.ManualAsync(second);
        await f.StartAsync();
        var path="/api/mistakes/reconciliation";
        foreach(var token in new string?[]{null,f.Token(issuer:"https://wrong.invalid"),f.Token(audience:"wrong"),f.Token(expired:true)})
        {using var denied=await f.SendAsync(HttpMethod.Get,path,token:token);Assert.Equal(HttpStatusCode.Unauthorized,denied.StatusCode);}
        foreach(var role in new[]{"user","teacher","assistant"})
        {using var denied=await f.SendAsync(HttpMethod.Get,path,token:f.Token(role));Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);}
        using var full=await f.SendAsync(HttpMethod.Get,path,token:f.Token());
        Assert.Equal(HttpStatusCode.OK,full.StatusCode);
        using var fullJson=JsonDocument.Parse(await full.Content.ReadAsStringAsync());
        Assert.False(fullJson.RootElement.GetProperty("scope").GetProperty("filtered").GetBoolean());
        Assert.Equal(2,fullJson.RootElement.GetProperty("scope").GetProperty("referenceKeyCount").GetInt32());
        using var filtered=await f.SendAsync(HttpMethod.Get,$"{path}?sourceUploadId={first.Id}",token:f.Token());
        Assert.Equal(HttpStatusCode.OK,filtered.StatusCode);
        using var filteredJson=JsonDocument.Parse(await filtered.Content.ReadAsStringAsync());
        Assert.True(filteredJson.RootElement.GetProperty("scope").GetProperty("filtered").GetBoolean());
        Assert.Equal(first.Id.ToString(),filteredJson.RootElement.GetProperty("scope").GetProperty("sourceUploadId").GetString());
        Assert.Equal(1,filteredJson.RootElement.GetProperty("scope").GetProperty("referenceKeyCount").GetInt32());
        using var unknown=await f.SendAsync(HttpMethod.Get,$"{path}?sourceUploadId={Guid.NewGuid()}",token:f.Token());
        Assert.Equal(HttpStatusCode.NotFound,unknown.StatusCode);
        Assert.Contains("source_not_found",await unknown.Content.ReadAsStringAsync());
        using var malformed=await f.SendAsync(HttpMethod.Get,$"{path}?sourceUploadId=not-a-guid",token:f.Token());
        Assert.Equal(HttpStatusCode.BadRequest,malformed.StatusCode);
        Assert.Contains("invalid_condition",await malformed.Content.ReadAsStringAsync());
        // Dependency unavailability fails closed through the HTTP surface too.
        f.Oss.Setup(o=>o.DownloadAsync(It.IsAny<string>())).ThrowsAsync(new IOException("Injected OSS outage."));
        using var outage=await f.SendAsync(HttpMethod.Get,path,token:f.Token());
        Assert.Equal(HttpStatusCode.ServiceUnavailable,outage.StatusCode);
        Assert.Contains("reconciliation_unavailable",await outage.Content.ReadAsStringAsync());
        await using(var db=f.Context()){Assert.Equal(2,await db.SourceIntakes.CountAsync());Assert.Equal(2,await db.MistakeItems.CountAsync());}
        Assert.Empty(f.SideEffects);
    }

    [Fact]
    public async Task EntryCapKeepsCountsAccurateWithExplicitTruncationAsync()
    {
        await using var f=await SourceIntakeFixture.CreateAsync();
        await f.SeedAsync(["uploads/a.jpg"]);
        await f.SqlAsync("INSERT INTO mistake_item(id,student_id,subject,grade,source_upload_id,source_regions,review_status,created_at) SELECT gen_random_uuid(),@student,1,7,@source,'[]'::jsonb,2,now() FROM generate_series(1,150)",
            new NpgsqlParameter("student",f.Student.ToString()),new NpgsqlParameter("source",Guid.NewGuid().ToString()));
        var report=await Reconciliation(f).ReportAsync(null);
        Assert.Equal(150,report.UnmanagedReferences.Count);
        Assert.True(report.UnmanagedReferences.Truncated);
        Assert.Equal(100,report.UnmanagedReferences.Entries.Count);
        Assert.All(report.UnmanagedReferences.Entries,entry=>Assert.Equal("item_without_intake",entry.Kind));
        Assert.Equal(150,report.RepairPreview.UnmanagedCount);
    }

    [Fact]
    public async Task CorruptedPersistedRowCancellationAndConcurrencyStayFailClosedAsync()
    {
        await using var f=await SourceIntakeFixture.CreateAsync();
        var record=await f.SeedAsync(["uploads/a.jpg"]);
        var item=(await f.ManualAsync(record)).Single();
        await f.SqlAsync("INSERT INTO mistake_practice(id,mistake_item_id,student_id,practice_date,image_paths,is_correct) VALUES(@id,@item,@student,now(),@paths::jsonb,true)",
            new NpgsqlParameter("id",Guid.NewGuid()),new NpgsqlParameter("item",item.Id),new NpgsqlParameter("student",f.Student.ToString()),
            new NpgsqlParameter("paths","[\"uploads/ok.jpg\",123]"));
        var corrupt=await Assert.ThrowsAsync<SourceIntakeException>(()=>Reconciliation(f).ReportAsync(null));
        Assert.Equal(503,corrupt.StatusCode);
        Assert.Equal("reconciliation_unavailable",corrupt.ErrorKind);
        await f.SqlAsync("DELETE FROM mistake_practice");
        // Request cancellation always propagates.
        using var cancellation=new CancellationTokenSource();
        f.BeforeRead=_=>{cancellation.Cancel();return Task.CompletedTask;};
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>Reconciliation(f).ReportAsync(null,cancellation.Token));
        f.BeforeRead=null;
        // Concurrent reports do not interfere with each other or with business writers.
        var blocks=2;
        var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.BeforeRead=async _=>{ if(Interlocked.Decrement(ref blocks)>=0){ if(blocks==0) entered.TrySetResult(); await release.Task; } };
        var first=Reconciliation(f).ReportAsync(null);
        var second=Reconciliation(f).ReportAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var writer=await f.SeedAsync(["uploads/writer.jpg"]);
        var written=(await f.ManualAsync(writer)).Single();
        release.SetResult();
        var reports=await Task.WhenAll(first,second);
        Assert.Equal(reports[0].Scope.ReferenceKeyCount,reports[1].Scope.ReferenceKeyCount);
        Assert.Equal(reports[0].DanglingReferences.Count,reports[1].DanglingReferences.Count);
        // Both blocked reports captured the same durable snapshot before the writer committed.
        await using(var db=f.Context()) Assert.Equal(2,await db.MistakeItems.CountAsync());
        Assert.Empty(f.SideEffects);
    }

    private static async Task<MistakeItemModel> ItemAsync(SourceIntakeFixture f,Ruoyu.Study.Student.Domain.Models.ImageUploadRecordModel record)
    {
        await using var db=f.Context();
        var entity=await db.MistakeItems.AsNoTracking().SingleAsync(i=>i.SourceUploadId==record.Id.ToString());
        return new MistakeItemModel{Id=entity.Id};
    }

    private sealed class ReceiptIdentityFault:DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            var response=await base.SendAsync(request,ct);
            if(request.Method==HttpMethod.Get && response.IsSuccessStatusCode)
            {
                var json=JsonNode.Parse(await response.Content.ReadAsStringAsync(ct))!;
                json["snapshotId"]=Guid.NewGuid().ToString();
                response.Content=new StringContent(json.ToJsonString(),System.Text.Encoding.UTF8,"application/json");
            }
            return response;
        }
    }
}
