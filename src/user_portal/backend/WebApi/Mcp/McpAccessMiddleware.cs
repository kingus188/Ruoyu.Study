using System.Net.Http.Headers;
using Microsoft.AspNetCore.Http.Features;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using WebApi.Services;

namespace WebApi.Mcp;

internal sealed class McpAccessMiddleware(RequestDelegate next)
{
    internal sealed class Required;
    internal const string ClientName = "EmendaMcp";

    public async Task InvokeAsync(HttpContext context, EmendaServiceOptions emenda, IHttpClientFactory clients,
        McpGrants grants, IConfiguration config)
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
            || await grants.FindAsync(key, context.RequestAborted) is not { } grant)
        {
            Challenge(context.Response);
            return;
        }
        request.Headers.Remove("Authorization");
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
            limit.MaxRequestBodySize = Math.Min(limit.MaxRequestBodySize ?? long.MaxValue, 65536);

        var ct = context.RequestAborted;
        var membership = await TeacherMembership.ReadMcpAsync(clients, grant.Owner, grant.Phone,
            config["MistakeService:ApiKey"], ct);
        if (membership == null || (!config.GetValue<bool>("Mcp:ProviderDiscovery") && (!emenda.Enabled || !emenda.CanUpload)))
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }
        var students = context.RequestServices.GetRequiredService<IStudentInfoFetcher>();
        if (!(await students.FetchAsync(grant.Owner, ct)).Any(student => student.Id == grant.StudentId))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        if (await grants.FindAsync(key, context.RequestAborted) == null)
        {
            Challenge(context.Response);
            return;
        }
        context.Features.Set(grant);
        context.Features.Set(new ProviderAccess(grant, membership, context.TraceIdentifier,
            async token => (await grants.FindAsync(key, token))?.Id == grant.Id));
        await next(context);
    }

    private static void Challenge(HttpResponse response)
    {
        response.Headers.WWWAuthenticate = "Bearer";
        response.StatusCode = StatusCodes.Status401Unauthorized;
    }
}
