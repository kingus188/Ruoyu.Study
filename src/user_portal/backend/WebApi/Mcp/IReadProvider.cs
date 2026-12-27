using System.Text.Json;
using ModelContextProtocol.Protocol;

namespace WebApi.Mcp;

internal interface IReadProvider
{
    ProviderContract Contract { get; }
    Task<ListToolsResult> DiscoverAsync(ProviderAccess access, CancellationToken ct);
    bool Allows(ProviderAccess access, ProviderContract.Operation operation, IDictionary<string, JsonElement>? arguments);
    Task<CallToolResult> CallAsync(ProviderAccess access, ProviderContract.Operation operation,
        IDictionary<string, JsonElement> arguments, CancellationToken ct);
}
