using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Ruoyu.Study.Student.Domain.Repositories;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Service;

public static class SourceSnapshotHttpEndpoints
{
    private const string Route = "/api/integrations/mistake/uploads/{recordId:guid}/snapshots/{expectedRevision:guid}";
    public static IEndpointRouteBuilder MapSourceSnapshotHttpEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPut(Route, AcquireAsync).RequireMistakeScope(app.ServiceProvider, "uploads.snapshot", always: true);
        app.MapGet(Route, GetAsync).RequireMistakeScope(app.ServiceProvider, "uploads.snapshot", always: true);
        return app;
    }

    private static async Task<IResult> AcquireAsync(Guid recordId, Guid expectedRevision, MistakeIntegrationTrust trust,
        IUploadSourceSnapshotRepository snapshots, CancellationToken cancellationToken)
    {
        if (recordId == Guid.Empty || expectedRevision == Guid.Empty) return Error("invalid_condition", 400);
        if (!trust.SourceSnapshotsEnabled) return Error("acquisition_disabled", 503);
        try
        {
            var (snapshot, created) = await snapshots.AcquireAsync(recordId, expectedRevision, trust.Subject, cancellationToken);
            return Results.Json(snapshot, statusCode: created ? 201 : 200);
        }
        catch (SourceSnapshotException error) { return Error(error.ErrorKind, error.StatusCode); }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception) { return Error("source_dependency_unavailable", 503); }
    }

    private static async Task<IResult> GetAsync(Guid recordId, Guid expectedRevision,
        IUploadSourceSnapshotRepository snapshots, CancellationToken cancellationToken)
    {
        if (recordId == Guid.Empty || expectedRevision == Guid.Empty) return Error("invalid_condition", 400);
        try
        {
            var snapshot = await snapshots.GetAsync(recordId, expectedRevision, cancellationToken);
            return snapshot is null ? Error("snapshot_not_found", 404) : Results.Json(snapshot);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception) { return Error("source_dependency_unavailable", 503); }
    }

    private static IResult Error(string errorKind, int status) =>
        Results.Json(new { success = false, errorKind }, statusCode: status);
}
