using System.Globalization;
using System.Text.Json;

namespace Ruoyu.Study.Common.StorageReferences;

public sealed class StorageReferenceSource(string provider)
{
    public string Provider { get; } = provider;
    public string Coverage { get; } = StorageReferenceContract.Coverage(provider);
    public string Query => Provider switch
    {
        "student" => """
            SELECT 'student-canonical',upload_revision_paths(image_paths)::text FROM image_upload_record
            UNION ALL SELECT 'student-raw',image_paths FROM image_upload_record
            UNION ALL SELECT 'key',oss_path FROM image_fingerprint
            UNION ALL SELECT 'paths',to_json(object_keys)::text FROM upload_source_snapshot
            UNION ALL SELECT 'paths',to_json(target_keys)::text FROM source_handoff_receipt
            """,
        "mistake" => """
            SELECT 'regions',source_regions::text FROM mistake_item
            UNION ALL SELECT 'paths',image_paths::text FROM mistake_practice
            UNION ALL SELECT 'manifest',manifest FROM source_intake
            UNION ALL SELECT 'key',source_path FROM source_target_object
            UNION ALL SELECT 'key',target_key FROM source_target_attempt
            UNION ALL SELECT 'original',original_item FROM source_return
            UNION ALL SELECT 'returned',payload FROM source_return WHERE payload IS NOT NULL
            UNION ALL SELECT 'key',source_path FROM source_return_object
            UNION ALL SELECT 'key',target_key FROM source_return_object
            UNION ALL SELECT 'key',object_key FROM source_return_attempt
            UNION ALL SELECT 'original',original_item FROM legacy_return
            UNION ALL SELECT 'returned',payload FROM legacy_return WHERE payload IS NOT NULL
            UNION ALL SELECT 'key',source_path FROM legacy_return_object
            UNION ALL SELECT 'key',object_key FROM legacy_return_attempt
            UNION ALL SELECT 'targets',targets FROM source_handoff
            """,
        "homework" => """
            SELECT 'paths',image_paths FROM homework_detail
            UNION ALL SELECT 'paths',image_paths::text FROM homework_daily_submission
            UNION ALL SELECT 'key',source_image_path FROM homework_annotation
            """,
        _ => throw new InvalidOperationException("Unknown reference provider.")
    };

    public static IEnumerable<string> Parse(string format, string value)
    {
        if (format == "key") { StorageReferenceContract.ValidateKey(value); return [value]; }
        if (format == "student-raw")
        {
            // The canonical database function owns legacy raw-string semantics. Check array
            // members before capture so malformed members cannot silently disappear from coverage.
            if (string.IsNullOrWhiteSpace(value)) return [];
            JsonDocument raw;
            try { raw = JsonDocument.Parse(value); }
            catch (JsonException) { return []; }
            using (raw)
            {
                if (raw.RootElement.ValueKind == JsonValueKind.Array)
                    foreach (var member in raw.RootElement.EnumerateArray())
                        StorageReferenceContract.ValidateKey(Text(member.ValueKind == JsonValueKind.Object ? Required(member, "path") : member));
                else if (raw.RootElement.ValueKind == JsonValueKind.String)
                    StorageReferenceContract.ValidateKey(Text(raw.RootElement));
            }
            return [];
        }
        using var json = JsonDocument.Parse(value);
        var root = json.RootElement;
        if (format == "manifest") root = Required(root, "images");
        if (format == "original") root = Required(root, "sourceRegions");
        if (format == "returned") root = Required(root, "imageEntries");
        if (root.ValueKind != JsonValueKind.Array) throw new JsonException("Reference array required.");
        var paths = new List<string>();
        foreach (var entry in root.EnumerateArray())
        {
            switch (format)
            {
                case "paths": paths.Add(Text(entry)); break;
                case "regions": case "original": paths.Add(Text(Required(entry, "sourceImagePath"))); break;
                case "manifest": case "returned": paths.Add(Text(Required(entry, "path"))); break;
                case "targets":
                    paths.Add(Text(Required(entry, "sourcePath"))); paths.Add(Text(Required(entry, "targetKey"))); break;
                case "student-canonical":
                    if (entry.ValueKind != JsonValueKind.Array || entry.GetArrayLength() != 2) throw new JsonException("Invalid canonical entry.");
                    var hex = Text(entry[0]);
                    if (hex.Length % 4 != 0) throw new JsonException("Invalid canonical path.");
                    var chars = new char[hex.Length / 4];
                    for (var index = 0; index < chars.Length; index++)
                        chars[index] = (char)int.Parse(hex.AsSpan(index * 4, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    paths.Add(new string(chars)); break;
                default: throw new JsonException("Unknown reference representation.");
            }
        }
        foreach (var path in paths) StorageReferenceContract.ValidateKey(path);
        return paths;
    }

    private static JsonElement Required(JsonElement root, string key)
    {
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(key, out var value))
            throw new JsonException("Required reference property missing.");
        return value;
    }
    private static string Text(JsonElement value) => value.ValueKind == JsonValueKind.String
        ? value.GetString() ?? throw new JsonException("Null reference key.")
        : throw new JsonException("String reference key required.");
}
