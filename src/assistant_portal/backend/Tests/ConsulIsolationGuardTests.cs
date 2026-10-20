using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Ruoyu.Study.Consul.Shared;
using Xunit;

namespace AssistantWebApi.Tests;

/// <summary>
/// Fails if the shared ConsulTestIsolation stops being compiled into this project.
/// Without it every host start waits on host.docker.internal:8500, so the suite still
/// passes but takes minutes behind a proxy instead of seconds.
/// </summary>
public sealed class ConsulIsolationGuardTests
{
    [Fact]
    public void PortalHostsResolveConsulToARefusedLoopbackPortWithOneShortAttempt()
    {
        var options = RuoyuConsulOptions.Bind(new ConfigurationBuilder().Build());

        options.Host.Should().Be("127.0.0.1");
        options.Port.Should().Be(1);
        options.RetryCount.Should().Be(1);
        options.TimeoutMs.Should().Be(100);
        options.EnableCache.Should().BeFalse();
    }
}
