using Microsoft.Extensions.Configuration;
using Ruoyu.Study.Consul.Shared;
using Xunit;

namespace Ruoyu.Study.Consul.Shared.Tests;

public class RuoyuConsulConfigurationExtensionsTests
{
    [Fact]
    public void ApplySnapshotWithExpectedPrecedence_OverridesAppSettings()
    {
        var builder = new ConfigurationManager();
        builder.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PostgreSql:Host"] = "localhost",
            ["Loki:Uri"] = "http://localhost:3100"
        });

        RuoyuConsulConfigurationExtensions.ApplySnapshotWithExpectedPrecedence(
            builder,
            new Dictionary<string, string?>
            {
                ["PostgreSql:Host"] = "ruoyu-postgres",
                ["Loki:Uri"] = "http://ruoyu-loki:3100"
            });

        Assert.Equal("ruoyu-postgres", builder["PostgreSql:Host"]);
        Assert.Equal("http://ruoyu-loki:3100", builder["Loki:Uri"]);
    }

    [Fact]
    public void ApplySnapshotWithExpectedPrecedence_PreservesEnvironmentVariablesHigherPriority()
    {
        const string envName = "PostgreSql__Host";
        var previous = Environment.GetEnvironmentVariable(envName);

        try
        {
            Environment.SetEnvironmentVariable(envName, "env-postgres");

            var builder = new ConfigurationManager();
            builder.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["PostgreSql:Host"] = "localhost"
            });
            builder.AddEnvironmentVariables();

            RuoyuConsulConfigurationExtensions.ApplySnapshotWithExpectedPrecedence(
                builder,
                new Dictionary<string, string?>
                {
                    ["PostgreSql:Host"] = "ruoyu-postgres"
                });

            Assert.Equal("env-postgres", builder["PostgreSql:Host"]);
        }
        finally
        {
            Environment.SetEnvironmentVariable(envName, previous);
        }
    }
}
