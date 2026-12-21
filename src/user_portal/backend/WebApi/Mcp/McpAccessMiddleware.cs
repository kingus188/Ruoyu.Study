using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http.Features;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using WebApi.Services;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions;

namespace WebApi.Mcp;

internal sealed class McpAccessMiddleware(RequestDelegate next)
{
    internal sealed class Required;
    internal const string ClientName = "EmendaMcp";

    public async Task InvokeAsync(HttpContext context, EmendaServiceOptions emenda, IHttpClientFactory clients,
        McpGrants grants)
    {
        var request = context.Request;
        if (context.GetEndpoint()?.Metadata.GetMetadata<Required>() is null)
        {
            if (request.Path.StartsWithSegments("/api/mcp")) context.Response.Headers.CacheControl = "no-store";
            await next(context);
            return;
        }

        context.Response.Headers.CacheControl = "no-store";
        if (request.Headers.ContainsKey("Origin"))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        var headers = request.Headers.Authorization;
        if (headers.Count != 1 || !AuthenticationHeaderValue.TryParse(headers[0], out var auth)
            || !auth.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)
            || auth.Parameter is not { Length: 69 } key || !key.StartsWith("rmcp_", StringComparison.Ordinal)
            || grants.Find(key) is not { } grant)
        {
            Challenge(context.Response);
            return;
        }
        request.Headers.Remove("Authorization");
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
            limit.MaxRequestBodySize = Math.Min(limit.MaxRequestBodySize ?? long.MaxValue, 65536);

        var ct = context.RequestAborted;
        if (grant.SessionId is { } session && !await PortalSessions.IsGrantActiveAsync(context, session, grant.Authorization))
        {
            grants.Revoke(grant.Owner, grant.Id);
            Challenge(context.Response);
            return;
        }
        var membership = await TeacherMembership.ReadAsync(clients, grant.Owner, grant.Phone, grant.Authorization, ct);
        if (!emenda.Enabled || !emenda.CanUpload || membership == null)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }
        var students = context.RequestServices.GetRequiredService<IStudentInfoFetcher>();
        if (membership.IsTeacher && !membership.StudentPortalEnabled ||
            !(await students.FetchAsync(grant.Owner, ct)).Any(student => student.Id == grant.StudentId))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        if (grants.Find(key) == null)
        {
            Challenge(context.Response);
            return;
        }
        context.Features.Set(grant);
        await next(context);
    }

    private static void Challenge(HttpResponse response)
    {
        response.Headers.WWWAuthenticate = "Bearer";
        response.StatusCode = StatusCodes.Status401Unauthorized;
    }
}
