using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace WebApi.Mcp;

internal static class RuoyuMcp
{
    internal static void AddRuoyuMcp(this IServiceCollection services)
    {
        services.AddSingleton<McpGrants>();
        services.AddHostedService(sp => sp.GetRequiredService<McpGrants>());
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
            .WithRequestFilters(filters => filters.AddListToolsFilter(next => async (context, ct) =>
            {
                var http = context.Services?.GetRequiredService<IHttpContextAccessor>().HttpContext;
                var grant = http?.Features.Get<McpGrants.Grant>();
                var result = await next(context, ct);
                return new ListToolsResult { Tools = result.Tools.Where(t => grant?.Tools.Contains(t.Name) == true).ToList() };
            }));
    }
}
