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

    public async Task InvokeAsync(HttpContext context, McpToolCatalog catalog, IHttpClientFactory clients,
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
        if (membership == null || (!config.GetValue<bool>("Mcp:ProviderDiscovery") && !grant.Tools.Any(catalog.Available)))
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            return;
        }
        var students = context.RequestServices.GetRequiredService<IStudentInfoFetcher>();
        var learner = (await students.FetchAsync(grant.Owner, ct)).FirstOrDefault(student => student.Id == grant.StudentId);
        if (learner == null)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }
        if (await grants.FindAsync(key, context.RequestAborted) == null)
        {
            Challenge(context.Response);
            return;
        }
        context.Features.Set(learner);
        context.Features.Set(grant);
        async Task<bool> Active(CancellationToken token)
        {
            var current = await grants.FindAsync(key, token);
            return current?.Id == grant.Id && current.Owner == grant.Owner && current.StudentId == grant.StudentId &&
                current.Tools.SequenceEqual(grant.Tools);
        }
        var access = new ProviderAccess(grant, membership, context.TraceIdentifier, Active);
        if (ExamOperations.Enabled(config) && ExamOperations.Eligible(membership, grant.Owner) &&
            grant.Tools.Any(name => ExamOperations.Find(name) != null))
        {
            access = access with
            {
                Exams = context.RequestServices.GetRequiredService<IEmendaHttpClient>(),
                RecheckExamAsync = async (subject, token) =>
                {
                    if (!ExamOperations.Enabled(config) || !await Active(token) ||
                        !(await students.FetchStrictAsync(grant.Owner, token)).Any(s => s.Id == grant.StudentId)) return false;
                    var staff = await TeacherMembership.ReadMcpAsync(clients, grant.Owner, grant.Phone,
                        config["MistakeService:ApiKey"], token);
                    return staff is { IsTeacher: true } && staff.Subjects.Contains(subject) && await Active(token);
                }
            };
        }
        context.Features.Set(access);
        await next(context);
    }

    private static void Challenge(HttpResponse response)
    {
        response.Headers.WWWAuthenticate = "Bearer";
        response.StatusCode = StatusCodes.Status401Unauthorized;
    }
}
