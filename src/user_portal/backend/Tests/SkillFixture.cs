using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using WebApi.Mcp;
using Xunit;

namespace WebApi.Tests;

internal sealed class SkillFixture
{
    private static string Digest(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
    private readonly Dictionary<string, string> contents = new(StringComparer.Ordinal);
    public SkillPackage.Policy Policy { get; }
    private readonly string entry;
    private readonly string reference;
    internal bool Damaged;

    public SkillFixture()
    {
        var root = Environment.GetEnvironmentVariable("RUOYU_TEST_SUMMARY_PACKAGE");
        var name = root == null ? "emenda-exercise" : "emenda-mistake-summary";
        entry = root == null ? $"---\nname: {name}\ndescription: Compare counts.\n---\n\nReview counts." :
            File.ReadAllText(Path.Combine(root, "SKILL.md"));
        reference = root == null ? "Three of six." : File.ReadAllText(Path.Combine(root, "references/comparison.md"));
        var manifest = root == null ? JsonSerializer.Serialize(new
        {
            name, version = "1.0.0", minimumProviderVersion = 1, requiredCapabilities = new[] { "mistake_summary" },
            files = new[] { new { path = "SKILL.md", sha256 = Digest(entry) },
                new { path = "references/comparison.md", sha256 = Digest(reference) } }
        }) : File.ReadAllText(Path.Combine(root, "manifest.json"));
        Policy = new("emenda", name, "1.0.0", Digest(manifest), ["mistake_summary"]);
        contents.Add(Policy.Manifest, manifest);
        contents.Add(Policy.Root + "SKILL.md?sha256=" + Digest(entry), entry);
        contents.Add(Policy.Root + "references/comparison.md?sha256=" + Digest(reference), reference);
    }

    public object Resources() => new { resources = contents.Keys.Select(uri => new { uri, name = uri }).ToList() };
    public object Read(string uri) => new { contents = new[] { new { uri, text = Damaged ? "invalid" : contents[uri] } } };

    internal static async Task<JsonElement> NativeAsync(HttpClient http, string method, string? uri, CancellationToken ct,
        string? cursor = null, bool mismatch = false, CallToolRequestParams? call = null, string version = SkillProtocol.Revision)
    {
        var args = new Dictionary<string, object>
        {
            ["_meta"] = new Dictionary<string, object>
            {
                ["io.modelcontextprotocol/protocolVersion"] = version,
                ["io.modelcontextprotocol/clientInfo"] = new { name = "test", version = "1" },
                ["io.modelcontextprotocol/clientCapabilities"] = new { }
            }
        };
        if (uri != null) args["uri"] = uri;
        if (call != null)
        {
            args["name"] = call.Name;
            args["arguments"] = call.Arguments!;
            if (call.Meta?["ruoyu.study/release"] is { } release)
                ((Dictionary<string, object>)args["_meta"])["ruoyu.study/release"] = release;
        }
        if (cursor != null) args["cursor"] = cursor;
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = JsonContent.Create(new { jsonrpc = "2.0", method, id = 9, @params = args })
        };
        request.Headers.Add("MCP-Protocol-Version", version);
        request.Headers.Add("Mcp-Method", method);
        if (call != null) request.Headers.Add("Mcp-Name", call.Name);
        if (method == "resources/read") request.Headers.Add("Mcp-Name", mismatch ? "wrong" : uri);
        using var response = await http.SendAsync(request, ct);
        Assert.Equal(mismatch || version != SkillProtocol.Revision ? HttpStatusCode.BadRequest : HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>(ct);
    }

    internal async Task CompareAsync(HttpClient agent, McpClient client, CancellationToken ct)
    {
        var uri = Policy.Root + "SKILL.md";
        var refUri = Policy.Root + "references/comparison.md";
        var discover = (await NativeAsync(agent, "server/discover", null, ct)).GetProperty("result");
        Assert.True(discover.GetProperty("capabilities").GetProperty("extensions").TryGetProperty("io.modelcontextprotocol/skills", out _));
        var list = (await NativeAsync(agent, "skills/list", null, ct)).GetProperty("result");
        Assert.Equal("private", list.GetProperty("cacheScope").GetString());
        var skill = Assert.Single(list.GetProperty("skills").EnumerateArray());
        var get = (await NativeAsync(agent, "skills/get", uri, ct)).GetProperty("result").GetProperty("skill");
        Assert.True(JsonElement.DeepEquals(skill, get));
        var release = skill.GetProperty("_meta").GetProperty("ruoyu.study/release");
        Assert.Equal(Policy.Digest, release.GetProperty("sha256").GetString());
        Assert.Equal(Policy.Version, release.GetProperty("version").GetString());
        var fallback = await client.CallToolAsync("list_skills", cancellationToken: ct);
        var text = Assert.IsType<TextContentBlock>(Assert.Single(fallback.Content)).Text;
        Assert.True(JsonElement.DeepEquals(skill, Assert.Single(JsonSerializer.Deserialize<JsonElement>(text).GetProperty("skills").EnumerateArray())));
        foreach (var (path, expected, method) in new[] { (uri, entry, "get_skill"), (refUri, reference, "get_skill_reference") })
        {
            var data = (await NativeAsync(agent, "resources/read", path, ct)).GetProperty("result").GetProperty("contents")[0];
            Assert.Equal(expected, data.GetProperty("text").GetString());
            var args = new Dictionary<string, object?> { ["uri"] = path, ["sha256"] = Policy.Digest };
            var result = await client.CallToolAsync(method, args, cancellationToken: ct);
            Assert.Equal(expected, Assert.IsType<TextContentBlock>(Assert.Single(result.Content)).Text);
            args["sha256"] = "old";
            Assert.True((await client.CallToolAsync(method, args, cancellationToken: ct)).IsError);
        }
        Assert.True((await NativeAsync(agent, "resources/read", uri + "/../file", ct)).TryGetProperty("error", out _));
        Assert.True((await NativeAsync(agent, "skills/list", null, ct, "old")).TryGetProperty("error", out _));
        Assert.Equal(-32020, (await NativeAsync(agent, "resources/read", uri, ct, mismatch: true)).GetProperty("error").GetProperty("code").GetInt32());
        var pinned = new CallToolRequestParams
        {
            Name = "mistake_summary",
            Meta = new JsonObject { ["ruoyu.study/release"] = JsonObject.Create(release) }
        };
        Assert.False((await client.CallToolAsync(pinned, ct)).IsError is true);
        pinned.Meta["ruoyu.study/release"]!["version"] = "0.0.1";
        var denied = await client.CallToolAsync(pinned, ct);
        Assert.True(denied.IsError);
        Assert.Contains("Incompatible skill release", Assert.IsType<TextContentBlock>(Assert.Single(denied.Content)).Text);
        Damaged = true;
        Assert.Empty((await NativeAsync(agent, "skills/list", null, ct)).GetProperty("result").GetProperty("skills").EnumerateArray());
        Assert.DoesNotContain(await client.ListToolsAsync(cancellationToken: ct), t => t.Name == "get_skill");
    }
}
