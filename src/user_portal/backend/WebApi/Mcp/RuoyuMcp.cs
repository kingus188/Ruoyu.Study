using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace WebApi.Mcp;

internal static class RuoyuMcp
{
    internal static void UseMcpDiagnostics(this WebApplication app)
    {
        var logger = app.Services.GetRequiredService<ILogger<McpAccessMiddleware>>();
        app.Use(async (context, next) =>
        {
            var stage = context.Request.Path.Value?.TrimEnd('/').ToLowerInvariant() switch
            {
                "/api/mcp/device" => "device",
                "/api/mcp/approve" => "approve",
                "/api/mcp/token" => "token",
                "/mcp" => "transport",
                _ => null
            };
            if (stage != null)
            {
                context.Response.OnCompleted(() =>
                {
                    logger.LogInformation("Ruoyu MCP {Stage} HTTP {Status} OriginPresent={OriginPresent}",
                        context.Items[typeof(RuoyuMcp)] ?? stage, context.Response.StatusCode,
                        context.Request.Headers.ContainsKey("Origin"));
                    return Task.CompletedTask;
                });
            }
            await next(context);
        });
    }

    internal static void AddRuoyuMcp(this IServiceCollection services)
    {
        services.AddSingleton<McpGrants>();
        services.AddSingleton<SkillDirectory>();
        services.AddSingleton(new SkillPackage.Policy("emenda", "emenda-mistake-summary", "1.0.0",
            "a6dc4e599447a9216c0606f62933b0b8648319f86499fa1716125c3083cb4c13", ["mistake_summary"]));
        services.AddSingleton<ProviderRouter>(sp =>
        {
            var providers = sp.GetServices<IReadProvider>().ToList();
            var options = sp.GetRequiredService<EmendaServiceOptions>();
            if (options.Enabled && options.CanUpload)
                providers.Add(ActivatorUtilities.CreateInstance<EmendaReadProvider>(sp));
            return new ProviderRouter(providers, sp.GetRequiredService<TimeProvider>(), sp.GetRequiredService<ILogger<ProviderRouter>>());
        });
        services.AddHttpClient(McpAccessMiddleware.ClientName)
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                ConnectTimeout = TimeSpan.FromSeconds(10)
            });
        services.AddMcpServer(options => options.ServerInfo = new Implementation
            { Name = "ruoyu", Version = "1.0.0" })
            .WithHttpTransport(options => options.Stateless = true)
            .WithTools<EmendaTools>()
            .WithMessageFilters(filters => filters.AddIncomingFilter(next => (context, ct) =>
            {
                if (context.JsonRpcMessage is JsonRpcRequest { Method: "initialize" or "tools/list" } request)
                {
                    var http = context.Services?.GetRequiredService<IHttpContextAccessor>().HttpContext;
                    if (http != null) http.Items[typeof(RuoyuMcp)] = request.Method;
                }
                return next(context, ct);
            }))
            .WithRequestFilters(filters =>
            {
                filters.AddListToolsFilter(next => async (context, ct) =>
                {
                    var http = context.Services?.GetRequiredService<IHttpContextAccessor>().HttpContext;
                    var grant = http?.Features.Get<McpGrants.Grant>();
                    var result = await next(context, ct);
                    if (Router(http) is { } router)
                    {
                        var visible = await router.ListAsync(Access(http), result.Tools, context.Params?.Cursor, ct);
                        if (Skills(http) is { } skills &&
                            (await skills.AvailableAsync(Access(http), visible.Tools, ct)).Length > 0)
                            foreach (var tool in SkillDirectory.Fallback) visible.Tools.Add(tool);
                        return visible;
                    }
                    return new ListToolsResult { Tools = result.Tools.Where(t => grant?.Tools.Contains(t.Name) == true).ToList() };
                });
                filters.AddCallToolFilter(next => async (context, ct) =>
                {
                    var http = context.Services?.GetRequiredService<IHttpContextAccessor>().HttpContext;
                    if (Router(http) is { } router && context.Params is { } request)
                    {
                        if (Skills(http) is { } skills)
                            return SkillDirectory.Fallback.Any(t => t.Name == request.Name)
                                ? await skills.FallbackAsync(Access(http), request, ct)
                                : await skills.InvokeAsync(Access(http), request, ct);
                        return await router.InvokeAsync(Access(http), request, ct);
                    }
                    return await next(context, ct);
                });
            });
    }

    private static ProviderRouter? Router(HttpContext? http) =>
        http?.RequestServices.GetRequiredService<IConfiguration>().GetValue<bool>("Mcp:ProviderDiscovery") == true
            ? http.RequestServices.GetRequiredService<ProviderRouter>() : null;

    private static ProviderAccess Access(HttpContext? http) =>
        http?.Features.Get<ProviderAccess>() ?? throw new ModelContextProtocol.McpException("Access denied.");

    private static SkillDirectory? Skills(HttpContext? http) =>
        http?.RequestServices.GetRequiredService<IConfiguration>().GetValue<bool>("Mcp:Skills") == true
            ? http.RequestServices.GetRequiredService<SkillDirectory>() : null;
}
