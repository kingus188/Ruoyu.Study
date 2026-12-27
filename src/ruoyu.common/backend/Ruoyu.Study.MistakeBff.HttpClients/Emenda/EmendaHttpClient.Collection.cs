using System.Text.Json;

namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaCollectionResponse(byte[] Bytes, string ContentType, int StatusCode = 200);

public sealed partial class EmendaHttpClient
{
    private sealed record MatchRow(int Position, string Kind, int SourcePosition, Guid? ArchiveId, Guid? ImageId);

    private static MatchRow[] ReadPageMatches(JsonElement root, string field, int limit)
    {
        RequireValidResponse(root.TryGetProperty(field, out var list) && list.ValueKind == JsonValueKind.Array &&
            list.GetArrayLength() <= limit);
        var rows = list.Deserialize<MatchRow[]>(JsonSerializerOptions.Web)!;
        var positions = new HashSet<int>();
        foreach (var row in rows)
            RequireValidResponse(row != null && row.Position > 0 && row.Position <= limit && positions.Add(row.Position) &&
                row.SourcePosition is > 0 and <= 60 && row.ArchiveId != Guid.Empty && row.ImageId != Guid.Empty &&
                row.Kind switch
                {
                    "draft" => row.SourcePosition < row.Position && row.ArchiveId == null && row.ImageId == null,
                    "existing" => row.ArchiveId.HasValue && row.ImageId == null,
                    "reuse" => row.ArchiveId.HasValue && row.ImageId.HasValue,
                    _ => false
                });
        return rows;
    }

    public async Task<EmendaCollectionResponse> CollectionAsync(Guid student, HttpMethod method, string resource,
        HttpContent? body, bool image, CancellationToken ct)
    {
        EnsureEnabled();
        var path = $"api/intake/extractions/collection/{student:D}/{resource}";
        using var request = Request(method, path, body);
        request.Headers.Add("X-Emenda-Student-Assertion", signer.Sign(student.ToString("D"),
            "worksheet-collection:" + method.Method, "/" + path.Split('?', 2)[0]));
        using var budget = Budget(ct, resource == "worksheet-pages/check" ? 3 : 120);
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, budget.Token);
            if (!response.IsSuccessStatusCode)
            {
                var status = (int)response.StatusCode;
                if (status == 409 && method == HttpMethod.Put &&
                    resource.Split('/') is ["worksheets" or "exams", var id] && Guid.TryParse(id, out _) &&
                    response.Content.Headers.ContentType?.MediaType == "application/json")
                {
                    await using var errorBody = await response.Content.ReadAsStreamAsync(budget.Token);
                    using var error = JsonDocument.Parse(await BoundedAsync(errorBody, 16 * 1024, budget.Token));
                    var root = error.RootElement;
                    if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("errorCode", out var code) &&
                        code.ValueKind == JsonValueKind.String && code.GetString() == "DUPLICATE_PAGES")
                    {
                        var matches = ReadPageMatches(root, "matches", resource.StartsWith("worksheets/", StringComparison.Ordinal) ? 30 : 60);
                        RequireValidResponse(matches.Length != 0);
                        return new(JsonSerializer.SerializeToUtf8Bytes(new { success = false, errorCode = "DUPLICATE_PAGES", matches },
                            JsonSerializerOptions.Web), "application/json", 409);
                    }
                }
                if (resource == "worksheet-pages" && status is 400 or 422 &&
                    response.Content.Headers.ContentType?.MediaType == "application/json")
                {
                    await using var errorBody = await response.Content.ReadAsStreamAsync(budget.Token);
                    using var error = JsonDocument.Parse(await BoundedAsync(errorBody, 4096, budget.Token));
                    if (error.RootElement.ValueKind == JsonValueKind.Object &&
                        error.RootElement.TryGetProperty("errorCode", out var code) && code.ValueKind == JsonValueKind.String)
                    {
                        if (status == 422 && code.GetString() == "image_dimensions_exceeded")
                            throw Failure(status, "WORKSHEET_DIMENSIONS_EXCEEDED");
                        if (status == 400 && code.GetString() == "invalid_image")
                            throw Failure(status, "WORKSHEET_INVALID_IMAGE");
                    }
                }
                throw Status(status);
            }
            var type = response.Content.Headers.ContentType?.MediaType;
            RequireValidResponse(image ? type is "image/jpeg" or "image/png" : type == "application/json");
            await using var stream = await response.Content.ReadAsStreamAsync(budget.Token);
            // Individual handwritten pages can exceed the regular collection response budget.
            var annotation = resource.Split('?', 2)[0].Split('/') is ["exams", _, "pages", _, "annotation"];
            var bytes = await BoundedAsync(stream, image ? SourceLimit : annotation ? 4 * 1024 * 1024 : 128 * 1024, budget.Token, response.Content.Headers.ContentLength);
            if (!image)
            {
                using var json = JsonDocument.Parse(bytes);
                RequireValidResponse(json.RootElement.ValueKind == JsonValueKind.Object &&
                    json.RootElement.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.True &&
                    json.RootElement.TryGetProperty("data", out _));
                if (resource == "worksheet-pages/check")
                    bytes = JsonSerializer.SerializeToUtf8Bytes(new { success = true, data = ReadPageMatches(json.RootElement, "data", 60) },
                        JsonSerializerOptions.Web);
            }
            return new(bytes, type!);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (HttpRequestException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (IOException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (JsonException) { throw Failure(502, "EMENDA_INVALID_RESPONSE"); }
    }
}
