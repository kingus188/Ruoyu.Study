using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace WebApi.Mcp;

/// <summary>Local policy pins private transport and approved metadata separately from discovery.</summary>
internal sealed class ProviderContract
{
    internal const string MetadataKey = "ruoyu.study/provider";
    internal sealed record Operation(string Name, int Version, string Permission, string Effect,
        int MaxRequestBytes, int TimeoutSeconds, JsonElement InputSchema);
    internal sealed record Descriptor(int Version, string Provider, Operation[] Operations);
    internal sealed record Route(ProviderContract Provider, Operation Tool);

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
        AllowDuplicateProperties = false,
        MaxDepth = 32
    };

    public string Key { get; }
    public Uri Endpoint { get; }
    public string CredentialReference { get; }
    private readonly FrozenDictionary<string, Operation> approved;
    public IEnumerable<string> Permissions => approved.Values.Select(t => t.Permission);

    public ProviderContract(string key, Uri endpoint, string credentialReference, string policy)
    {
        if (!Regex.IsMatch(key, @"\A[a-z][a-z0-9]{0,30}\z") || key == "ruoyu" ||
            !endpoint.IsAbsoluteUri || endpoint.Scheme is not ("https" or "http") ||
            endpoint.UserInfo.Length != 0 || endpoint.Query.Length != 0 || endpoint.Fragment.Length != 0 ||
            string.IsNullOrWhiteSpace(credentialReference))
            throw new InvalidDataException("Invalid provider registration.");

        Key = key;
        Endpoint = endpoint;
        CredentialReference = credentialReference;
        var operations = Read(policy);
        foreach (var tool in operations)
        {
            bool legacy = Key == "emenda" && EmendaTools.Names.Contains(tool.Name);
            if (!Regex.IsMatch(tool.Name, @"\A[a-z][a-z0-9_]{0,62}\z") ||
                tool.Permission != (legacy ? tool.Name : Key + "_" + tool.Name) ||
                (!legacy && McpToolCatalog.Known(tool.Permission)) ||
                SkillDirectory.Fallback.Any(t => t.Name == tool.Permission) ||
                tool.Permission == McpStudentScope.ListName ||
                tool.Version != 1 || tool.Effect is not ("read" or "write") ||
                (legacy && tool.Effect != "read") ||
                tool.MaxRequestBytes is < 1 or > 65536 || tool.TimeoutSeconds is < 1 or > 45 ||
                !IsClosedObject(tool.InputSchema))
                throw new InvalidDataException("Invalid operation policy.");
        }
        approved = operations.ToFrozenDictionary(t => t.Name, StringComparer.Ordinal);
    }

    private static bool IsClosedObject(JsonElement schema) =>
        schema.ValueKind == JsonValueKind.Object &&
        schema.TryGetProperty("type", out var type) && type.ValueEquals("object") &&
        schema.TryGetProperty("properties", out var fields) && fields.ValueKind == JsonValueKind.Object &&
        !fields.EnumerateObject().Any(p => p.Name.Equals("studentId", StringComparison.OrdinalIgnoreCase)) &&
        schema.TryGetProperty("required", out var required) && required.ValueKind == JsonValueKind.Array &&
        required.EnumerateArray().All(k => k.ValueKind == JsonValueKind.String && fields.TryGetProperty(k.GetString()!, out _)) &&
        schema.TryGetProperty("additionalProperties", out var extra) && extra.ValueKind == JsonValueKind.False;

    private Operation[] Read(string json)
    {
        var catalog = JsonSerializer.Deserialize<Descriptor>(json, Options);
        if (catalog is not { Version: 1, Operations.Length: >= 1 and <= 128 } || catalog.Provider != Key ||
            catalog.Operations.Any(t => t is null) ||
            catalog.Operations.DistinctBy(t => t.Name, StringComparer.Ordinal).Count() != catalog.Operations.Length)
            throw new InvalidDataException("Invalid provider descriptor.");
        return catalog.Operations;
    }

    public FrozenDictionary<string, Route> Admit(Uri responseUri, string descriptor)
    {
        if (!responseUri.IsAbsoluteUri || responseUri.AbsoluteUri != Endpoint.AbsoluteUri)
            throw new InvalidDataException("Unexpected provider destination.");

        var routes = new Dictionary<string, Route>(StringComparer.Ordinal);
        foreach (var tool in Read(descriptor))
        {
            if (!approved.TryGetValue(tool.Name, out var policy) ||
                tool with { InputSchema = policy.InputSchema } != policy ||
                !JsonElement.DeepEquals(tool.InputSchema, policy.InputSchema))
                throw new InvalidDataException("Unapproved provider operation.");
            routes.Add(policy.Permission, new Route(this, policy));
        }
        return routes.ToFrozenDictionary(StringComparer.Ordinal);
    }

    public static void ValidateRegistry(IEnumerable<ProviderContract> providers)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var credentials = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var provider in providers)
        {
            if (!keys.Add(provider.Key) || !credentials.Add(provider.CredentialReference) ||
                provider.approved.Values.Any(t => !names.Add(t.Permission)))
                throw new InvalidDataException("Ambiguous provider registration.");
        }
    }
}
