using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ruoyu.Study.Common.StorageReferences;

public static class StorageReferenceEndpoints
{
    public const string Scheme = "StorageReferenceService";
    public static IServiceCollection AddStorageReferences(this IServiceCollection services,
        IConfiguration configuration, string connectionString, string provider)
    {
        var trust = StorageReferenceTrust.Read(configuration);
        var source = new StorageReferenceSource(provider);
        services.AddSingleton(trust);
        services.AddSingleton(new StorageReferenceStore(connectionString, source));
        services.AddAuthentication().AddScheme<AuthenticationSchemeOptions, StorageReferenceAuthenticationHandler>(Scheme, _ => { });
        services.AddAuthorization(options => options.AddPolicy(Scheme, policy =>
        {
            policy.AddAuthenticationSchemes(Scheme);
            policy.RequireAuthenticatedUser();
            policy.RequireAssertion(context => context.User.FindAll("scope")
                .SelectMany(claim => claim.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Contains("storage.references", StringComparer.Ordinal));
        }));
        return services;
    }

    public static IEndpointRouteBuilder MapStorageReferences(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost(StorageReferenceContract.Route, CaptureAsync).RequireAuthorization(Scheme);
        endpoints.MapGet(StorageReferenceContract.Route + "/{snapshotId}/pages/{index}", PageAsync).RequireAuthorization(Scheme);
        return endpoints;
    }

    private static async Task<IResult> CaptureAsync(HttpContext http, StorageReferenceTrust trust,
        StorageReferenceStore store, ILogger<StorageReferenceStore> logger, CancellationToken token)
    {
        if (http.Request.QueryString.HasValue || http.Request.Path.Value != StorageReferenceContract.Route ||
            http.Request.ContentLength is > 0 || http.Request.Headers.ContainsKey("Transfer-Encoding"))
            return Error("invalid_request", 400);
        if (!trust.Enabled) return Error("references_disabled", 503);
        try { return Results.Json(await store.CaptureAsync(trust.Subject, token), statusCode: 201); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception error)
        {
            logger.LogWarning("Storage reference capture failed ({ErrorType}).", error.GetType().Name);
            return Error("references_unavailable", 503);
        }
    }

    private static async Task<IResult> PageAsync(string snapshotId, string index, HttpContext http,
        StorageReferenceTrust trust, StorageReferenceStore store, ILogger<StorageReferenceStore> logger, CancellationToken token)
    {
        if (http.Request.QueryString.HasValue || !Guid.TryParseExact(snapshotId, "D", out var id) ||
            snapshotId != id.ToString("D") || id == Guid.Empty ||
            !int.TryParse(index, NumberStyles.None, CultureInfo.InvariantCulture, out var page) ||
            index != page.ToString(CultureInfo.InvariantCulture) ||
            http.Request.Path.Value != $"{StorageReferenceContract.Route}/{snapshotId}/pages/{index}")
            return Error("invalid_request", 400);
        if (!trust.Enabled) return Error("references_disabled", 503);
        try { return Results.Json(await store.GetPageAsync(id, page, trust.Subject, token)); }
        catch (StorageReferenceException error) { return Error(error.ErrorKind, error.StatusCode); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
        catch (Exception error)
        {
            logger.LogWarning("Storage reference page failed ({ErrorType}).", error.GetType().Name);
            return Error("references_unavailable", 503);
        }
    }

    private static IResult Error(string errorKind, int status) =>
        Results.Json(new { success = false, errorKind }, statusCode: status);
}
