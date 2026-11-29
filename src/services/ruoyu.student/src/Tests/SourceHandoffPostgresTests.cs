using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Student.Database.Repositories;
using Ruoyu.Study.Student.Domain.Models;
using Xunit;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Npgsql;
using Ruoyu.Study.Student.Domain.Services;
using Ruoyu.Study.Student.Database;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Ruoyu.Study.Student.Database.Entities;
namespace Ruoyu.Study.Student.Domain.Tests;

public sealed class SourceHandoffPostgresTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConsumeExactPositionsRetainHistoryAndReplayAfterCurrentChangesAsync(bool allMistake)
    {
        await using var f=await SourceSnapshotFixture.CreateAsync();
        var record=await f.SeedAsync(["uploads/猫😀.jpg","uploads/猫😀.jpg","uploads/B.jpg"],types:allMistake ? ["mistake","mistake","mistake"] : ["mistake","homework","mistake"],rotations:[90,180]);
        await using var db=f.Context();var snapshot=(await f.Snapshots(db).AcquireAsync(record.Id,record.ContentRevision,"ruoyu.mistake",default)).Snapshot;
        var targets=new List<SourceHandoffTarget>();
        foreach(var image in snapshot.Images.Where(i=>i.Type=="mistake").DistinctBy(i=>i.Path))
        {
            var key=$"mistakes/source-targets/{record.Id:D}/{record.ContentRevision:D}/{Guid.NewGuid():D}/original";
            await f.Files.CopyObjectAsync(image.Path,key);targets.Add(new(image.Path,key,image.Length,image.Sha256));
        }
        var request=new SourceHandoffRequest(snapshot.SnapshotId,new string('a',64),targets);
        var provider=new SourceHandoffRepository(db,f.Oss.Object);
        var first=await provider.ConsumeAsync(record.Id,record.ContentRevision,request,true,default);
        Assert.True(first.Created);Assert.Equal(allMistake,first.Receipt.RecordDeleted);Assert.Equal(allMistake ? 0 : 1,first.Receipt.RemainingImageCount);
        Assert.Empty(f.Deletes);Assert.Equal(1,await db.UploadSourceSnapshots.CountAsync());
        var fingerprint=await db.Set<ImageFingerprintEntity>().SingleAsync();Assert.Equal(allMistake ? null : record.Id,fingerprint.UploadRecordId);
        Assert.Equal(allMistake ? 1 : 0,await db.UploadRecordRemovalTombstones.CountAsync());

        var replay=await provider.ConsumeAsync(record.Id,record.ContentRevision,request,false,default);Assert.False(replay.Created);Assert.Equal(first.Receipt,replay.Receipt);
        if(!allMistake)
        {
            await using var fresh=f.Context();var remaining=await fresh.ImageUploadRecords.SingleAsync();
            var model=ImageUploadRecordRepository.ToModel(remaining);Assert.Single(model.ImagePaths);Assert.Equal("homework",model.ImagePaths[0].Type);
            Assert.Equal(new[]{90,180},model.ImageRotations);Assert.NotEqual(record.ContentRevision,remaining.ContentRevision);
            remaining.ImagePaths="[]";await fresh.SaveChangesAsync();fresh.ImageUploadRecords.Remove(remaining);await fresh.SaveChangesAsync();
        }
        Assert.Equal(first.Receipt,await provider.GetAsync(record.Id,record.ContentRevision,default));
        foreach(var target in targets)Assert.False(await f.Protection(db).DeleteIfUnreferencedAsync(target.TargetKey,f.Oss.Object));
    }
    [Fact]
    public async Task CanonicalUnicodeVectorMatchesPreparationAsync()
    {
        var encoded=SourceHandoffCanonical.Encode("source-handoff-v1","uploads/猫😀.jpg");
        Assert.Equal("EQAAAHNvdXJjZS1oYW5kb2ZmLXYxEwAAAHVwbG9hZHMv54yr8J+YgC5qcGc=",encoded);
        Assert.Equal("9aede9aaeeb1d7cad3ef731f97da2cc2847e9c8411c36cc354c4731b586feed8",SourceHandoffCanonical.Hash(encoded));
        await using var f=await SourceSnapshotFixture.CreateAsync();
        var native=await f.ScalarAsync<string>("SELECT handoff_encode('source-handoff-v1','uploads/猫😀.jpg')");
        Assert.Equal(encoded,native);
        Assert.Equal(SourceHandoffCanonical.Hash(encoded),await f.ScalarAsync<string>("SELECT encode(sha256(convert_to(handoff_encode('source-handoff-v1','uploads/猫😀.jpg'),'UTF8')),'hex')"));
    }
    private static async Task<(ImageUploadRecordModel Record,SourceHandoffRequest Request)> ReadyAsync(SourceSnapshotFixture f,bool mixed=false)
    {
        var record=await f.SeedAsync(mixed ? ["uploads/a.jpg","uploads/a.jpg"] : ["uploads/a.jpg"],types:mixed ? ["mistake","custom\0type"] : null);
        await using var db=f.Context();var snapshot=(await f.Snapshots(db).AcquireAsync(record.Id,record.ContentRevision,"ruoyu.mistake",default)).Snapshot;
        var image=snapshot.Images[0];var key=$"mistakes/source-targets/{record.Id:D}/{record.ContentRevision:D}/{Guid.NewGuid():D}/original";
        await f.Files.CopyObjectAsync(image.Path,key);
        return (record,new(snapshot.SnapshotId,new string('a',64),[new(image.Path,key,image.Length,image.Sha256)]));
    }
    [Fact]
    public async Task ConcurrentSamePutCommitsOneReceiptAndNoPartialSqlResultCanCommitAsync()
    {
        await using var f=await SourceSnapshotFixture.CreateAsync();var (record,request)=await ReadyAsync(f,mixed:true);
        async Task<(SourceHandoffReceipt Receipt,bool Created)> ConsumeAsync(){await using var db=f.Context();return await new SourceHandoffRepository(db,f.Oss.Object).ConsumeAsync(record.Id,record.ContentRevision,request,true,default);}
        var results=await Task.WhenAll(ConsumeAsync(),ConsumeAsync());Assert.Equal(1,results.Count(r=>r.Created));Assert.Equal(results[0].Receipt,results[1].Receipt);
        await Assert.ThrowsAsync<PostgresException>(()=>f.SqlAsync("UPDATE source_handoff_receipt SET resulting_content_revision=gen_random_uuid()"));
        await Assert.ThrowsAsync<PostgresException>(()=>f.SqlAsync("DELETE FROM source_handoff_receipt"));
        await Assert.ThrowsAsync<PostgresException>(()=>f.SqlAsync("TRUNCATE source_handoff_receipt"));
        await f.SqlAsync("DELETE FROM image_upload_record");
        await Assert.ThrowsAsync<PostgresException>(()=>f.SqlAsync("INSERT INTO image_upload_record(id,student_id,status,image_paths,image_rotations,created_at,version) VALUES(@id,'student-a',2,'[]','[]',now(),0)",new NpgsqlParameter("id",record.Id)));
    }
    [Fact]
    public async Task CancelDuringTargetReadLeavesSnapshotAndCurrentFrozenThenRetryCompletesAsync()
    {
        await using var f=await SourceSnapshotFixture.CreateAsync();var (record,request)=await ReadyAsync(f);
        var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.BeforeDownload=async key=>{if(key==request.Targets[0].TargetKey){entered.TrySetResult();await release.Task;}};
        using var cancelled=new CancellationTokenSource();await using var db=f.Context();var provider=new SourceHandoffRepository(db,f.Oss.Object);
        var pending=provider.ConsumeAsync(record.Id,record.ContentRevision,request,true,cancelled.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));cancelled.Cancel();await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>pending);release.SetResult();f.BeforeDownload=null;
        Assert.Empty(await db.SourceHandoffReceipts.ToListAsync());Assert.True(await new ImageUploadRecordRepository(db).IsSourceFrozenAsync(record.Id));Assert.Empty(f.Deletes);
        Assert.True((await provider.ConsumeAsync(record.Id,record.ContentRevision,request,true,default)).Created);
    }
    [Fact]
    public async Task LostRealStudentCommitResponseThenCurrentDeletedDoesNotRequireS3OrConsumeAgainAsync()
    {
        await using var f=await SourceSnapshotFixture.CreateAsync();var (record,request)=await ReadyAsync(f,mixed:true);
        await using var db=f.Context();var provider=new SourceHandoffRepository(db,f.Oss.Object);f.Commit.LoseCommitResponse=true;
        await Assert.ThrowsAsync<IOException>(()=>provider.ConsumeAsync(record.Id,record.ContentRevision,request,true,default));
        var historical=await provider.GetAsync(record.Id,record.ContentRevision,default);Assert.NotNull(historical);
        await f.SqlAsync("DELETE FROM image_upload_record");f.BeforeDownload=_=>throw new IOException("Historical reads must not access objects.");
        Assert.Equal(historical,(await provider.ConsumeAsync(record.Id,record.ContentRevision,request,false,default)).Receipt);
        Assert.Single(await db.SourceHandoffReceipts.ToListAsync());Assert.Empty(f.Deletes);
        Assert.NotNull((await f.Snapshots(db).AcquireAsync(record.Id,record.ContentRevision,"ruoyu.mistake",default)).Snapshot);
    }
    [Theory]
    [InlineData("length")][InlineData("hash")][InlineData("foreign_source")][InlineData("foreign_revision")][InlineData("zero_attempt")][InlineData("duplicate")][InlineData("missing")][InlineData("groups_digest")][InlineData("snapshot")]
    public async Task BadIdentityOrIncompleteTargetsNeverConsumesAsync(string invalid)
    {
        await using var f=await SourceSnapshotFixture.CreateAsync();var (record,request)=await ReadyAsync(f);
        var t=request.Targets[0];var target=t with {Length=invalid=="length" ? t.Length+1 : t.Length,Sha256=invalid=="hash" ? new string('b',64) : t.Sha256,
            TargetKey=invalid switch {"foreign_source"=>$"mistakes/source-targets/{Guid.NewGuid():D}/{record.ContentRevision:D}/{Guid.NewGuid():D}/original","foreign_revision"=>$"mistakes/source-targets/{record.Id:D}/{Guid.NewGuid():D}/{Guid.NewGuid():D}/original","zero_attempt"=>$"mistakes/source-targets/{record.Id:D}/{record.ContentRevision:D}/{Guid.Empty:D}/original",_=>t.TargetKey}};
        request=request with {SnapshotId=invalid=="snapshot" ? Guid.NewGuid() : request.SnapshotId,GroupsDigest=invalid=="groups_digest" ? "bad" : request.GroupsDigest,Targets=invalid=="missing" ? [] : invalid=="duplicate" ? [target,target] : [target]};
        await using var db=f.Context();await Assert.ThrowsAsync<SourceSnapshotException>(()=>new SourceHandoffRepository(db,f.Oss.Object).ConsumeAsync(record.Id,record.ContentRevision,request,true,default));
        Assert.Empty(await db.SourceHandoffReceipts.ToListAsync());Assert.True(await db.ImageUploadRecords.AnyAsync());Assert.Empty(f.Deletes);
    }
    [Fact]
    public async Task ProviderAlwaysAuthenticatesAndHistoricalDisabledReadPutReplayWorksAsync()
    {
        await using var f=await SourceSnapshotFixture.CreateAsync();var (record,request)=await ReadyAsync(f);
        await f.StartAsync(enabled:false,strict:false,handoffsEnabled:true);var route=f.Route(record)+"/handoff";
        using var anonymous=await f.Client!.GetAsync(route);Assert.Equal(HttpStatusCode.Unauthorized,anonymous.StatusCode);
        using var wrong=await f.SendAsync(HttpMethod.Put,route,scope:"uploads.snapshot",content:JsonContent.Create(request));Assert.Equal(HttpStatusCode.Forbidden,wrong.StatusCode);
        using var created=await f.SendAsync(HttpMethod.Put,route,scope:"uploads.handoff",content:JsonContent.Create(request));Assert.Equal(HttpStatusCode.Created,created.StatusCode);
        await f.StartAsync(enabled:false,strict:false,handoffsEnabled:false);
        using var get=await f.SendAsync(HttpMethod.Get,route,scope:"uploads.handoff");Assert.Equal(HttpStatusCode.OK,get.StatusCode);
        using var replay=await f.SendAsync(HttpMethod.Put,route,scope:"uploads.handoff",content:JsonContent.Create(request));Assert.Equal(HttpStatusCode.OK,replay.StatusCode);
        using var bad=await f.SendAsync(HttpMethod.Put,route,scope:"uploads.handoff",content:JsonContent.Create(request with {GroupsDigest=new string('b',64)}));Assert.Equal(HttpStatusCode.Conflict,bad.StatusCode);
    }
    [Fact]
    public async Task IndependentInitializersConvergeArchivedHistoryWithoutRestoringPermanentFreezeAsync()
    {
        await using var f=await SourceSnapshotFixture.CreateAsync();var (record,request)=await ReadyAsync(f,mixed:true);
        await using(var db=f.Context())await new SourceHandoffRepository(db,f.Oss.Object).ConsumeAsync(record.Id,record.ContentRevision,request,true,default);
        async Task InitializeAsync(){await using var db=f.Context();await DatabaseInitializer.InitializeAsync(db,NullLoggerFactory.Instance);}
        await f.SqlAsync("ALTER TABLE source_handoff_receipt DROP CONSTRAINT source_handoff_receipt_snapshot_id_fkey");
        await Task.WhenAll(InitializeAsync(),InitializeAsync());
        Assert.True(await f.ScalarAsync<bool>("SELECT EXISTS(SELECT 1 FROM pg_constraint WHERE conname='source_handoff_receipt_snapshot_id_fkey')"));
        await f.SqlAsync("UPDATE image_upload_record SET image_paths='[]'");await f.SqlAsync("DELETE FROM image_upload_record");
        await using var check=f.Context();Assert.Single(await check.SourceHandoffReceipts.ToListAsync());Assert.Single(await check.UploadSourceSnapshots.ToListAsync());
    }
    [Fact]
    public async Task RawSqlValidIntentCannotCommitWithoutExactAtomicProjectionAndActiveTruncateFailsAsync()
    {
        await using var f=await SourceSnapshotFixture.CreateAsync();var (record,request)=await ReadyAsync(f,mixed:true);
        await Assert.ThrowsAsync<PostgresException>(()=>f.SqlAsync("TRUNCATE image_upload_record CASCADE"));
        await using var db=f.Context();await using var transaction=await db.Database.BeginTransactionAsync();
        var canonical=SourceHandoffCanonical.Payload(record.Id,record.ContentRevision,request.SnapshotId,record.StudentId,request.GroupsDigest,request.Targets);
        db.SourceHandoffReceipts.Add(new Ruoyu.Study.Student.Database.Entities.SourceHandoffReceiptEntity
        {
            ReceiptId=Guid.NewGuid(),SnapshotId=request.SnapshotId,SourceUploadId=record.Id,ContentRevision=record.ContentRevision,
            OperationId=$"mistake-handoff:{request.SnapshotId:D}",StudentId=record.StudentId,GroupsDigest=request.GroupsDigest,
            PayloadCanonical=canonical,PayloadDigest=SourceHandoffCanonical.Hash(canonical),
            Targets=JsonSerializer.Serialize(request.Targets,new JsonSerializerOptions(JsonSerializerDefaults.Web)),TargetKeys=request.Targets.Select(t=>t.TargetKey).ToArray(),
            CommittedAt=DateTimeOffset.UtcNow,RemainingImageCount=1,RecordDeleted=false
        });
        await db.SaveChangesAsync();await Assert.ThrowsAsync<PostgresException>(()=>transaction.CommitAsync());
        await using var check=f.Context();Assert.Empty(await check.SourceHandoffReceipts.ToListAsync());Assert.Equal(record.ContentRevision,(await check.ImageUploadRecords.SingleAsync()).ContentRevision);
    }
    [Fact]
    public async Task CorruptedPersistedOriginalResultFailsHistoricalReadInsteadOfInventingReceiptAsync()
    {
        await using var f=await SourceSnapshotFixture.CreateAsync();var (record,request)=await ReadyAsync(f,mixed:true);
        await using var db=f.Context();var provider=new SourceHandoffRepository(db,f.Oss.Object);await provider.ConsumeAsync(record.Id,record.ContentRevision,request,true,default);
        // Simulate damaged restored data using only the fixture administrator; ordinary writers cannot bypass guards.
        await f.SqlAsync("ALTER TABLE source_handoff_receipt DISABLE TRIGGER ALL; UPDATE source_handoff_receipt SET remaining_image_count=2; ALTER TABLE source_handoff_receipt ENABLE TRIGGER ALL");
        Assert.Equal(503,(await Assert.ThrowsAsync<SourceSnapshotException>(()=>provider.GetAsync(record.Id,record.ContentRevision,default))).StatusCode);
        Assert.Equal(503,(await Assert.ThrowsAsync<SourceSnapshotException>(()=>provider.ConsumeAsync(record.Id,record.ContentRevision,request,false,default))).StatusCode);
    }
    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task CancellationImmediatelyBeforeRealStudentCommitRollsBackEntireProjectionAsync(bool mixed)
    {
        await using var f=await SourceSnapshotFixture.CreateAsync();var (record,request)=await ReadyAsync(f,mixed);
        using var cancelled=new CancellationTokenSource();f.Commit.CancelBeforeCommit=cancelled.Cancel;
        await using var db=f.Context();var provider=new SourceHandoffRepository(db,f.Oss.Object);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>provider.ConsumeAsync(record.Id,record.ContentRevision,request,true,cancelled.Token));
        await using var check=f.Context();Assert.Empty(await check.SourceHandoffReceipts.ToListAsync());Assert.Empty(await check.UploadRecordRemovalTombstones.ToListAsync());
        Assert.Equal(record.ContentRevision,(await check.ImageUploadRecords.SingleAsync()).ContentRevision);Assert.Equal(record.Id,(await check.Set<ImageFingerprintEntity>().SingleAsync()).UploadRecordId);Assert.Empty(f.Deletes);
        Assert.True((await provider.ConsumeAsync(record.Id,record.ContentRevision,request,true,default)).Created);
    }

    [Theory]
    [InlineData("missing")][InlineData("length")][InlineData("hash")]
    public async Task ProviderIndependentlyReadsEveryActualTargetAndKeepsSourceOnObjectFaultAsync(string fault)
    {
        await using var f=await SourceSnapshotFixture.CreateAsync();var (record,request)=await ReadyAsync(f,mixed:true);
        var file=f.Files.GetFilePath(request.Targets[0].TargetKey);var original=await File.ReadAllBytesAsync(file);
        if(fault=="missing")File.Delete(file);
        else if(fault=="length")await File.WriteAllBytesAsync(file,original[..^1]);
        else {var changed=original.ToArray();changed[0]^=1;await File.WriteAllBytesAsync(file,changed);}
        await f.StartAsync(handoffsEnabled:true);
        using var failed=await f.SendAsync(HttpMethod.Put,f.Route(record)+"/handoff",scope:"uploads.handoff",content:JsonContent.Create(request));
        Assert.Equal(HttpStatusCode.ServiceUnavailable,failed.StatusCode);
        await using var check=f.Context();Assert.Empty(await check.SourceHandoffReceipts.ToListAsync());
        Assert.Equal(record.ContentRevision,(await check.ImageUploadRecords.SingleAsync()).ContentRevision);Assert.Empty(f.Deletes);
        Assert.True(await new ImageUploadRecordRepository(check).IsSourceFrozenAsync(record.Id));
        await File.WriteAllBytesAsync(file,original);
        using var recovered=await f.SendAsync(HttpMethod.Put,f.Route(record)+"/handoff",scope:"uploads.handoff",content:JsonContent.Create(request));
        Assert.Equal(HttpStatusCode.Created,recovered.StatusCode);Assert.Single(await check.SourceHandoffReceipts.ToListAsync());
    }
    [Fact]
    public async Task CancellationAfterFirstTargetChunkDisposesStreamAndRollsBackReceiptAsync()
    {
        await using var f=await SourceSnapshotFixture.CreateAsync();var (record,request)=await ReadyAsync(f,mixed:true);
        using var cancelled=new CancellationTokenSource();var source=await f.Files.DownloadAsync(request.Targets[0].TargetKey);
        var stream=new CancelAfterChunkStream(source,cancelled);
        f.Oss.Setup(o=>o.DownloadAsync(request.Targets[0].TargetKey)).ReturnsAsync(stream);
        await using var db=f.Context();var provider=new SourceHandoffRepository(db,f.Oss.Object);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>provider.ConsumeAsync(record.Id,record.ContentRevision,request,true,cancelled.Token));
        Assert.True(stream.Disposed);Assert.False(source.CanRead);await using var check=f.Context();Assert.Empty(await check.SourceHandoffReceipts.ToListAsync());
        Assert.Equal(record.ContentRevision,(await check.ImageUploadRecords.SingleAsync()).ContentRevision);Assert.Empty(f.Deletes);
        f.Oss.Setup(o=>o.DownloadAsync(request.Targets[0].TargetKey)).Returns((string key)=>f.Files.DownloadAsync(key));
        Assert.True((await provider.ConsumeAsync(record.Id,record.ContentRevision,request,true,default)).Created);
    }
    private sealed class CancelAfterChunkStream(Stream source,CancellationTokenSource cancelled):Stream
    {
        internal bool Disposed {get;private set;}
        public override bool CanRead => source.CanRead;
        public override bool CanSeek => source.CanSeek;
        public override bool CanWrite => false;
        public override long Length => source.Length;
        public override long Position { get => source.Position; set => source.Position = value; }
        public override void Flush() => source.Flush();
        public override int Read(byte[] buffer,int offset,int count) => source.Read(buffer,offset,count);
        public override long Seek(long offset,SeekOrigin origin) => source.Seek(offset,origin);
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer,int offset,int count) => throw new NotSupportedException();
        public override ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken ct=default)
        {
            if(Position>0){cancelled.Cancel();ct.ThrowIfCancellationRequested();}
            return source.ReadAsync(buffer[..1],ct);
        }
        protected override void Dispose(bool disposing){Disposed=true;if(disposing)source.Dispose();base.Dispose(disposing);}
    }

}
