using System.Runtime.CompilerServices;

namespace Ruoyu.Study.PortalBoundary.Tests;

/// <summary>
/// Keeps in-process portal hosts away from any real or proxied Consul agent.
/// </summary>
/// <remarks>
/// Portal Program.cs loads Consul KV before WebApplicationFactory can replace
/// configuration, and RuoyuConsulOptions lets CONSUL_* environment variables
/// override appsettings. Without this, every host start contacts the default
/// host.docker.internal:8500 with a 3 s timeout and three attempts, so test
/// duration (and loaded configuration) depends on the developer's network,
/// proxy or locally running Consul. A refused loopback port with one short
/// attempt and no cache keeps the AppSettings fallback deterministic and fast.
/// This is the only place tests set CONSUL_*; ConsulIsolationGuardTests in each
/// portal test project fails if this file is no longer compiled in.
/// </remarks>
internal static class ConsulTestIsolation
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        Environment.SetEnvironmentVariable("CONSUL_HTTP_ADDR", null);
        Environment.SetEnvironmentVariable("CONSUL_HOST", "127.0.0.1");
        Environment.SetEnvironmentVariable("CONSUL_PORT", "1");
        Environment.SetEnvironmentVariable("CONSUL_RETRY_COUNT", "1");
        Environment.SetEnvironmentVariable("CONSUL_TIMEOUT_MS", "100");
        Environment.SetEnvironmentVariable("CONSUL_ENABLE_CACHE", "false");
    }
}
