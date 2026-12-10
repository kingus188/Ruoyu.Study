using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace WebApi.Services;

internal static class AiTutorJson
{
    internal const int ChatBytes = 128 * 1024 * 1024;
    internal const int ChatImageChars = 4 * ((10 * 1024 * 1024 + 2) / 3) + 23;
    internal const int MaxBytes = 8 * 1024 * 1024;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    internal static bool IsJson(string? contentType, IEnumerable<string> encodings)
    {
        if (encodings.Any() || !MediaTypeHeaderValue.TryParse(contentType, out var media)
            || !string.Equals(media.MediaType, "application/json", StringComparison.OrdinalIgnoreCase)) return false;
        return media.Parameters.All(p => p.Name.Equals("charset", StringComparison.OrdinalIgnoreCase)
            && (p.Value?.Trim('"').Equals("utf-8", StringComparison.OrdinalIgnoreCase) ?? false));
    }

    internal static async Task<byte[]?> ReadAsync(Stream stream, long? length, CancellationToken ct, int maximumBytes = MaxBytes)
    {
        if (length > maximumBytes) return null;
        using var output = new MemoryStream();
        var buffer = new byte[16 * 1024];
        while (true)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(0, Math.Min(buffer.Length, maximumBytes + 1 - (int)output.Length)), ct);
            if (read == 0) return output.ToArray();
            output.Write(buffer, 0, read);
            if (output.Length > maximumBytes) return null;
        }
    }

    internal static JsonDocument Parse(byte[] bytes)
    {
        StrictUtf8.GetCharCount(bytes);
        return JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = int.MaxValue });
    }

    // JsonElement.GetString normalizes/rejects lone surrogate escapes. JavaScript accepts
    // them as individual units, so preserve the validated JSON string's exact escapes.
    internal static string? String(JsonElement value, string name)
        => value.TryGetProperty(name, out var field) && field.ValueKind == JsonValueKind.String ? Decode(field) : null;

    private static string Decode(JsonElement field)
    {
        var raw = field.GetRawText();
        var output = new StringBuilder(raw.Length - 2);
        for (var i = 1; i < raw.Length - 1; i++)
        {
            var ch = raw[i];
            if (ch != '\\') { output.Append(ch); continue; }
            ch = raw[++i];
            output.Append(ch switch
            {
                'b' => '\b', 'f' => '\f', 'n' => '\n', 'r' => '\r', 't' => '\t',
                'u' => (char)int.Parse(raw.AsSpan(i + 1, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                _ => ch
            });
            if (ch == 'u') i += 4;
        }
        return output.ToString();
    }

    internal static int CodePoints(string text)
    {
        var count = 0;
        for (var i = 0; i < text.Length; i++, count++)
            if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1])) i++;
        return count;
    }

    internal static string Trim(string text)
    {
        var start = 0; var end = text.Length;
        while (start < end && IsWhitespace(text[start])) start++;
        while (end > start && IsWhitespace(text[end - 1])) end--;
        return text[start..end];
    }

    private static bool IsWhitespace(char ch) => ch is '\u0009' or '\u000a' or '\u000b' or '\u000c' or '\u000d'
        or '\u0020' or '\u00a0' or '\u1680' or >= '\u2000' and <= '\u200a' or '\u2028' or '\u2029'
        or '\u202f' or '\u205f' or '\u3000' or '\ufeff';

    // Provider model ids are lowercase letters, digits and hyphens (1–32), matching ai-tutor.
    internal static bool IsModelId(string? value) => value is { Length: >= 1 and <= 32 }
        && (char.IsAsciiLetterLower(value[0]) || char.IsAsciiDigit(value[0]))
        && value.All(ch => char.IsAsciiLetterLower(ch) || char.IsAsciiDigit(ch) || ch == '-');

    // Optional top-level "model": absent is fine; present must be a valid id string.
    private static bool Model(JsonElement root, out string? model)
    {
        model = null;
        if (!root.TryGetProperty("model", out _)) return true;
        model = String(root, "model");
        return IsModelId(model);
    }

    internal static Dictionary<string, string>? Request(JsonElement root, bool solve)
    {
        if (root.ValueKind != JsonValueKind.Object) return null;
        if (!Model(root, out var model)) return null;
        var fields = new Dictionary<string, string>();
        var image = String(root, "image");
        if (root.TryGetProperty("image", out _) && (image is null || CodePoints(image) > 6_000_000
            || !(image.StartsWith("data:image/jpeg;base64,", StringComparison.Ordinal)
                 || image.StartsWith("data:image/png;base64,", StringComparison.Ordinal)
                 || image.StartsWith("data:image/webp;base64,", StringComparison.Ordinal)))) return null;
        if (image is not null) fields["image"] = image;
        if (solve)
        {
            var subject = String(root, "subject"); var question = String(root, "question");
            if (subject is null || CodePoints(subject) > 20 || question is null) return null;
            question = Trim(question);
            if (question.Length == 0 || CodePoints(question) > 4000) return null;
            fields["subject"] = subject; fields["question"] = question;
        }
        else
        {
            var text = String(root, "text");
            if (root.TryGetProperty("text", out _) && text is null) return null;
            if (text is not null) text = Trim(text);
            if (text is not null && CodePoints(text) > 2000 || (text?.Length > 0) == (image?.Length > 0)) return null;
            if (text?.Length > 0) fields["text"] = text;
        }
        if (model is not null) fields["model"] = model;
        return fields;
    }

    internal static byte[]? ChatRequest(JsonElement root, out bool invalid, out bool reasoning)
    {
        invalid = true; reasoning = false;
        if (root.ValueKind != JsonValueKind.Object) return null;
        string? conversationId = null;
        if (root.TryGetProperty("conversationId", out _))
        {
            if (!Guid.TryParseExact(String(root, "conversationId"), "D", out var id) || id == Guid.Empty) return null;
            conversationId = id.ToString("D");
        }
        // Optional provider flag: true asks for NDJSON reasoning/text events instead of plain text.
        if (root.TryGetProperty("reasoning", out var flag))
        {
            if (flag.ValueKind is not (JsonValueKind.True or JsonValueKind.False)) return null;
            reasoning = flag.ValueKind == JsonValueKind.True;
        }
        if (!Model(root, out var model)) return null;
        if (!root.TryGetProperty("messages", out var messages)
            || messages.ValueKind != JsonValueKind.Array || messages.GetArrayLength() is < 1 or > 80) return null;
        int? turnSize = null;
        if (root.TryGetProperty("turnSize", out var size))
        {
            if (size.ValueKind != JsonValueKind.Number || !size.TryGetInt32(out var count) || count is < 1 or > 9 || count > messages.GetArrayLength()) return null;
            if (messages.EnumerateArray().TakeLast(count).Any(message => message.ValueKind != JsonValueKind.Object || String(message, "role") != "user")) return null;
            turnSize = count;
        }
        var projected = new List<Dictionary<string, string>>();
        foreach (var message in messages.EnumerateArray())
        {
            if (message.ValueKind != JsonValueKind.Object) return null;
            var role = String(message, "role"); var content = String(message, "content");
            if (role is not ("user" or "assistant") || content is null || CodePoints(content) > (role == "user" ? 2000 : 20_000)) return null;
            var fields = new Dictionary<string, string> { ["role"] = role, ["content"] = content };
            if (message.TryGetProperty("image", out _))
            {
                var image = String(message, "image");
                if (image is null || image.Length > ChatImageChars
                    || !(image.StartsWith("data:image/jpeg;base64,", StringComparison.Ordinal)
                        || image.StartsWith("data:image/png;base64,", StringComparison.Ordinal)
                        || image.StartsWith("data:image/webp;base64,", StringComparison.Ordinal))) return null;
                fields["image"] = image;
            }
            projected.Add(fields);
        }
        invalid = false;
        using var output = new MemoryStream();
        output.Write("{\"messages\":["u8);
        // Only forward set options; a model id is ASCII-only and needs no escaping.
        var suffix = Encoding.ASCII.GetBytes("]" + (reasoning ? ",\"reasoning\":true" : "")
            + (turnSize.HasValue ? ",\"turnSize\":" + turnSize.Value.ToString(CultureInfo.InvariantCulture) : "")
            + (conversationId is null ? "" : ",\"conversationId\":\"" + conversationId + "\"")
            + (model is null ? "" : ",\"model\":\"" + model + "\"") + "}");
        var firstMessage = true;
        foreach (var fields in projected)
        {
            var body = Serialize(fields, ChatBytes);
            if (body is null || output.Length + body.Length + suffix.Length + (firstMessage ? 0 : 1) > ChatBytes) return null;
            if (!firstMessage) output.WriteByte((byte)',');
            firstMessage = false;
            output.Write(body);
        }
        output.Write(suffix);
        return output.Length > ChatBytes ? null : output.ToArray();
    }

    // Outbound ASCII JSON preserves lone surrogates and makes escaping expansion explicit.
    // Response projection uses minimal UTF-8 so it cannot expand an accepted source body.
    internal static byte[]? Serialize(IReadOnlyDictionary<string, string> fields, int limit = MaxBytes, bool escapeUnicode = true)
    {
        var output = new StringBuilder(); output.Append('{');
        foreach (var field in fields)
        {
            if (output.Length > 1) output.Append(',');
            if (!Append(field.Key) || !AppendSeparator() || !Append(field.Value)) return null;
        }
        output.Append('}');
        if (output.Length > limit) return null;
        var bytes = Encoding.UTF8.GetBytes(output.ToString());
        return bytes.Length > limit ? null : bytes;

        bool AppendSeparator() { output.Append(':'); return output.Length <= limit; }
        bool Append(string text)
        {
            output.Append('"');
            for (var i = 0; i < text.Length; i++)
            {
                var ch = text[i];
                var pair = char.IsHighSurrogate(ch) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]);
                if (ch is '"' or '\\') output.Append('\\').Append(ch);
                else if (!escapeUnicode && ch is '\b' or '\f' or '\n' or '\r' or '\t')
                    output.Append('\\').Append(ch switch { '\b' => 'b', '\f' => 'f', '\n' => 'n', '\r' => 'r', _ => 't' });
                else if (ch < 0x20 || escapeUnicode && ch >= 0x7f || char.IsSurrogate(ch) && !pair)
                    output.Append("\\u").Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                else
                {
                    output.Append(ch);
                    if (pair) output.Append(text[++i]);
                }
                if (output.Length > limit) return false;
            }
            output.Append('"'); return output.Length <= limit;
        }
    }
}
