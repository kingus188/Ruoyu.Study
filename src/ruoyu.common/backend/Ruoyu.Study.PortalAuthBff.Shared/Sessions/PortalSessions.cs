using System.Net.Http.Headers;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions;

public static class PortalSessions
{
    public static IServiceCollection AddPortalSessions(this IServiceCollection services, IConfiguration config)
    {
        if (config.GetValue<bool>("PortalSession:Enabled"))
        {
            services.AddSingleton<PortalSessionStore>();
            services.AddSingleton<PortalSessionManager>();
            services.AddHostedService<PortalRevocationWorker>();
        }
        return services;
    }

    public static async Task<bool> IsGrantActiveAsync(HttpContext context, Guid session, string authorization)
    {
        var store = context.RequestServices.GetService<PortalSessionStore>();
        if (store == null || !AuthenticationHeaderValue.TryParse(authorization, out var header)
            || header.Parameter is not { } token) return false;
        return await store.IdentifyAsync(token, context.RequestAborted) == session;
    }

    public static IApplicationBuilder UsePortalSessions(this IApplicationBuilder app)
    {
        var store = app.ApplicationServices.GetService<PortalSessionStore>();
        if (store == null) return app;
        return app.Use(async (HttpContext ctx, RequestDelegate next) =>
        {
            try
            {
                var req = ctx.Request;
                if (AuthenticationHeaderValue.TryParse(req.Headers.Authorization, out var header)
                    && header.Scheme.Equals("Bearer",StringComparison.OrdinalIgnoreCase)
                    && header.Parameter is { } value && await store.IdentifyAsync(value,ctx.RequestAborted) is { } id)
                {
                    if (id == Guid.Empty)
                    {
                        ctx.Response.StatusCode = 401;
                        return;
                    }
                    ctx.Items[typeof(PortalSessionManager)] = id;
                }
                await next(ctx);
            }
            catch (Exception ex) when (!ctx.Response.HasStarted && !ctx.RequestAborted.IsCancellationRequested
                && (ex is NpgsqlException || ((ctx.Request.Headers.ContainsKey(PortalSessionManager.Header)
                    || ctx.Request.Path.StartsWithSegments("/api/agent-questions/contexts"))
                    && ex is TimeoutException or OperationCanceledException or InvalidDataException or HttpRequestException)))
            {
                ctx.Response.StatusCode = 503;
                ctx.Response.Headers.CacheControl = "no-store";
            }
        });
    }

    public static async Task<bool> SaveAsync(HttpContext? ctx, IdentityTokenResponse response, bool handoff, CancellationToken ct)
    {
        if (ctx?.Request.Headers[PortalSessionManager.Header].Count != 1) return false;
        var manager = ctx.RequestServices.GetService<PortalSessionManager>();
        return manager != null && await manager.SaveAsync(ctx,response,handoff,ct);
    }

    public static Task<IdentityTokenResponse?> SwitchAsync(HttpContext ctx, IIdentityTokenExchange exchange,
        string refresh, string role, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(refresh) && ctx.Request.Headers.ContainsKey(PortalSessionManager.Header))
            return Task.FromResult<IdentityTokenResponse?>(null);
        if (!string.IsNullOrWhiteSpace(refresh))
            return PortalSwitchGrant.ExchangeAsync(exchange,ctx.User,refresh,role,ct);
        var manager = ctx.RequestServices.GetService<PortalSessionManager>();
        var account = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? ctx.User.FindFirstValue("sub");
        return manager != null && account != null ? manager.SwitchAsync(ctx,account,role,ct)
            : Task.FromResult<IdentityTokenResponse?>(null);
    }
}
