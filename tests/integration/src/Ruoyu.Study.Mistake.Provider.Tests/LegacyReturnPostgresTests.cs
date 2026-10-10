using System.Net;
using System.Text.Json;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.Mistake.Database;
using Ruoyu.Study.Mistake.Database.Entities;
using Ruoyu.Study.Mistake.Database.Repositories;
using Ruoyu.Study.Mistake.Domain.Services;
using Ruoyu.Study.Mistake.Host.Services.Intake;
using Ruoyu.Study.Mistake.Service.Intake;
using Ruoyu.Study.Mistake.StudentClient;

namespace Ruoyu.Study.Mistake.Service.Tests;

public sealed class LegacyReturnPostgresTests
{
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
    private static async Task<LegacyReturnEntity> SeedJournalAsync(SourceIntakeFixture f, Guid id, string phase, string? cause = null)
    {
        var journal = new LegacyReturnJournal(f.DatabaseOptions);
        var op = await journal.CreateAsync(id, f.Actor.ToString(), "Reason", cause, 8, 2);
        if (phase == "Capturing") return op;
        await using var db = f.Context();
        var objects = await db.LegacyReturnObjects.Where(o => o.ItemId == id).OrderBy(o => o.Position).ToListAsync();
        foreach (var obj in objects)
        {
            using var stream = await f.Source.Files.DownloadAsync(obj.SourcePath);
            using var memory = new MemoryStream(); await stream.CopyToAsync(memory);
            var bytes = memory.ToArray();
            await journal.CaptureAsync(id, op.OwnerId, op.Fence, obj.Position, bytes.Length, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
        }
        await journal.PrepareAsync(id, op.OwnerId, op.Fence);
        if (phase == "Prepared") return (await journal.GetAsync(id))!;
        var selected = new List<ImageEntryDto>();
        foreach (var obj in await db.LegacyReturnObjects.AsNoTracking().Where(o => o.ItemId == id).OrderBy(o => o.Position).ToListAsync())
        {
            var attempt = await journal.ReserveAsync(id, op.OwnerId, op.Fence, obj.Position);
            await f.Source.Files.CopyObjectAsync(obj.SourcePath, attempt.ObjectKey);
            await journal.SettleAsync(id, op.OwnerId, op.Fence, attempt.AttemptId);
            await journal.SelectAsync(id, op.OwnerId, op.Fence, attempt.AttemptId, obj.ExpectedLength!.Value, obj.ExpectedSha256!);
            selected.Add(new() { Path = attempt.ObjectKey, Type = "mistake" });
        }
        var payload = new CreateReturnedRecordRequest { OperationId = op.OperationId, Comments = "Rejected", ReturnReason = "Reason", ImageEntries = selected };
        var json = JsonSerializer.Serialize(payload, IntakeCanonical.Json);
        var digest = SourceReturnClient.Digest(op.StudentId, payload);
        await journal.SendAsync(id, op.OwnerId, op.Fence, json, digest);
        if (phase == "Completed")
            await journal.CompleteAsync(id, op.OwnerId, op.Fence, op.OperationId, op.StudentId, Guid.NewGuid(), DateTimeOffset.UtcNow, "returned-payload-v1", digest);
        if (phase == "Conflict") await journal.ErrorAsync(id, op.OwnerId, op.Fence, "return_receipt_conflict", true);
        return (await journal.GetAsync(id))!;
    }
    private static Task<string> FactsAsync(SourceIntakeFixture f) => f.ScalarAsync<string>("SELECT jsonb_build_object('op',(SELECT jsonb_agg(to_jsonb(t)) FROM legacy_return t),'objects',(SELECT jsonb_agg(to_jsonb(t)) FROM legacy_return_object t),'attempts',(SELECT jsonb_agg(to_jsonb(t)) FROM legacy_return_attempt t),'items',(SELECT jsonb_agg(to_jsonb(t)) FROM mistake_item t),'practices',(SELECT jsonb_agg(to_jsonb(t)) FROM mistake_practice t),'logs',(SELECT jsonb_agg(to_jsonb(t)) FROM process_log t))::text");

    [Theory]
    [InlineData(false,false)][InlineData(true,false)][InlineData(true,true)]
    public async Task EverySwitchCombinationProtectsNewAndJournalInputsBeforeIoAsync(bool strict, bool resource)
    {
        await using var f = await SourceIntakeFixture.CreateAsync(sourceStrict: true);
        var id = await ReadyAsync(f, oldSource: true); await f.StartAsync(strict,resource);
        var body = new { reviewStatus=3,reviewerId=f.Actor,returnReason="Reason",grade=8,subject=2 };
        foreach(var token in new string?[]{null,f.Token("user"),f.Token("teacher",issuer:"wrong"),f.Token("teacher",audience:"wrong"),f.Token("teacher",expired:true),f.Token("teacher",sub:"")})
        { using var denied=await f.SendAsync(HttpMethod.Post,$"/api/mistakes/{id}/review",body,token);Assert.True(denied.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden); }
        using var forged=await f.SendAsync(HttpMethod.Post,$"/api/mistakes/{id}/review",new{reviewStatus=3,reviewerId=Guid.NewGuid()},f.Token("teacher"));Assert.Equal(HttpStatusCode.Forbidden,forged.StatusCode);
        using var disabled=await f.SendAsync(HttpMethod.Post,$"/api/mistakes/{id}/review",body,f.Token("teacher"));Assert.Equal(HttpStatusCode.ServiceUnavailable,disabled.StatusCode);
        Assert.Equal(0,await f.ScalarAsync<int>("SELECT count(*)::int FROM legacy_return"));
        Assert.Empty(f.Reads);Assert.Empty(f.SideEffects);Assert.Empty(f.Source.Requests);
        var jobId=Guid.NewGuid();
        await f.SqlAsync($"INSERT INTO reanalyze_job(id,item_id,reviewer_id,student_id,status,created_at,completed_at) VALUES('{jobId}','{id}','{f.Actor}','{f.Student}',3,now(),now())");
        var op=await SeedJournalAsync(f,id,"Prepared");
        var journal=new LegacyReturnJournal(f.DatabaseOptions);var unknown=await journal.ReserveAsync(id,op.OwnerId,op.Fence,0);await journal.UnknownAsync(id,op.OwnerId,op.Fence,unknown.AttemptId);
        var before=await FactsAsync(f);
        var routes=new[]{ $"/api/mistakes/{id}", $"/api/mistakes/{id}/practices", $"/api/mistakes/{id}/process-logs" };
        foreach(var route in routes)
        { using var anonymous=await f.SendAsync(HttpMethod.Get,route); Assert.Equal(HttpStatusCode.Unauthorized,anonymous.StatusCode); }
        using var cross=await f.SendAsync(HttpMethod.Get,$"/api/mistakes/{id}",token:f.Token("user",sub:Guid.NewGuid().ToString()));Assert.Equal(HttpStatusCode.Forbidden,cross.StatusCode);
        using var jobRead=await f.SendAsync(HttpMethod.Post,"/api/mistakes/reanalyze/jobs",new{reviewerId=f.Actor,jobIds=new[]{jobId}});Assert.Equal(HttpStatusCode.Unauthorized,jobRead.StatusCode);
        using var jobCross=await f.SendAsync(HttpMethod.Post,"/api/mistakes/reanalyze/jobs",new{reviewerId=Guid.NewGuid(),jobIds=new[]{jobId}},f.Token("teacher"));Assert.Equal(HttpStatusCode.Forbidden,jobCross.StatusCode);
        var path=await f.ScalarAsync<string>("SELECT source_path FROM legacy_return_object LIMIT 1");
        using var originalDenied=await f.SendAsync(HttpMethod.Post,"/api/mistakes/presigned-url",new{objectPath=path});Assert.Equal(HttpStatusCode.Unauthorized,originalDenied.StatusCode);
        using var originalCross=await f.SendAsync(HttpMethod.Post,"/api/mistakes/presigned-url",new{objectPath=path},f.Token("user",sub:Guid.NewGuid().ToString()));Assert.Equal(HttpStatusCode.Forbidden,originalCross.StatusCode);
        using var originalOwned=await f.SendAsync(HttpMethod.Post,"/api/mistakes/presigned-url",new{objectPath=path},f.Token("user"));Assert.Equal(HttpStatusCode.OK,originalOwned.StatusCode);
        foreach(var arbitrary in new[]{path.ToUpperInvariant(),"uploads/mistake-returns/arbitrary/original.jpg","mistakes/source-targets/arbitrary"})
        {using var image=await f.SendAsync(HttpMethod.Post,"/api/mistakes/presigned-url",new{objectPath=arbitrary},f.Token());Assert.True(image.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Forbidden or HttpStatusCode.NotFound);}
        using var unknownImage=await f.SendAsync(HttpMethod.Post,"/api/mistakes/presigned-url",new{objectPath=unknown.ObjectKey},f.Token());Assert.Equal(HttpStatusCode.Forbidden,unknownImage.StatusCode);
        var upload=await f.ScalarAsync<string>("SELECT source_upload_id FROM mistake_item LIMIT 1");
        foreach(var route in new[]{"/api/mistakes?subject=1&grade=7&reviewStatus=0&page=1&size=20",$"/api/mistakes/by-upload/{upload}"})
        {using var denied=await f.SendAsync(HttpMethod.Get,route);Assert.Equal(HttpStatusCode.Unauthorized,denied.StatusCode);}
        using var pending=await f.SendAsync(HttpMethod.Post,$"/api/mistakes/{id}/review",body,f.Token("teacher"));Assert.Equal(HttpStatusCode.ServiceUnavailable,pending.StatusCode);
        foreach(var call in new[]{(HttpMethod.Post,$"/api/mistakes/{id}/review",(object)new{reviewStatus=2,reviewerId=f.Actor}),(HttpMethod.Delete,$"/api/mistakes/{id}",(object)new{}),(HttpMethod.Post,$"/api/mistakes/{id}/reanalyze",(object)new{reviewerId=f.Actor,studentId=f.Student.ToString()})})
        {using var conflict=await f.SendAsync(call.Item1,call.Item2,call.Item3,f.Token());Assert.Equal(HttpStatusCode.Conflict,conflict.StatusCode);}
        using var metadata=await f.SendAsync(HttpMethod.Put,$"/api/mistakes/{id}",new{grade=8},f.Token());Assert.Equal(HttpStatusCode.Conflict,metadata.StatusCode);
        foreach(var suffix in new[]{"practices","process-logs"})
        {using var write=await f.SendAsync(HttpMethod.Post,$"/api/mistakes/{id}/{suffix}",new{studentId=f.Student.ToString(),action=1},f.Token("user"));Assert.Equal(HttpStatusCode.Conflict,write.StatusCode);}
        Assert.Equal(before,await FactsAsync(f));
        var other=await ReadyAsync(f);using var confirmed=await f.SendAsync(HttpMethod.Post,$"/api/mistakes/{other}/review",new{reviewStatus=2,reviewerId=f.Actor},f.Token());Assert.Equal(HttpStatusCode.OK,confirmed.StatusCode);
        await using(var db=f.Context())Assert.Equal(2,(await db.MistakeItems.SingleAsync(i=>i.Id==other)).ReviewStatus);
        // Only the independent item changed; the original journal aggregate is still immutable.
        var after=await new LegacyReturnJournal(f.DatabaseOptions).GetAsync(id);Assert.Equal(op.LeaseUntil,after!.LeaseUntil);Assert.Equal(op.Fence,after.Fence);Assert.Equal(op.Phase,after.Phase);Assert.Empty(f.SideEffects);
        var adapter=new DisabledLegacyReturnService(f.DatabaseOptions);Assert.Empty(await adapter.PendingAsync());
        var afterOther=await FactsAsync(f);await Assert.ThrowsAsync<SourceIntakeException>(()=>adapter.ResumeAsync(id));Assert.Equal(afterOther,await FactsAsync(f));
    }

    [Theory]
    [InlineData("Capturing")][InlineData("Prepared")][InlineData("Sending")][InlineData("Completed")][InlineData("Conflict")]
    public async Task EveryPhaseStatusAndCanonicalReplayAreReadOnlyAsync(string phase)
    {
        await using var f=await SourceIntakeFixture.CreateAsync(sourceStrict:true);var id=await ReadyAsync(f);
        var op=await SeedJournalAsync(f,id,phase);await f.StartAsync(false,false);var before=await FactsAsync(f);
        var reads=f.Reads.Count;var posts=f.Source.Requests.Count;
        using var anonymous=await f.SendAsync(HttpMethod.Get,$"/api/mistakes/returns/{id}");Assert.Equal(HttpStatusCode.Unauthorized,anonymous.StatusCode);
        using var staff=await f.SendAsync(HttpMethod.Get,$"/api/mistakes/returns/{id}",token:f.Token("teacher"));Assert.Equal(HttpStatusCode.Forbidden,staff.StatusCode);
        using var status=await f.SendAsync(HttpMethod.Get,$"/api/mistakes/returns/{id}",token:f.Token());Assert.Equal(HttpStatusCode.OK,status.StatusCode);
        using var json=JsonDocument.Parse(await status.Content.ReadAsStringAsync());var data=json.RootElement;
        Assert.Equal(new[]{"completedAt","confirmedRecordId","errorKind","itemId","operationId","state"},data.EnumerateObject().Select(p=>p.Name).OrderBy(n=>n));Assert.Equal(phase,data.GetProperty("state").GetString());
        using var response=await f.SendAsync(HttpMethod.Post,$"/api/mistakes/{id}/review",new{reviewStatus=3,reviewerId=f.Actor,returnReason="Reason",grade=8,subject=2},f.Token("teacher"));
        Assert.Equal(phase=="Completed" ? HttpStatusCode.OK : phase=="Conflict" ? HttpStatusCode.Conflict : HttpStatusCode.ServiceUnavailable,response.StatusCode);
        var adapter=new DisabledLegacyReturnService(f.DatabaseOptions);
        foreach(var request in new[]{(Guid.NewGuid().ToString(),"Reason",(string?)null,8,2),(f.Actor.ToString(),"Other",(string?)null,8,2),(f.Actor.ToString(),"Reason",(string?)"",8,2),(f.Actor.ToString(),"Reason",(string?)null,9,2),(f.Actor.ToString(),"Reason",(string?)null,8,3)})
        {var conflict=await Assert.ThrowsAsync<SourceIntakeException>(()=>adapter.ReturnAsync(id,request.Item1,request.Item2,request.Item3,request.Item4,request.Item5));Assert.Equal(409,conflict.StatusCode);}
        if(phase=="Completed")
        {
            await using var db=f.Context();var repo=new MistakeItemRepository(db);
            Assert.Empty((await repo.GetListAsync(f.Student.ToString(),0,0,0,1,20)).Items);
            Assert.Single((await repo.GetListAsync(f.Student.ToString(),0,0,3,1,20)).Items);Assert.NotNull(await repo.GetByIdAsync(id));
            Assert.Equal(0,(await repo.GetPendingReviewUploadsAsync(1,20)).TotalCount);
            Assert.True((await adapter.ReturnAsync(id,f.Actor.ToString(),"Reason",null,-1,99)).Success);
        }
        Assert.Equal(before,await FactsAsync(f));Assert.Equal(reads,f.Reads.Count);Assert.Equal(posts,f.Source.Requests.Count);Assert.Empty(f.SideEffects);
    }

    [Fact]
    public async Task RealAdminStatusDatabaseFaultIs503AndMissingOperationIs404Async()
    {
        await using var f=await SourceIntakeFixture.CreateAsync();var id=await ReadyAsync(f);await f.StartAsync();
        using var missing=await f.SendAsync(HttpMethod.Get,$"/api/mistakes/returns/{id}",token:f.Token());Assert.Equal(HttpStatusCode.NotFound,missing.StatusCode);
        await f.SqlAsync("ALTER TABLE legacy_return RENAME TO unavailable_legacy_return");
        try {using var unavailable=await f.SendAsync(HttpMethod.Get,$"/api/mistakes/returns/{id}",token:f.Token());Assert.Equal(HttpStatusCode.ServiceUnavailable,unavailable.StatusCode);}
        finally {await f.SqlAsync("ALTER TABLE unavailable_legacy_return RENAME TO legacy_return");}
    }
}
