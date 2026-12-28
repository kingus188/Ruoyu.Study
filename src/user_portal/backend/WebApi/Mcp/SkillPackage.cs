using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WebApi.Mcp;

internal sealed class SkillPackage
{
    internal sealed record Policy(string Provider, string Name, string Version, string Digest, string[] Required,
        string[]? Optional = null)
    {
        public string Root => $"skill://{Provider}/{Name}/";
        public string Manifest => Root + "manifest.json?sha256=" + Digest;
    }

    internal sealed record File(string Uri, string Text, string MimeType, string Digest)
    {
        public object Metadata => new { uri = Uri, digest = "sha256:" + Digest, size = Encoding.UTF8.GetByteCount(Text) };
    }

    public Policy Release { get; }
    public IReadOnlyList<File> Files { get; }
    public string Entry => Release.Root + "SKILL.md";
    public string Description { get; }
    public object Metadata => new
    {
        uri = Entry,
        frontmatter = new { name = Release.Name, description = Description },
        resources = Files.Select(f => f.Metadata),
        _meta = new Dictionary<string, object>
        {
            ["ruoyu.study/release"] = new { version = Release.Version, sha256 = Release.Digest }
        }
    };

    private SkillPackage(Policy release, List<File> files, string description) =>
        (Release, Files, Description) = (release, files, description);

    internal static async Task<SkillPackage> LoadAsync(Policy policy, Func<string, Task<string>> read)
    {
        static void Verify(string value, string digest)
        {
            if (value.Length is 0 or > 65536 || digest != Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value))))
                throw new InvalidDataException("Unapproved skill content.");
        }

        var manifest = await read(policy.Manifest);
        Verify(manifest, policy.Digest);
        using var document = JsonDocument.Parse(manifest, new JsonDocumentOptions { AllowDuplicateProperties = false, MaxDepth = 8 });
        var root = document.RootElement;
        if (!root.GetProperty("name").ValueEquals(policy.Name) || !root.GetProperty("version").ValueEquals(policy.Version) ||
            root.GetProperty("minimumProviderVersion").GetInt32() != 1 ||
            !root.GetProperty("requiredCapabilities").EnumerateArray().Select(c => c.GetString()).SequenceEqual(policy.Required) ||
            root.GetProperty("files").GetArrayLength() is < 1 or > 16)
            throw new InvalidDataException("Incompatible skill release.");

        var files = new List<File> { new(policy.Root + "manifest.json", manifest, "application/json", policy.Digest) };
        foreach (var item in root.GetProperty("files").EnumerateArray())
        {
            var path = item.GetProperty("path").GetString();
            var digest = item.GetProperty("sha256").GetString();
            if (path == null || digest == null || !Regex.IsMatch(digest, @"\A[a-f0-9]{64}\z") ||
                (path != "SKILL.md" && !Regex.IsMatch(path, @"\Areferences/[a-z0-9][a-z0-9-]{0,62}\.md\z")) ||
                files.Any(f => f.Uri == policy.Root + path))
                throw new InvalidDataException("Invalid skill resource.");
            var text = await read(policy.Root + path + "?sha256=" + digest);
            Verify(text, digest);
            files.Add(new File(policy.Root + path, text, "text/markdown", digest));
        }
        var entry = files.Single(f => f.Uri == policy.Root + "SKILL.md");
        var header = entry.Text.Split('\n', 5);
        if (header is not ["---", var name, var description, "---", _] || name != "name: " + policy.Name ||
            !description.StartsWith("description: ", StringComparison.Ordinal) || description.Length <= 13)
            throw new InvalidDataException("Unapproved skill header.");
        return new SkillPackage(policy, files, description[13..]);
    }
}
