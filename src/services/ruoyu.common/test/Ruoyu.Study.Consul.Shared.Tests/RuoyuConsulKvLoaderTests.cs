using Ruoyu.Study.Consul.Shared;
using Xunit;

namespace Ruoyu.Study.Consul.Shared.Tests;

public class RuoyuConsulKvLoaderTests
{
    [Fact]
    public void FlattenJson_ExpandsNestedObjectsAndArrays()
    {
        const string json = """
        {
          "__comment": "Top-level comment should be ignored.",
          "Serilog": {
            "__comment": "Serilog settings shared by services.",
            "MinimumLevel": {
              "Default": "Information"
            },
            "WriteTo": [
              {
                "Name": "Console"
              }
            ]
          },
          "Loki": {
            "Uri": "http://ruoyu-loki:3100"
          }
        }
        """;

        var flattened = RuoyuConsulKvLoader.FlattenJson(json);

        Assert.Equal("Information", flattened["Serilog:MinimumLevel:Default"]);
        Assert.Equal("Console", flattened["Serilog:WriteTo:0:Name"]);
        Assert.Equal("http://ruoyu-loki:3100", flattened["Loki:Uri"]);
        Assert.DoesNotContain("__comment", flattened.Keys);
        Assert.DoesNotContain("Serilog:__comment", flattened.Keys);
    }
}
