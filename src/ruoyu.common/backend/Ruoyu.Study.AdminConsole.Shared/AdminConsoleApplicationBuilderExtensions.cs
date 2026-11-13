using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Ruoyu.Study.AdminConsole;

public static class AdminConsoleApplicationBuilderExtensions
{
    /// <summary>
    /// The console API's request boundary. Call it before <c>UseAuthentication</c>.
    /// <list type="bullet">
    /// <item>Console routes are those under <see cref="AdminConsolePortal.ApiPrefix"/> (<c>/api/console</c>, after the Portal's <c>PathBase</c>).</item>
    /// <item>A console request whose last <c>X-Forwarded-Proto</c>
    /// value is <c>https</c> is treated as HTTPS (only the scheme; addresses and host are untouched).</item>
    /// <item>Every console response is <c>no-store</c>, failures included.</item>
    /// <item>Only clients in <c>AdminConsole:AllowedNetworks</c> may reach console routes,
    /// including hosted login. Empty or invalid configuration fails closed.</item>
    /// <item>A write (anything but GET, HEAD, OPTIONS, TRACE) to a console API route that carries the
    /// console session cookie must present the token from <c>GET /api/console/auth/csrf</c>;
    /// otherwise it answers one fixed 403 <c>csrf_invalid</c> and the controller never runs. The
    /// logout endpoint separately enforces antiforgery before removing a session.</item>
    /// </list>
    /// </summary>
    public static IApplicationBuilder UseAdminConsole(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var portal = context.RequestServices.GetRequiredService<AdminConsolePortal>();
        if (!context.Request.Path.StartsWithSegments(portal.ApiPrefix))
        {
            await next(context);
            return;
        }
        // The Portal API runs behind its Web nginx over plain HTTP. Console cookies are
        // Secure for an https console, and antiforgery refuses to run on a request it believes
        // is plain HTTP, so console routes take the scheme from the proxy's X-Forwarded-Proto.
        // This rewrites only the scheme. The network gate reads addresses separately without
        // changing Connection.RemoteIpAddress or the host.
        if (string.Equals(LastValue(context.Request.Headers["X-Forwarded-Proto"]), "https", StringComparison.OrdinalIgnoreCase))
        {
            context.Request.Scheme = "https";
        }
        context.Response.OnStarting(() =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return Task.CompletedTask;
        });
        if (!await context.RequestServices.GetRequiredService<AdminConsoleNetworkGate>().EnforceAsync(context))
            return;
        if (!context.Request.Path.StartsWithSegments(portal.AuthPrefix)
            && IsUnsafe(context.Request.Method)
            && !context.Request.Headers.ContainsKey("Authorization")
            && context.Request.Cookies.ContainsKey(portal.SessionCookieName))
        {
            var antiforgery = context.RequestServices.GetRequiredService<IAntiforgery>();
            if (!await AdminConsoleAuthEndpoints.ValidateCsrfAsync(context, antiforgery))
            {
                await AdminConsoleResponses.WriteAsync(context.Response, StatusCodes.Status403Forbidden, "csrf_invalid", context.RequestAborted);
                return;
            }
        }
        await next(context);
    });

    /// <summary>
    /// Maps the console's hosted-login endpoints under the Portal's <see cref="AdminConsolePortal.AuthPrefix"/>.
    /// The anonymous group supplies its own network gate. The OIDC handler checks the same gate
    /// before processing its callbacks, which can run before the mapped endpoints.
    /// </summary>
    public static IEndpointConventionBuilder MapAdminConsoleAuth(this IEndpointRouteBuilder endpoints)
    {
        var portal = endpoints.ServiceProvider.GetRequiredService<AdminConsolePortal>();
        var mapped = endpoints.MapGroup(portal.AuthPrefix).AllowAnonymous();
        AdminConsoleAuthEndpoints.Map(mapped);
        ((IEndpointConventionBuilder)mapped).Add(builder =>
        {
            var next = builder.RequestDelegate ?? throw new InvalidOperationException("Console auth endpoint has no request delegate.");
            builder.RequestDelegate = async context =>
            {
                if (await AdminConsoleAuthEndpoints.EnforceAsync(context, context.RequestServices.GetRequiredService<AdminConsoleNetworkGate>()))
                    await next(context);
            };
        });
        return mapped;
    }

    private static string? LastValue(Microsoft.Extensions.Primitives.StringValues values)
    {
        var last = values.Count == 0 ? null : values[values.Count - 1];
        return last?.Split(',').Last().Trim();
    }

    private static bool IsUnsafe(string method) =>
        !(HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method));
}
