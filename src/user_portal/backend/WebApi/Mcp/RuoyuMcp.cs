using Microsoft.AspNetCore.Http.Features;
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
        services.AddSingleton<McpToolCatalog>();
        services.AddScoped<PortalQuery>();
        services.AddSingleton<SkillDirectory>();
        services.AddSingleton(new SkillPackage.Policy("emenda", "emenda-mistake-summary", "1.0.0",
            "a6dc4e599447a9216c0606f62933b0b8648319f86499fa1716125c3083cb4c13", ["mistake_summary"]));
        services.AddSingleton(new SkillPackage.Policy("emenda", "emenda-exam-analysis", "1.0.0",
            "71aa8c672718e626e7bcd85486e6e361604a97417cebc307ffe8d736cb455a4f", ["emenda_get_exam_analysis_context", "emenda_get_exam_page"],
            ExamOperations.Names));
        services.AddSingleton(new SkillPackage.Policy("emenda", "emenda-exam-grading", "1.0.0",
            "8f5f0bc3d51c75a38c3a7fe970afcb276a1fd6a8b79a4627abbc350eb3cd0702", ["emenda_get_exam"], ["emenda_save_exam_score"]));
        services.AddSingleton(new SkillPackage.Policy("emenda", "emenda-exam-annotation", "1.0.0",
            "2d3bd9a9a030e95b7106bbae8eca73913cef49dde66cdc6ffa712210aeeb6a6e", ["emenda_get_exam_annotations", "emenda_preview_exam_annotations"], ["emenda_save_exam_annotations"]));
        services.AddSingleton(new SkillPackage.Policy("emenda", "emenda-mistake-analysis", "1.0.0",
            "3b580a8b615bcb472ffcbad41a24b880fec62b230ffd5b6f1a90377d2645b472", ["emenda_get_exam_page"], ["emenda_submit_exam_mistakes", "emenda_list_exam_mistakes"]));
        services.AddSingleton(new SkillPackage.Policy("emenda", "emenda-mistake-review", "1.0.0",
            "d19d0c44e4bdc1410ae3231d37fa1ff7100d5aede1a18ff8a42463cc87850024", ["emenda_get_exam_review"],
            ["emenda_review_exam_mistake", "emenda_confirm_exam_mistakes"]));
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
            .WithTools(McpToolCatalog.Types)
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
                    var access = Access(http);
                    var scope = http!.Features.GetRequiredFeature<McpStudentScope>();
                    var catalog = http.RequestServices.GetRequiredService<McpToolCatalog>();
                    bool Allowed(Tool tool) => access.Grant.Tools.Contains(tool.Name) && catalog.Available(tool.Name);
                    var result = await next(context, ct);
                    if (Router(http) is { } router)
                    {
                        var visible = await router.ListAsync(Access(http), result.Tools, context.Params?.Cursor, ct);
                        if (Skills(http) is { } skills &&
                            (await skills.AvailableAsync(Access(http), visible.Tools, ct)).Length > 0)
                            foreach (var tool in SkillDirectory.Fallback) visible.Tools.Add(tool);
                        foreach (var tool in result.Tools.Where(t => McpToolCatalog.IsPortalQuery(t.Name) && Allowed(t)))
                            visible.Tools.Add(tool);
                        ProviderRouter.Observe(ProviderRouter.ClientPath.GatewayList);
                        return scope.Describe(visible);
                    }
                    ProviderRouter.Observe(ProviderRouter.ClientPath.LegacyList);
                    return scope.Describe(new ListToolsResult { Tools = result.Tools.Where(Allowed).ToList() });
                });
                filters.AddCallToolFilter(next => async (context, ct) =>
                {
                    var http = context.Services?.GetRequiredService<IHttpContextAccessor>().HttpContext;
                    if (http == null || context.Params is not { } call) return Denied();
                    if (http.Features.GetRequiredFeature<McpStudentScope>().Bind(http, call) is { } response)
                        return response;
                    if (McpToolCatalog.IsPortalQuery(call.Name))
                    {
                        var access = Access(http);
                        var catalog = http!.RequestServices.GetRequiredService<McpToolCatalog>();
                        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        budget.CancelAfter(TimeSpan.FromSeconds(45));
                        if (!access.Grant.Tools.Contains(call.Name) || !catalog.Available(call.Name) ||
                            call.Meta?.ContainsKey("ruoyu.study/release") == true ||
                            !await access.StillGrantedAsync(budget.Token))
                            return Denied();
                        var result = await next(context, budget.Token);
                        return await access.StillGrantedAsync(budget.Token) ? result : Denied();
                    }
                    if (Router(http) is { } router)
                    {
                        if (Skills(http) is { } skills)
                        {
                            if (SkillDirectory.Fallback.Any(t => t.Name == call.Name))
                            {
                                ProviderRouter.Observe(ProviderRouter.ClientPath.SkillTool);
                                return await skills.FallbackAsync(Access(http), call, ct);
                            }
                            return await skills.InvokeAsync(Access(http), call, ct);
                        }
                        return await router.InvokeAsync(Access(http), call, ct);
                    }
                    return await next(context, ct);
                });
            });
    }

    private static CallToolResult Denied() =>
        new() { IsError = true, Content = [new TextContentBlock { Text = "Tool access denied." }] };

    private static ProviderRouter? Router(HttpContext? http) =>
        http?.RequestServices.GetRequiredService<IConfiguration>().GetValue<bool>("Mcp:ProviderDiscovery") == true
            ? http.RequestServices.GetRequiredService<ProviderRouter>() : null;

    private static ProviderAccess Access(HttpContext? http) =>
        http?.Features.Get<ProviderAccess>() ?? throw new ModelContextProtocol.McpException("Access denied.");

    private static SkillDirectory? Skills(HttpContext? http) =>
        http?.RequestServices.GetRequiredService<IConfiguration>().GetValue<bool>("Mcp:Skills") == true
            ? http.RequestServices.GetRequiredService<SkillDirectory>() : null;
}
