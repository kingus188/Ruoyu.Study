using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Ruoyu.Study.AdminConsole;

/// <summary>
/// Console-only network boundary. Private Portal proxy hops may supply the originating
/// address, but only an explicitly configured client network grants access.
/// </summary>
internal sealed class AdminConsoleNetworkGate
{
    private const int IPv4MappedPrefixBits = 96;
    private const string ForwardedForHeader = "X-Forwarded-For";

    private static readonly IPNetwork[] ProxyNetworks =
    [
        IPNetwork.Parse("10.0.0.0/8"),
        IPNetwork.Parse("172.16.0.0/12"),
        IPNetwork.Parse("192.168.0.0/16"),
        IPNetwork.Parse("fc00::/7")
    ];

    private readonly IPNetwork[] _allowedNetworks;

    public AdminConsoleNetworkGate(IOptions<AdminConsoleOptions> options, ILogger<AdminConsoleNetworkGate> logger)
    {
        var networks = new List<IPNetwork>();
        foreach (var value in options.Value.AllowedNetworks ?? [])
        {
            if (!IPNetwork.TryParse(value?.Trim(), out var network))
            {
                // Do not partially apply a malformed allowlist or stop the end-user Portal.
                logger.LogWarning("AdminConsole:AllowedNetworks contains an invalid CIDR; console access is disabled.");
                _allowedNetworks = [];
                return;
            }
            if (network.BaseAddress.IsIPv4MappedToIPv6 && network.PrefixLength >= IPv4MappedPrefixBits)
                network = new IPNetwork(network.BaseAddress.MapToIPv4(), network.PrefixLength - IPv4MappedPrefixBits);
            networks.Add(network);
        }
        _allowedNetworks = networks.ToArray();
    }

    public bool IsAllowed(HttpContext context)
    {
        if (_allowedNetworks.Length == 0 || context.Connection.RemoteIpAddress is not { } remote)
            return false;

        var client = Normalize(remote);
        if (IsProxyHop(client)
            && context.Request.Headers.TryGetValue(ForwardedForHeader, out var forwarded))
        {
            // The ingress must replace untrusted XFF; internal hops append to that chain.
            // Never fall back to a permitted proxy address when a supplied header is malformed.
            var chain = forwarded.ToString().Split(',');
            if (!IPAddress.TryParse(chain[0].Trim(), out var origin))
                return false;
            // A public intermediary after the claimed origin is not part of this private
            // proxy topology. In particular, reject a forged allowed prefix before the real
            // public client that an ingress appended instead of replacing.
            foreach (var hop in chain.Skip(1))
                if (!IPAddress.TryParse(hop.Trim(), out var proxy) || !IsProxyHop(Normalize(proxy)))
                    return false;
            client = Normalize(origin);
        }

        return _allowedNetworks.Any(network => network.Contains(client));
    }

    public async Task<bool> EnforceAsync(HttpContext context)
    {
        if (IsAllowed(context)) return true;
        await AdminConsoleResponses.WriteAsync(context.Response, StatusCodes.Status503ServiceUnavailable,
            "sign_in_unavailable", context.RequestAborted);
        return false;
    }

    private static IPAddress Normalize(IPAddress address) => address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

    private static bool IsProxyHop(IPAddress address) =>
        IPAddress.IsLoopback(address) || ProxyNetworks.Any(network => network.Contains(address));
}
