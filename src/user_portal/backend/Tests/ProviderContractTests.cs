using System.Text.Json;
using System.Text.Json.Nodes;
using WebApi.Mcp;
using Xunit;

namespace WebApi.Tests;

public sealed class ProviderContractTests
{
    private static readonly Uri Endpoint = new("https://emenda.invalid/api/mcp");
    private static string Policy(string key) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", key + ".v1.json"));

    private static ProviderContract Emenda() => new("emenda", Endpoint, "EmendaService:ApiKey", Policy("emenda"));

    [Fact]
    public void LegacyGrantsRemainReadOnlyAndLocalNamesAreIsolated()
    {
        var provider = Emenda();
        var sample = new ProviderContract("sample", new Uri("https://sample.invalid/api/mcp"), "Sample:Key", Policy("sample"));
        ProviderContract.ValidateRegistry([provider, sample]);
        var routes = provider.Admit(Endpoint, Policy("emenda"));
        Assert.Equal(EmendaTools.Names.Order(), routes.Keys.Order());
        Assert.All(routes, row =>
        {
            Assert.Same(provider, row.Value.Provider);
            Assert.Equal(row.Key, row.Value.Tool.Name);
            Assert.Equal(row.Key, row.Value.Tool.Permission);
            Assert.Equal("read", row.Value.Tool.Effect);
        });
        var other = Assert.Single(sample.Admit(sample.Endpoint, Policy("sample")));
        Assert.Equal("sample_get_mistake", other.Key);
        Assert.Equal("get_mistake", other.Value.Tool.Name);
    }

    [Theory]
    [InlineData("get", "mistake")]
    [InlineData("get", "skill")]
    [InlineData("list", "skills")]
    [InlineData("get", "skill_reference")]
    public void RejectShadowingEvenWhenEmendaIsOffline(string key, string name)
    {
        var shadow = JsonNode.Parse(Policy("sample"))!;
        shadow["provider"] = key;
        var tool = shadow["operations"]![0]!;
        tool["name"] = name;
        tool["permission"] = $"{key}_{name}";
        Assert.Throws<InvalidDataException>(() => new ProviderContract(key, Endpoint, "Other:Key", shadow.ToJsonString()));
    }

    [Fact]
    public void RejectDuplicateKeysAndSharedCredentials()
    {
        var sample = new ProviderContract("sample", new Uri("https://sample.invalid/api/mcp"),
            "emendaservice:apikey", Policy("sample"));
        Assert.Throws<InvalidDataException>(() => ProviderContract.ValidateRegistry([Emenda(), sample]));
        Assert.Throws<InvalidDataException>(() => ProviderContract.ValidateRegistry([Emenda(), Emenda()]));
    }

    [Theory]
    [InlineData("provider")]
    [InlineData("version")]
    [InlineData("duplicate")]
    [InlineData("schema")]
    [InlineData("timeoutSeconds")]
    [InlineData("maxRequestBytes")]
    [InlineData("permission")]
    [InlineData("effect")]
    [InlineData("name")]
    public void RejectChangedCatalogAsAUnit(string field)
    {
        var json = JsonNode.Parse(Policy("emenda"))!;
        var tools = json["operations"]!.AsArray();
        var last = tools[^1]!;
        switch (field)
        {
            case "provider": json[field] = "sample"; break;
            case "version": json[field] = 2; break;
            case "duplicate": tools.Add(last.DeepClone()); break;
            case "schema": last["inputSchema"]!["additionalProperties"] = true; break;
            case "timeoutSeconds" or "maxRequestBytes": last[field] = 99999; break;
            case "effect": last[field] = "write"; break;
            default: last[field] = "get_mistake"; break;
        }
        Assert.Throws<InvalidDataException>(() => Emenda().Admit(Endpoint, json.ToJsonString()));
    }

    [Fact]
    public void NeverAcceptRoutingMetadataOrRedirects()
    {
        var provider = Emenda();
        var json = Policy("emenda");
        Assert.Throws<InvalidDataException>(() => provider.Admit(new Uri("https://elsewhere.invalid/api/mcp"), json));
        Assert.Throws<InvalidDataException>(() => provider.Admit(new Uri(Endpoint, "/other"), json));
        foreach (var field in new[] { "endpoint", "credentialReference", "provider" })
            Assert.Throws<JsonException>(() => provider.Admit(Endpoint, "{\"" + field + "\":\"emenda\"," + json[1..]));
    }
}
