using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Ruoyu.Study.Mistake.Database;
using Ruoyu.Study.Mistake.Database.Entities;
using Ruoyu.Study.Mistake.Database.Repositories;
using Ruoyu.Study.Mistake.Domain.Services;
using Ruoyu.Study.Mistake.Host.Services.Intake;
using Ruoyu.Study.Mistake.Service.Intake;

namespace Ruoyu.Study.Mistake.Service.Tests;

public sealed class LegacyReturnPostgresTests
{
    private static async Task<SourceIntakeFixture> FixtureAsync()
    {
        var f = await SourceIntakeFixture.CreateAsync(sourceStrict: true);
        f.LegacyReturnsEnabled = true; f.Copy = (a,b) => f.Source.Files.CopyObjectAsync(a,b); return f;
    }
    internal static async Task<Guid> ReadyAsync(SourceIntakeFixture f, string[]? paths = null, bool oldSource = false)
    {
        var record = await f.SeedAsync(paths ?? ["uploads/" + Guid.NewGuid() + ".jpg"]);
        var id = Guid.NewGuid();
        await using var db = f.Context();
        db.MistakeItems.Add(new() { Id = id, StudentId = record.StudentId, SourceUploadId = oldSource ? record.Id.ToString() : "",
            Subject = 1, Grade = 7, ReviewStatus = 1, RootCause = "Old cause", CreatedAt = DateTimeOffset.UtcNow,
            SourceRegions = record.ImagePaths.Where(i=>i.Type=="mistake").Select((i,n)=>new SourceRegionEntry {SourceImagePath=i.Path, BoundingBox=n==2 ? new BoundingBoxEntry {X1=0,Y1=0,X2=4,Y2=4} : null}).ToList() });
        db.ProcessLogs.Add(new() {Id=Guid.NewGuid(), MistakeItemId=id, StudentId=record.StudentId, Action=1, CreatedAt=DateTimeOffset.UtcNow});
        db.MistakePractices.Add(new() {Id=Guid.NewGuid(), MistakeItemId=id, StudentId=record.StudentId, PracticeDate=DateTimeOffset.UtcNow, ImagePaths=["mistakes/practice.jpg"]});
        await db.SaveChangesAsync(); f.Fault.CommitCount=0; return id;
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
    [InlineData(false,null)][InlineData(true,"")][InlineData(true,"Cause")]
    public async Task ActualReviewMultipleFullImagesRetainsHistoryAndSameRequestReplaysAsync(bool oldSource,string? cause)
    {
        await using var f=await FixtureAsync();var id=await ReadyAsync(f,["uploads/A.jpg","uploads/b.jpg","uploads/A.jpg"],oldSource);
        await f.StartAsync();var body=new {reviewStatus=3,reviewerId=f.Actor,rootCause=cause,returnReason="Reason",grade=8,subject=2};
        using var response=await f.SendAsync(HttpMethod.Post,$"/api/mistakes/{id}/review",body,f.Token("teacher"));
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);using var json=JsonDocument.Parse(await response.Content.ReadAsStringAsync());Assert.True(json.RootElement.GetProperty("data").GetProperty("success").GetBoolean());
        await AssertCompletedAsync(f,id);
        await using var db=f.Context();var objects=await db.LegacyReturnObjects.OrderBy(o=>o.Position).ToListAsync();
        Assert.Equal(new[]{"uploads/A.jpg","uploads/b.jpg"},objects.Select(o=>o.SourcePath));
        Assert.Equal(cause,(await db.MistakeItems.SingleAsync()).RootCause);
        var repo=new MistakeItemRepository(db);Assert.Empty((await repo.GetListAsync(f.Student.ToString(),0,0,0,1,20)).Items);
        Assert.Single((await repo.GetListAsync(f.Student.ToString(),0,0,3,1,20)).Items);Assert.NotNull(await repo.GetByIdAsync(id));Assert.Equal(0,(await repo.GetPendingReviewUploadsAsync(1,20)).TotalCount);
        var op=await db.LegacyReturns.SingleAsync();var posts=f.Source.Requests.Count(r=>r.Method=="POST");
        await using(var student=f.Source.Context())await student.ImageUploadRecords.Where(r=>r.Id==op.ConfirmedRecordId).ExecuteDeleteAsync();
        f.LegacyReturnsEnabled=false;await f.StartAsync(false,false);
        using var replay=await f.SendAsync(HttpMethod.Post,$"/api/mistakes/{id}/review",body,f.Token("teacher"));Assert.Equal(HttpStatusCode.OK,replay.StatusCode);Assert.Equal(posts,f.Source.Requests.Count(r=>r.Method=="POST"));
        using var status=await f.SendAsync(HttpMethod.Get,$"/api/mistakes/returns/{id}",token:f.Token());Assert.Equal(HttpStatusCode.OK,status.StatusCode);
        using var summary=JsonDocument.Parse(await status.Content.ReadAsStringAsync());Assert.Equal(6,summary.RootElement.EnumerateObject().Count());
        foreach(var path in new[]{ $"/api/mistakes/{id}", $"/api/mistakes/{id}/process-logs", $"/api/mistakes/{id}/practices", $"/api/mistakes?studentId={f.Student}&subject=0&grade=0&reviewStatus=0&page=1&size=20", $"/api/mistakes/returns/{id}" })
        {using var denied=await f.SendAsync(HttpMethod.Get,path);Assert.Equal(HttpStatusCode.Unauthorized,denied.StatusCode);}
    }
    [Theory]
    [InlineData(1,false)][InlineData(2,false)][InlineData(3,false)][InlineData(4,false)][InlineData(5,false)][InlineData(6,false)][InlineData(7,false)][InlineData(8,false)][InlineData(9,false)][InlineData(10,false)][InlineData(11,false)][InlineData(12,false)][InlineData(13,false)][InlineData(14,false)][InlineData(15,false)]
    [InlineData(1,true)][InlineData(2,true)][InlineData(3,true)][InlineData(4,true)][InlineData(5,true)][InlineData(6,true)][InlineData(7,true)][InlineData(8,true)][InlineData(9,true)][InlineData(10,true)][InlineData(11,true)][InlineData(12,true)][InlineData(13,true)][InlineData(14,true)][InlineData(15,true)]
    public async Task ActualCommitFailureAndResponseLossOnlyDurableSuccessRecoversAsync(int boundary,bool lost)
    {
        await using var f=await FixtureAsync();var id=await ReadyAsync(f);
        if(lost)f.Fault.LoseCommitNumber=boundary;else f.Fault.FailCommitNumber=boundary;
        try{await f.LegacyService().ReturnAsync(id,f.Actor.ToString(),"Reason",null,0,0);}catch(SourceIntakeException e){Assert.Equal(503,e.StatusCode);}
        f.Fault.LoseCommitNumber=0;f.Fault.FailCommitNumber=0;
        await f.SqlAsync("UPDATE legacy_return SET lease_until=NULL WHERE phase NOT IN ('Completed','Conflict') AND lease_until>clock_timestamp()");
        Assert.True((await f.LegacyService().ReturnAsync(id,f.Actor.ToString(),"Reason",null,0,0)).Success);await AssertCompletedAsync(f,id);
    }
    [Theory]
    [InlineData("operation")][InlineData("student")][InlineData("record")][InlineData("version")][InlineData("digest")][InlineData("time")][InlineData("offset")]
    [InlineData("401")][InlineData("403")][InlineData("404")][InlineData("503")][InlineData("bad-json")][InlineData("lost-post")]
    public async Task RealReceiptFaultKeepsPendingOrConflictAndHistoricalGetSurvivesDeletionAsync(string fault)
    {
        await using var f=await FixtureAsync();var id=await ReadyAsync(f);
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
        await using var f=await FixtureAsync();var id=await ReadyAsync(f,["uploads/a.jpg","uploads/b.jpg"]);var count=0;string? unknown=null;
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
    [InlineData(false,false)][InlineData(true,false)][InlineData(true,true)]
    public async Task EverySwitchCombinationProtectsNewAndJournalInputsBeforeIoAsync(bool strict,bool resource)
    {
        await using var f=await FixtureAsync();var id=await ReadyAsync(f);await f.StartAsync(strict,resource);
        var body=new {reviewStatus=3,reviewerId=f.Actor};
        foreach(var token in new string?[]{null,f.Token("user"),f.Token("teacher",issuer:"wrong"),f.Token("teacher",audience:"wrong"),f.Token("teacher",expired:true),f.Token("teacher",sub:"")})
        {using var denied=await f.SendAsync(HttpMethod.Post,$"/api/mistakes/{id}/review",body,token);Assert.True(denied.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden);}
        using var forged=await f.SendAsync(HttpMethod.Post,$"/api/mistakes/{id}/review",new{reviewStatus=3,reviewerId=Guid.NewGuid()},f.Token("teacher"));Assert.Equal(HttpStatusCode.Forbidden,forged.StatusCode);
        Assert.Empty(f.SideEffects);Assert.Equal(0,await f.ScalarAsync<int>("SELECT count(*)::int FROM legacy_return"));
        var jobId=Guid.NewGuid();
        await f.SqlAsync($"INSERT INTO reanalyze_job(id,item_id,reviewer_id,student_id,status,created_at,completed_at) VALUES('{jobId}','{id}','{f.Actor}','{f.Student}',3,now(),now())");
        f.Copy=(_,_)=>throw new IOException("Injected Copy failure.");await Assert.ThrowsAsync<SourceIntakeException>(()=>f.LegacyService().ReturnAsync(id,f.Actor.ToString(),null,null,0,0));
        using var anonymous=await f.SendAsync(HttpMethod.Get,$"/api/mistakes/{id}");Assert.Equal(HttpStatusCode.Unauthorized,anonymous.StatusCode);
        using var cross=await f.SendAsync(HttpMethod.Get,$"/api/mistakes/{id}",token:f.Token("user",sub:Guid.NewGuid().ToString()));Assert.Equal(HttpStatusCode.Forbidden,cross.StatusCode);
        using var userStatus=await f.SendAsync(HttpMethod.Get,$"/api/mistakes/returns/{id}",token:f.Token("user"));Assert.Equal(HttpStatusCode.Forbidden,userStatus.StatusCode);
        using var jobRead=await f.SendAsync(HttpMethod.Post,"/api/mistakes/reanalyze/jobs",new{reviewerId=f.Actor,jobIds=new[]{jobId}});
        Assert.Equal(HttpStatusCode.Unauthorized,jobRead.StatusCode);
        using var jobCross=await f.SendAsync(HttpMethod.Post,"/api/mistakes/reanalyze/jobs",new{reviewerId=Guid.NewGuid(),jobIds=new[]{jobId}},f.Token("teacher"));
        Assert.Equal(HttpStatusCode.Forbidden,jobCross.StatusCode);
        var originalPath=await f.ScalarAsync<string>("SELECT source_path FROM legacy_return_object LIMIT 1");
        using var originalDenied=await f.SendAsync(HttpMethod.Post,"/api/mistakes/presigned-url",new{objectPath=originalPath});
        Assert.Equal(HttpStatusCode.Unauthorized,originalDenied.StatusCode);
        using var originalCross=await f.SendAsync(HttpMethod.Post,"/api/mistakes/presigned-url",new{objectPath=originalPath},f.Token("user",sub:Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Forbidden,originalCross.StatusCode);
        using var originalOwned=await f.SendAsync(HttpMethod.Post,"/api/mistakes/presigned-url",new{objectPath=originalPath},f.Token("user"));
        Assert.Equal(HttpStatusCode.OK,originalOwned.StatusCode);
        foreach(var suffix in new[]{"practices","process-logs"})
        {using var denied=await f.SendAsync(HttpMethod.Get,$"/api/mistakes/{id}/{suffix}");Assert.Equal(HttpStatusCode.Unauthorized,denied.StatusCode);}
        foreach(var path in new[]{"uploads/a.jpg","UPLOADS/a.jpg","uploads/mistake-returns/arbitrary/original.jpg","mistakes/source-targets/arbitrary"})
        {using var image=await f.SendAsync(HttpMethod.Post,"/api/mistakes/presigned-url",new{objectPath=path},f.Token());Assert.True(image.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Forbidden or HttpStatusCode.NotFound);}
        var unknown=await f.ScalarAsync<string>("SELECT object_key FROM legacy_return_attempt LIMIT 1");
        using var unknownImage=await f.SendAsync(HttpMethod.Post,"/api/mistakes/presigned-url",new{objectPath=unknown},f.Token());
        Assert.Equal(HttpStatusCode.Forbidden,unknownImage.StatusCode);
        f.LegacyReturnsEnabled=false;await f.StartAsync(strict,resource);var before=f.SideEffects.Count;
        using var disabled=await f.SendAsync(HttpMethod.Post,$"/api/mistakes/{id}/review",body,f.Token("teacher"));Assert.Equal(HttpStatusCode.ServiceUnavailable,disabled.StatusCode);Assert.Equal(before,f.SideEffects.Count);
        using var status=await f.SendAsync(HttpMethod.Get,$"/api/mistakes/returns/{id}",token:f.Token());Assert.Equal(HttpStatusCode.OK,status.StatusCode);
        f.LegacyReturnsEnabled=true;f.Copy=(a,b)=>f.Source.Files.CopyObjectAsync(a,b);Assert.True((await f.LegacyService().ResumeAsync(id)).Success);
    }
    [Fact]
    public async Task PendingHttpConcurrentWritersAndActualRestartWorkerFinishSameOperationAsync()
    {
        await using var f=await FixtureAsync();var id=await ReadyAsync(f);await f.StartAsync();
        var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Copy=async(a,b)=>{entered.TrySetResult();await release.Task;await f.Source.Files.CopyObjectAsync(a,b);};
        using var cancel=new CancellationTokenSource();var running=f.LegacyService().ReturnAsync(id,f.Actor.ToString(),"Reason",null,0,0,cancel.Token);await entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
        using var pending=await f.SendAsync(HttpMethod.Post,$"/api/mistakes/{id}/review",new{reviewStatus=3,reviewerId=f.Actor,returnReason="Reason"},f.Token("teacher"));Assert.Equal(HttpStatusCode.Accepted,pending.StatusCode);
        using var json=JsonDocument.Parse(await pending.Content.ReadAsStringAsync());Assert.False(json.RootElement.GetProperty("data").GetProperty("success").GetBoolean());
        var writes=new[]{"UPDATE mistake_item SET review_status=2","DELETE FROM mistake_item","UPDATE mistake_item SET root_cause='evil'","DELETE FROM process_log","DELETE FROM mistake_practice",$"INSERT INTO reanalyze_job(id,item_id,reviewer_id,student_id,created_at) VALUES('{Guid.NewGuid()}','{id}','{f.Actor}','{f.Student}',now())"};
        await Task.WhenAll(writes.Select(s=>Assert.ThrowsAsync<PostgresException>(()=>f.SqlAsync(s))));
        using var confirm=await f.SendAsync(HttpMethod.Post,$"/api/mistakes/{id}/review",new{reviewStatus=2,reviewerId=f.Actor},f.Token("teacher"));Assert.Equal(HttpStatusCode.Conflict,confirm.StatusCode);
        foreach(var (method,path,body) in new (HttpMethod,string,object?)[] {
            (HttpMethod.Put,$"/api/mistakes/{id}",new{studentId=f.Student,subject=1,grade=7,sourceRegions=Array.Empty<object>()}),
            (HttpMethod.Delete,$"/api/mistakes/{id}",null),
            (HttpMethod.Post,$"/api/mistakes/{id}/practices",new{studentId=f.Student,imagePaths=new[]{"mistakes/p.jpg"}}),
            (HttpMethod.Post,$"/api/mistakes/{id}/process-logs",new{studentId=f.Student,action=1,details="Attempt"}),
            (HttpMethod.Post,$"/api/mistakes/{id}/reanalyze",new{reviewerId=f.Actor,studentId=f.Student}) })
        {using var rejected=await f.SendAsync(method,path,body,f.Token(path.EndsWith("practices") || path.EndsWith("process-logs") ? "user" : "admin"));Assert.Equal(HttpStatusCode.Conflict,rejected.StatusCode);}
        await Assert.ThrowsAsync<SourceIntakeException>(()=>f.LegacyService().ReturnAsync(id,f.Actor.ToString(),"Different",null,0,0));
        cancel.Cancel();await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>running);release.SetResult();f.Copy=(a,b)=>f.Source.Files.CopyObjectAsync(a,b);
        await f.StartAsync();var worker=new LegacyReturnWorker(f.App!.Services.GetRequiredService<IServiceScopeFactory>(),NullLogger<LegacyReturnWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);var deadline=DateTime.UtcNow.AddSeconds(15);while((await f.LegacyService().GetAsync(id))!.State!="Completed" && DateTime.UtcNow<deadline)await Task.Delay(100);
        await worker.StopAsync(CancellationToken.None);worker.Dispose();await AssertCompletedAsync(f,id);
    }
    [Theory]
    [InlineData("missing")][InlineData("changed")]
    public async Task CapturedSourceCannotChangeIdentityAndRestoredBytesRecoverAsync(string fault)
    {
        await using var f=await FixtureAsync();var id=await ReadyAsync(f,["uploads/a.jpg","uploads/b.jpg"]);
        var original=await f.Source.Files.DownloadAsync("uploads/a.jpg");using var bytes=new MemoryStream();await original.CopyToAsync(bytes);original.Dispose();
        f.BeforeRead=path=>path=="uploads/b.jpg" ? throw new IOException("Injected unreadable source.") : Task.CompletedTask;
        await Assert.ThrowsAsync<SourceIntakeException>(()=>f.LegacyService().ReturnAsync(id,f.Actor.ToString(),null,null,0,0));f.BeforeRead=null;
        if(fault=="missing")await f.Source.Files.DeleteAsync("uploads/a.jpg");else await f.Source.Files.WriteAsync("uploads/a.jpg",[1,2,3]);
        await Assert.ThrowsAsync<SourceIntakeException>(()=>f.LegacyService().ResumeAsync(id));Assert.DoesNotContain(f.Source.Requests,r=>r.Method=="POST");
        await f.Source.Files.WriteAsync("uploads/a.jpg",bytes.ToArray());Assert.True((await f.LegacyService().ResumeAsync(id)).Success);await AssertCompletedAsync(f,id);
    }
    [Fact]
    public async Task TwoActualWorkersFenceExpiredOwnerAndKeepOtherItemsIndependentAsync()
    {
        await using var f=await FixtureAsync();var id=await ReadyAsync(f);var other=await ReadyAsync(f);await f.StartAsync();
        var entered=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);var release=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        string? late=null;var copies=0;
        f.Copy=async(a,b)=>{if(Interlocked.Increment(ref copies)==1){late=b;entered.SetResult();await release.Task;}await f.Source.Files.CopyObjectAsync(a,b);};
        using var ownerCancel=new CancellationTokenSource();
        var owner=f.LegacyService().ReturnAsync(id,f.Actor.ToString(),null,null,0,0,ownerCancel.Token);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(15));
        Assert.True((await f.LegacyService().ReturnAsync(other,f.Actor.ToString(),null,null,0,0)).Success);
        await f.SqlAsync($"UPDATE legacy_return SET lease_until=NULL WHERE item_id='{id}'");
        var scopes=f.App!.Services.GetRequiredService<IServiceScopeFactory>();
        using var first=new LegacyReturnWorker(scopes,NullLogger<LegacyReturnWorker>.Instance);
        using var second=new LegacyReturnWorker(scopes,NullLogger<LegacyReturnWorker>.Instance);
        await Task.WhenAll(first.StartAsync(CancellationToken.None),second.StartAsync(CancellationToken.None));
        var deadline=DateTime.UtcNow.AddSeconds(15);
        while((await f.LegacyService().GetAsync(id))!.State!="Completed" && DateTime.UtcNow<deadline)await Task.Delay(100);
        release.SetResult();var error=await Assert.ThrowsAsync<SourceIntakeException>(()=>owner);Assert.Equal(409,error.StatusCode);
        await Task.WhenAll(first.StopAsync(CancellationToken.None),second.StopAsync(CancellationToken.None));
        await using var db=f.Context();var selectedId=(await db.LegacyReturnObjects.SingleAsync(o=>o.ItemId==id)).SelectedAttemptId;
        Assert.NotEqual(late,(await db.LegacyReturnAttempts.SingleAsync(a=>a.AttemptId==selectedId)).ObjectKey);
        await AssertCompletedAsync(f,id);await AssertCompletedAsync(f,other);
        Assert.Equal(2,f.Source.Requests.Count(r=>r.Method=="POST"));
    }
    [Theory]
    [InlineData("uploads/../a.jpg")][InlineData("Uploads/a.jpg")][InlineData("uploads//a.jpg")]
    [InlineData("uploads/mistake-returns/old/original.jpg")]
    public async Task InvalidOldSourcePathsFailBeforeIntentOrExternalIoAsync(string path)
    {
        await using var f=await FixtureAsync();var id=await ReadyAsync(f,[path]);
        var error=await Assert.ThrowsAsync<SourceIntakeException>(()=>f.LegacyService().ReturnAsync(id,f.Actor.ToString(),null,null,0,0));
        Assert.Equal(400,error.StatusCode);Assert.Equal(0,await f.ScalarAsync<int>("SELECT count(*)::int FROM legacy_return"));Assert.Empty(f.Reads);Assert.Empty(f.SideEffects);
        await f.StartAsync();
        using var response=await f.SendAsync(HttpMethod.Post,$"/api/mistakes/{id}/review",new{reviewStatus=3,reviewerId=f.Actor},f.Token("teacher"));
        Assert.Equal(HttpStatusCode.BadRequest,response.StatusCode);Assert.Empty(f.Reads);Assert.Empty(f.SideEffects);
    }
    [Theory]
    [InlineData(1)][InlineData(2)]
    public async Task ActiveReanalysisAndExistingConfirmedItemRejectBeforeIntentAsync(int status)
    {
        await using var f=await FixtureAsync();var id=await ReadyAsync(f);
        await f.SqlAsync($"INSERT INTO reanalyze_job(id,item_id,reviewer_id,student_id,status,created_at,started_at) VALUES('{Guid.NewGuid()}','{id}','{f.Actor}','{f.Student}',{status},now()-interval '1 day',now()-interval '1 day')");
        var error=await Assert.ThrowsAsync<SourceIntakeException>(()=>f.LegacyService().ReturnAsync(id,f.Actor.ToString(),null,null,0,0));Assert.Equal(409,error.StatusCode);
        Assert.Equal(0,await f.ScalarAsync<int>("SELECT count(*)::int FROM legacy_return"));Assert.Empty(f.Reads);Assert.Empty(f.SideEffects);
    }
    [Fact]
    public async Task RealAdminStatusDatabaseFaultIs503AndMissingOperationIs404Async()
    {
        await using var f=await FixtureAsync();var id=await ReadyAsync(f);await f.StartAsync();
        using var missing=await f.SendAsync(HttpMethod.Get,$"/api/mistakes/returns/{id}",token:f.Token());
        Assert.Equal(HttpStatusCode.NotFound,missing.StatusCode);
        await f.SqlAsync("ALTER TABLE legacy_return RENAME TO unavailable_legacy_return");
        try
        {
            using var unavailable=await f.SendAsync(HttpMethod.Get,$"/api/mistakes/returns/{id}",token:f.Token());
            Assert.Equal(HttpStatusCode.ServiceUnavailable,unavailable.StatusCode);
            using var json=JsonDocument.Parse(await unavailable.Content.ReadAsStringAsync());
            Assert.Equal("database_unavailable",json.RootElement.GetProperty("errorKind").GetString());Assert.False(json.RootElement.GetProperty("success").GetBoolean());
        }
        finally{await f.SqlAsync("ALTER TABLE unavailable_legacy_return RENAME TO legacy_return");}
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
        await using var f=await FixtureAsync();var id=await ReadyAsync(f);var posts=f.Source.Requests.Count(r=>r.Method=="POST");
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

}
