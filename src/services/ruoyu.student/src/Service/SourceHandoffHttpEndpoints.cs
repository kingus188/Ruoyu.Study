using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Ruoyu.Study.Student.Domain.Models;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;
namespace Ruoyu.Study.Student.Service;

public static class SourceHandoffHttpEndpoints
{
    private const string Route="/api/integrations/mistake/uploads/{recordId:guid}/snapshots/{expectedRevision:guid}/handoff";
    public static IEndpointRouteBuilder MapSourceHandoffHttpEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPut(Route,ConsumeAsync).RequireMistakeScope(app.ServiceProvider,"uploads.handoff",always:true);
        app.MapGet(Route,GetAsync).RequireMistakeScope(app.ServiceProvider,"uploads.handoff",always:true); return app;
    }
    private static IResult Error(string kind,int status)=>Results.Json(new {success=false,errorKind=kind},statusCode:status);
    private static async Task<IResult> ConsumeAsync(Guid recordId,Guid expectedRevision,SourceHandoffRequest request,
        MistakeIntegrationTrust trust,ISourceHandoffRepository handoffs,CancellationToken ct)
    {
        if(recordId==Guid.Empty || expectedRevision==Guid.Empty)return Error("invalid_condition",400);
        try {var (receipt,created)=await handoffs.ConsumeAsync(recordId,expectedRevision,request,trust.SourceHandoffsEnabled,ct);return Results.Json(receipt,statusCode:created ? 201 : 200);}
        catch(SourceSnapshotException e){return Error(e.ErrorKind,e.StatusCode);}
        catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}
        catch(Exception){return Error("handoff_receipt_unavailable",503);}
    }
    private static async Task<IResult> GetAsync(Guid recordId,Guid expectedRevision,ISourceHandoffRepository handoffs,CancellationToken ct)
    {
        if(recordId==Guid.Empty || expectedRevision==Guid.Empty)return Error("invalid_condition",400);
        try {var receipt=await handoffs.GetAsync(recordId,expectedRevision,ct);return receipt is null ? Error("handoff_receipt_not_found",404) : Results.Json(receipt);}
        catch(OperationCanceledException) when(ct.IsCancellationRequested){throw;}
        catch(Exception){return Error("handoff_receipt_unavailable",503);}
    }
}
