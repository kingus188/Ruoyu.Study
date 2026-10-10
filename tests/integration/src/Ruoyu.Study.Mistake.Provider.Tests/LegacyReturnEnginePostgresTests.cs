using Moq;
using Ruoyu.Study.Common.Oss;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using System.Net;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Ruoyu.Study.Mistake.Database;
using Ruoyu.Study.Mistake.Database.Entities;
using Ruoyu.Study.Mistake.Database.Repositories;
using Ruoyu.Study.Mistake.Domain.Services;
using Ruoyu.Study.Mistake.Host.Services.Intake;
using Ruoyu.Study.Mistake.Service.Intake;

namespace Ruoyu.Study.Mistake.Service.Tests;

public sealed class LegacyReturnEnginePostgresTests
{
    private static async Task<SourceIntakeFixture> FixtureAsync()
    {
        var f = await SourceIntakeFixture.CreateAsync(sourceStrict: true);
        f.Copy = (a,b) => f.Source.Files.CopyObjectAsync(a,b); return f;
    }
    private static async Task AssertCompletedAsync(SourceIntakeFixture f, Guid id)
    {
        await using var db=f.Context();var op=await db.LegacyReturns.SingleAsync(o=>o.ItemId==id);
        Assert.Equal("Completed",op.Phase);Assert.Equal(3,(await db.MistakeItems.SingleAsync(i=>i.Id==id)).ReviewStatus);
        Assert.Equal(1,await db.ProcessLogs.CountAsync(l=>l.MistakeItemId==id && l.Action==4));
        Assert.Equal(1,await db.ProcessLogs.CountAsync(l=>l.MistakeItemId==id && l.Action==1));
        Assert.Equal(1,await db.MistakePractices.CountAsync(p=>p.MistakeItemId==id));
        await using var student=f.Source.Context();var receipt=await student.ReturnedRecordOperations.SingleAsync(o=>o.OperationId==op.OperationId);
        Assert.Equal(op.ConfirmedRecordId,receipt.UploadRecordId);Assert.Equal(op.PayloadDigest,receipt.PayloadDigest);
        Assert.DoesNotContain("delete",f.SideEffects);Assert.Empty(f.Source.Deletes);
    }
    [Theory]
    [InlineData(1,false)][InlineData(2,false)][InlineData(3,false)][InlineData(4,false)][InlineData(5,false)][InlineData(6,false)][InlineData(7,false)][InlineData(8,false)][InlineData(9,false)][InlineData(10,false)][InlineData(11,false)][InlineData(12,false)][InlineData(13,false)][InlineData(14,false)][InlineData(15,false)]
    [InlineData(1,true)][InlineData(2,true)][InlineData(3,true)][InlineData(4,true)][InlineData(5,true)][InlineData(6,true)][InlineData(7,true)][InlineData(8,true)][InlineData(9,true)][InlineData(10,true)][InlineData(11,true)][InlineData(12,true)][InlineData(13,true)][InlineData(14,true)][InlineData(15,true)]
    public async Task ActualCommitFailureAndResponseLossOnlyDurableSuccessRecoversAsync(int boundary,bool lost)
    {
        await using var f=await FixtureAsync();var id=await LegacyReturnPostgresTests.ReadyAsync(f);
        if(lost)f.Fault.LoseCommitNumber=boundary;else f.Fault.FailCommitNumber=boundary;
        try{await f.LegacyService().ReturnAsync(id,f.Actor.ToString(),"Reason",null,0,0);}catch(SourceIntakeException e){Assert.Equal(503,e.StatusCode);}
        f.Fault.LoseCommitNumber=0;f.Fault.FailCommitNumber=0;
        await f.SqlAsync("UPDATE legacy_return SET lease_until=NULL WHERE phase NOT IN ('Completed','Conflict') AND lease_until>clock_timestamp()");
        Assert.True((await f.LegacyService().ReturnAsync(id,f.Actor.ToString(),"Reason",null,0,0)).Success);await AssertCompletedAsync(f,id);
    }
    [Theory]
    [InlineData("operation")][InlineData("student")][InlineData("record")][InlineData("version")][InlineData("digest")][InlineData("time")][InlineData("offset")]
    [InlineData("401")][InlineData("403")][InlineData("404")][InlineData("503")][InlineData("bad-json")][InlineData("lost-post")][InlineData("disconnect")]
    public async Task RealReceiptFaultKeepsPendingOrConflictAndHistoricalGetSurvivesDeletionAsync(string fault)
    {
        await using var f=await FixtureAsync();var id=await LegacyReturnPostgresTests.ReadyAsync(f);
        using var http=new HttpClient(new ProviderFault(f.SnapshotHttp,fault)){BaseAddress=f.SnapshotHttp.BaseAddress};
        try{var result=await f.LegacyService(new SourceReturnClient(http,f.Identity)).ReturnAsync(id,f.Actor.ToString(),"Reason",null,0,0);Assert.False(result.Success);}catch(SourceIntakeException e){Assert.True(e.StatusCode is 409 or 503);}
        await using var db=f.Context();var op=await db.LegacyReturns.SingleAsync();Assert.NotEqual("Completed",op.Phase);Assert.Equal(1,(await db.MistakeItems.SingleAsync()).ReviewStatus);
        var conflict=fault is "operation" or "student" or "record" or "version" or "digest" or "time" or "offset";
        Assert.Equal(conflict ? "Conflict" : "Sending",op.Phase);var posts=f.Source.Requests.Count(r=>r.Method=="POST");
        if(conflict){await Assert.ThrowsAsync<SourceIntakeException>(()=>f.LegacyService().ResumeAsync(id));Assert.Equal(posts,f.Source.Requests.Count(r=>r.Method=="POST"));return;}
        await using(var student=f.Source.Context())await student.ImageUploadRecords.Where(r=>r.Id==student.ReturnedRecordOperations.Select(o=>o.UploadRecordId).First()).ExecuteDeleteAsync();
        Assert.True((await f.LegacyService().ResumeAsync(id)).Success);Assert.Equal(posts,f.Source.Requests.Count(r=>r.Method=="POST"));await AssertCompletedAsync(f,id);
    }
    [Fact]
    public async Task PartialCopyAndCancellationLateCopyUseNewKeysAndStableSelectionsAsync()
    {
        await using var f=await FixtureAsync();var id=await LegacyReturnPostgresTests.ReadyAsync(f,["uploads/a.jpg","uploads/b.jpg"]);var count=0;string? unknown=null;
        f.Copy=async(a,b)=>{if(++count==2){unknown=b;await f.Source.Files.CopyObjectAsync(a,b);throw new IOException("Injected Copy response loss.");}await f.Source.Files.CopyObjectAsync(a,b);};
        await Assert.ThrowsAsync<SourceIntakeException>(()=>f.LegacyService().ReturnAsync(id,f.Actor.ToString(),"Reason",null,0,0));
        await using var db=f.Context();var first=(await db.LegacyReturnObjects.SingleAsync(o=>o.Position==0)).SelectedAttemptId;
        Assert.NotNull(first);Assert.DoesNotContain(f.Source.Requests,r=>r.Method=="POST");
        var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);string? late=null;
        f.Copy=async(a,b)=>{late=b;entered.SetResult();await release.Task;await f.Source.Files.CopyObjectAsync(a,b);};
        using var cancel=new CancellationTokenSource();var running=f.LegacyService().ResumeAsync(id,cancel.Token);await entered.Task.WaitAsync(TimeSpan.FromSeconds(15));cancel.Cancel();await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>running);
        f.Copy=(a,b)=>f.Source.Files.CopyObjectAsync(a,b);Assert.True((await f.LegacyService().ResumeAsync(id)).Success);
        db.ChangeTracker.Clear();var objects=await db.LegacyReturnObjects.ToListAsync();Assert.Equal(first,objects.Single(o=>o.Position==0).SelectedAttemptId);
        var selectedId=objects.Single(o=>o.Position==1).SelectedAttemptId;
        var selected=(await db.LegacyReturnAttempts.SingleAsync(a=>a.AttemptId==selectedId)).ObjectKey;Assert.NotEqual(unknown,selected);Assert.NotEqual(late,selected);
        release.SetResult();await Task.Delay(100);await AssertCompletedAsync(f,id);
    }
    [Theory]
    [InlineData("missing")][InlineData("changed")]
    public async Task CapturedSourceCannotChangeIdentityAndRestoredBytesRecoverAsync(string fault)
    {
        await using var f=await FixtureAsync();var id=await LegacyReturnPostgresTests.ReadyAsync(f,["uploads/a.jpg","uploads/b.jpg"]);
        var original=await f.Source.Files.DownloadAsync("uploads/a.jpg");using var bytes=new MemoryStream();await original.CopyToAsync(bytes);original.Dispose();
        f.BeforeRead=path=>path=="uploads/b.jpg" ? throw new IOException("Injected unreadable source.") : Task.CompletedTask;
        await Assert.ThrowsAsync<SourceIntakeException>(()=>f.LegacyService().ReturnAsync(id,f.Actor.ToString(),null,null,0,0));f.BeforeRead=null;
        if(fault=="missing")await f.Source.Files.DeleteAsync("uploads/a.jpg");else await f.Source.Files.WriteAsync("uploads/a.jpg",[1,2,3]);
        await Assert.ThrowsAsync<SourceIntakeException>(()=>f.LegacyService().ResumeAsync(id));Assert.DoesNotContain(f.Source.Requests,r=>r.Method=="POST");
        await f.Source.Files.WriteAsync("uploads/a.jpg",bytes.ToArray());Assert.True((await f.LegacyService().ResumeAsync(id)).Success);await AssertCompletedAsync(f,id);
    }
    [Theory]
    [InlineData("uploads/../a.jpg")][InlineData("Uploads/a.jpg")][InlineData("uploads//a.jpg")]
    [InlineData("uploads/mistake-returns/old/original.jpg")]
    public async Task InvalidOldSourcePathsFailBeforeIntentOrExternalIoAsync(string path)
    {
        await using var f=await FixtureAsync();var id=await LegacyReturnPostgresTests.ReadyAsync(f,[path]);
        var error=await Assert.ThrowsAsync<SourceIntakeException>(()=>f.LegacyService().ReturnAsync(id,f.Actor.ToString(),null,null,0,0));
        Assert.Equal(400,error.StatusCode);Assert.Equal(0,await f.ScalarAsync<int>("SELECT count(*)::int FROM legacy_return"));Assert.Empty(f.Reads);Assert.Empty(f.SideEffects);
    }
    [Theory]
    [InlineData(1)][InlineData(2)]
    public async Task ActiveReanalysisAndExistingConfirmedItemRejectBeforeIntentAsync(int status)
    {
        await using var f=await FixtureAsync();var id=await LegacyReturnPostgresTests.ReadyAsync(f);
        await f.SqlAsync($"INSERT INTO reanalyze_job(id,item_id,reviewer_id,student_id,status,created_at,started_at) VALUES('{Guid.NewGuid()}','{id}','{f.Actor}','{f.Student}',{status},now()-interval '1 day',now()-interval '1 day')");
        var error=await Assert.ThrowsAsync<SourceIntakeException>(()=>f.LegacyService().ReturnAsync(id,f.Actor.ToString(),null,null,0,0));Assert.Equal(409,error.StatusCode);
        Assert.Equal(0,await f.ScalarAsync<int>("SELECT count(*)::int FROM legacy_return"));Assert.Empty(f.Reads);Assert.Empty(f.SideEffects);
    }
    private sealed class ProviderFault(HttpClient real,string fault) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct)
        {
            using var forwarded=new HttpRequestMessage(request.Method,request.RequestUri);
            foreach(var h in request.Headers)forwarded.Headers.TryAddWithoutValidation(h.Key,h.Value);
            if(request.Content!=null){forwarded.Content=new ByteArrayContent(await request.Content.ReadAsByteArrayAsync(ct));foreach(var h in request.Content.Headers)forwarded.Content.Headers.TryAddWithoutValidation(h.Key,h.Value);}
            var response=await real.SendAsync(forwarded,ct);
            if(request.Method==HttpMethod.Post && fault=="lost-post") {response.Dispose();throw new IOException("Injected POST response loss after real commit.");}
            if(request.Method!=HttpMethod.Get || response.StatusCode!=HttpStatusCode.OK) return response;
            if(fault=="disconnect") {response.Dispose();throw new IOException("Injected GET disconnect after real receipt read.");}
            if(fault=="404" || fault=="503" || fault=="401" || fault=="403" || fault=="bad-json") {response.Dispose();return new HttpResponseMessage(fault=="404"?HttpStatusCode.NotFound:fault=="503"?HttpStatusCode.ServiceUnavailable:fault=="401"?HttpStatusCode.Unauthorized:fault=="403"?HttpStatusCode.Forbidden:HttpStatusCode.OK){Content=new StringContent("invalid-json")};}
            var json=JsonNode.Parse(await response.Content.ReadAsStringAsync(ct))!;var data=json["data"]!;
            switch(fault) {case "operation":data["operationId"]="other";break;case "student":data["studentId"]="other";break;case "record":data["uploadRecordId"]=Guid.Empty;break;case "version":data["digestVersion"]="unknown";break;case "digest":data["payloadDigest"]=new string('0',64);break;case "time":data["createdAt"]="not-a-time";break;case "offset":data["createdAt"]="2026-10-03T00:00:00+08:00";break;}
            response.Dispose();return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(json.ToJsonString(),System.Text.Encoding.UTF8,"application/json")};
        }
    }
    [Theory]
    [InlineData(false)][InlineData(true)]
    public async Task UntrustedRealTlsReceiptFailsClosedWithoutAnonymousOrPostFallbackAsync(bool badSan)
    {
        await using var f=await FixtureAsync();var id=await LegacyReturnPostgresTests.ReadyAsync(f);var posts=f.Source.Requests.Count(r=>r.Method=="POST");
        using var trusted=f.Source.CreateTrustedHandler();
        HttpMessageHandler transport=new HttpClientHandler{UseProxy=false};var address=f.SnapshotHttp.BaseAddress!;
        if(badSan)
        {
            var socket=new SocketsHttpHandler{UseProxy=false};
            socket.ConnectCallback=async (_,ct)=>{var tcp=new System.Net.Sockets.TcpClient();try{await tcp.ConnectAsync(IPAddress.Loopback,address.Port,ct);return tcp.GetStream();}catch{tcp.Dispose();throw;}};
            socket.SslOptions.RemoteCertificateValidationCallback=(_,cert,chain,errors)=>trusted.ServerCertificateCustomValidationCallback!(new HttpRequestMessage(),cert as System.Security.Cryptography.X509Certificates.X509Certificate2,chain,errors);
            transport.Dispose();transport=socket;address=new Uri($"https://bad-san.fixture:{address.Port}");
        }
        using var token=new Ruoyu.Study.Mistake.Host.StudentServiceTokenHandler(f.Identity){InnerHandler=transport};using var client=new HttpClient(token){BaseAddress=address};
        var error=await Assert.ThrowsAsync<SourceIntakeException>(()=>f.LegacyService(new SourceReturnClient(client,f.Identity)).ReturnAsync(id,f.Actor.ToString(),"Reason",null,0,0));Assert.Equal("return_receipt_unavailable",error.ErrorKind);Assert.Equal(posts,f.Source.Requests.Count(r=>r.Method=="POST"));Assert.Equal("Sending",await f.ScalarAsync<string>("SELECT phase FROM legacy_return"));Assert.True((await f.LegacyService().ResumeAsync(id)).Success);
    }

    [Theory]
    [InlineData(false, null)][InlineData(true, "")][InlineData(true, "Cause")]
    public async Task DirectMultipleImagesAndCanonicalReplayPreserveHistoryAsync(bool oldSource, string? cause)
    {
        await using var f = await FixtureAsync();
        var id = await LegacyReturnPostgresTests.ReadyAsync(f, ["uploads/A.jpg", "uploads/b.jpg", "uploads/A.jpg"], oldSource);
        Assert.True((await f.LegacyService().ReturnAsync(id, f.Actor.ToString(), "Reason", cause, 8, 2)).Success);
        await AssertCompletedAsync(f, id);
        await using var db = f.Context();
        Assert.Equal(new[] { "uploads/A.jpg", "uploads/b.jpg" }, (await db.LegacyReturnObjects.OrderBy(o => o.Position).ToListAsync()).Select(o => o.SourcePath));
        Assert.Equal(cause, (await db.MistakeItems.SingleAsync()).RootCause);
        var repo = new MistakeItemRepository(db);
        Assert.Empty((await repo.GetListAsync(f.Student.ToString(), 0, 0, 0, 1, 20)).Items);
        Assert.Single((await repo.GetListAsync(f.Student.ToString(), 0, 0, 3, 1, 20)).Items);
        Assert.NotNull(await repo.GetByIdAsync(id));
        Assert.Equal(0, (await repo.GetPendingReviewUploadsAsync(1, 20)).TotalCount);
        var op = await db.LegacyReturns.SingleAsync();
        var posts = f.Source.Requests.Count(r => r.Method == "POST");
        await using (var student = f.Source.Context())
            await student.ImageUploadRecords.Where(r => r.Id == op.ConfirmedRecordId).ExecuteDeleteAsync();
        Assert.True((await f.LegacyService(enabled: false).ReturnAsync(id, f.Actor.ToString(), "Reason", cause, 8, 2)).Success);
        Assert.Equal(posts, f.Source.Requests.Count(r => r.Method == "POST"));
        foreach (var different in new[] {
            (Guid.NewGuid().ToString(), "Reason", cause, 8, 2),
            (f.Actor.ToString(), "Other", cause, 8, 2),
            (f.Actor.ToString(), "Reason", cause is null ? "" : null, 8, 2),
            (f.Actor.ToString(), "Reason", cause, 9, 2),
            (f.Actor.ToString(), "Reason", cause, 8, 3) })
        {
            var error = await Assert.ThrowsAsync<SourceIntakeException>(() => f.LegacyService().ReturnAsync(id, different.Item1, different.Item2, different.Item3, different.Item4, different.Item5));
            Assert.Equal(409, error.StatusCode);
        }
        Assert.Equal(posts, f.Source.Requests.Count(r => r.Method == "POST"));
    }

    [Fact]
    public async Task DirectConcurrentResumeFencesExpiredOwnerAndKeepsOtherItemsIndependentAsync()
    {
        await using var f = await FixtureAsync();
        var id = await LegacyReturnPostgresTests.ReadyAsync(f);
        var other = await LegacyReturnPostgresTests.ReadyAsync(f);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        string? late = null; var copies = 0;
        f.Copy = async (a, b) => { if (Interlocked.Increment(ref copies) == 1) { late = b; entered.SetResult(); await release.Task; } await f.Source.Files.CopyObjectAsync(a, b); };
        var owner = f.LegacyService().ReturnAsync(id, f.Actor.ToString(), null, null, 0, 0);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
        Assert.False((await f.LegacyService().ReturnAsync(id, f.Actor.ToString(), null, null, 0, 0)).Success);
        var different = await Assert.ThrowsAsync<SourceIntakeException>(() => f.LegacyService().ReturnAsync(id, f.Actor.ToString(), "Different", null, 0, 0));
        Assert.Equal(409, different.StatusCode);
        var writes = new[] { $"UPDATE mistake_item SET review_status=2 WHERE id='{id}'", $"DELETE FROM mistake_item WHERE id='{id}'", $"UPDATE mistake_item SET root_cause='evil' WHERE id='{id}'", $"DELETE FROM process_log WHERE mistake_item_id='{id}'", $"DELETE FROM mistake_practice WHERE mistake_item_id='{id}'", $"INSERT INTO reanalyze_job(id,item_id,reviewer_id,student_id,created_at) VALUES('{Guid.NewGuid()}','{id}','{f.Actor}','{f.Student}',now())" };
        await Task.WhenAll(writes.Select(async sql => { var denied = await Assert.ThrowsAsync<PostgresException>(() => f.SqlAsync(sql)); Assert.Equal("P0001", denied.SqlState); Assert.Equal("return_in_progress", denied.MessageText); }));
        Assert.True((await f.LegacyService().ReturnAsync(other, f.Actor.ToString(), null, null, 0, 0)).Success);
        await f.SqlAsync($"UPDATE legacy_return SET lease_until=NULL WHERE item_id='{id}'");
        var results = await Task.WhenAll(f.LegacyService().ResumeAsync(id), f.LegacyService().ResumeAsync(id));
        Assert.Contains(results, result => result.Success);
        release.SetResult();
        var error = await Assert.ThrowsAsync<SourceIntakeException>(() => owner); Assert.Equal(409, error.StatusCode);
        await using var db = f.Context();
        var selectedId = (await db.LegacyReturnObjects.SingleAsync(o => o.ItemId == id)).SelectedAttemptId;
        Assert.NotEqual(late, (await db.LegacyReturnAttempts.SingleAsync(a => a.AttemptId == selectedId)).ObjectKey);
        await AssertCompletedAsync(f, id); await AssertCompletedAsync(f, other);
        Assert.Equal(2, f.Source.Requests.Count(r => r.Method == "POST"));
    }

    [Theory]
    [InlineData(null)][InlineData("")]
    public async Task InvalidGradeAndSubjectFreezeOriginalZeroAndCauseSemanticsAsync(string? cause)
    {
        await using var f = await FixtureAsync(); var id = await LegacyReturnPostgresTests.ReadyAsync(f);
        await f.SqlAsync($"UPDATE mistake_item SET grade=0,subject=0 WHERE id='{id}'");
        Assert.True((await f.LegacyService().ReturnAsync(id, f.Actor.ToString(), null, cause, -1, 99)).Success);
        await using var db = f.Context(); var item = await db.MistakeItems.SingleAsync(); var op = await db.LegacyReturns.SingleAsync();
        Assert.Equal(0, item.Grade); Assert.Equal(0, item.Subject); Assert.Equal(cause, item.RootCause);
        Assert.Equal(0, op.Grade); Assert.Equal(0, op.Subject); Assert.Equal(cause, op.RootCause);
        await AssertCompletedAsync(f, id);
    }

    [Fact]
    public async Task ConfirmedItemRejectsBeforeIntentAndExternalIoAsync()
    {
        await using var f = await FixtureAsync(); var id = await LegacyReturnPostgresTests.ReadyAsync(f);
        await f.SqlAsync($"UPDATE mistake_item SET review_status=2 WHERE id='{id}'");
        var error = await Assert.ThrowsAsync<SourceIntakeException>(() => f.LegacyService().ReturnAsync(id, f.Actor.ToString(), null, null, 0, 0));
        Assert.Equal(409, error.StatusCode); Assert.Equal(0, await f.ScalarAsync<int>("SELECT count(*)::int FROM legacy_return"));
        Assert.Empty(f.Reads); Assert.Empty(f.SideEffects); Assert.Empty(f.Source.Requests);
    }

    [Fact]
    public async Task EveryExternalReadSeesCompleteDurableIntentBeforeIoAsync()
    {
        await using var f = await FixtureAsync();
        var id = await LegacyReturnPostgresTests.ReadyAsync(f, ["uploads/a.jpg", "uploads/b.jpg", "uploads/a.jpg"]);
        f.BeforeRead = async _ => {
            Assert.Equal(1, await f.ScalarAsync<int>("SELECT count(*)::int FROM legacy_return"));
            Assert.Equal(2, await f.ScalarAsync<int>("SELECT count(*)::int FROM legacy_return_object"));
            Assert.Equal(1, await f.ScalarAsync<int>("SELECT review_status FROM mistake_item LIMIT 1"));
        };
        Assert.True((await f.LegacyService().ReturnAsync(id, f.Actor.ToString(), null, null, 0, 0)).Success);
        await AssertCompletedAsync(f, id);
        await using var db = f.Context();
        foreach (var obj in await db.LegacyReturnObjects.ToListAsync()) Assert.True(await f.Source.Files.ObjectExistsAsync(obj.SourcePath));
    }

    [Theory]
    [InlineData("edit")][InlineData("consume")][InlineData("delete")]
    public async Task HistoricalReceiptCompletesPendingAfterLegitimateStudentChangesWithoutPostAsync(string mutation)
    {
        await using var f = await FixtureAsync(); var id = await LegacyReturnPostgresTests.ReadyAsync(f);
        // Unlike the protocol-only fixture's text bytes, Student rotation requires a real image.
        using (var image = new Image<Rgba32>(4, 6, new Rgba32(40, 90, 210)))
        {
            using var encoded = new MemoryStream(); await image.SaveAsJpegAsync(encoded);
            await using var originalDb = f.Context();
            var path = (await originalDb.MistakeItems.SingleAsync()).SourceRegions[0].SourceImagePath;
            await f.Source.Files.WriteAsync(path, encoded.ToArray());
        }
        f.Source.Oss.Setup(o => o.UploadAsync(It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<OssBucket>(), It.IsAny<string?>()))
            .Returns(async (byte[] bytes, string file, string content, OssBucket bucket, string? folder) => {
                var key = (folder ?? "uploads/fixture") + "/" + file;
                await f.Source.Files.WriteAsync(key, bytes); return key;
            });
        using var http = new HttpClient(new ProviderFault(f.SnapshotHttp, "503")) { BaseAddress = f.SnapshotHttp.BaseAddress };
        await Assert.ThrowsAsync<SourceIntakeException>(() => f.LegacyService(new SourceReturnClient(http, f.Identity)).ReturnAsync(id, f.Actor.ToString(), "Reason", null, 0, 0));
        await using var db = f.Context(); var op = await db.LegacyReturns.SingleAsync();
        Assert.Equal("Sending", op.Phase); var posts = f.Source.Requests.Count(r => r.Method == "POST");
        await using var student = f.Source.Context(); var domain = f.Source.Domain(student);
        var record = await domain.GetUploadRecordAsync(op.ConfirmedRecordId ?? (await student.ReturnedRecordOperations.SingleAsync()).UploadRecordId, f.Student.ToString());
        Assert.NotNull(record);
        if (mutation == "edit") Assert.True(await domain.RotateUploadImageAsync(record!.Id, f.Student.ToString(), 0, 90));
        else if (mutation == "consume") Assert.True((await domain.RemoveProcessedImagesAsync(record!.Id, record.ImagePaths.Select(i => i.Path).ToList())).Success);
        else Assert.True(await domain.DeleteUploadRecordAsync(record!.Id, f.Student.ToString()));
        var receiptBefore = await student.ReturnedRecordOperations.AsNoTracking().SingleAsync();
        Assert.True((await f.LegacyService().ResumeAsync(id)).Success);
        Assert.Equal(posts, f.Source.Requests.Count(r => r.Method == "POST"));
        db.ChangeTracker.Clear(); var completed = await db.LegacyReturns.SingleAsync();
        Assert.Equal("Completed", completed.Phase); Assert.Equal(receiptBefore.UploadRecordId, completed.ConfirmedRecordId);
        Assert.Equal(receiptBefore.PayloadDigest, completed.PayloadDigest); Assert.Equal(3, (await db.MistakeItems.SingleAsync()).ReviewStatus);
        Assert.Equal(1, await db.ProcessLogs.CountAsync(l => l.MistakeItemId == id && l.Action == 4));
        Assert.DoesNotContain("delete", f.SideEffects);
        var receiptAfter = await student.ReturnedRecordOperations.AsNoTracking().SingleAsync();
        Assert.Equal(receiptBefore.UploadRecordId, receiptAfter.UploadRecordId); Assert.Equal(receiptBefore.PayloadDigest, receiptAfter.PayloadDigest); Assert.Equal(receiptBefore.CreatedAt, receiptAfter.CreatedAt);
    }
}
