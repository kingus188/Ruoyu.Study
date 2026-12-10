using System.Text.Json;

namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed record EmendaCollectionResponse(byte[] Bytes, string ContentType);

public sealed partial class EmendaHttpClient
{
    public async Task<EmendaCollectionResponse> CollectionAsync(Guid student, HttpMethod method, string resource,
        HttpContent? body, bool image, CancellationToken ct)
    {
        EnsureEnabled();
        var path = $"api/intake/extractions/collection/{student:D}/{resource}";
        using var request = Request(method, path, body);
        request.Headers.Add("X-Emenda-Student-Assertion", signer.Sign(student.ToString("D"),
            "worksheet-collection:" + method.Method, request.RequestUri!.AbsolutePath));
        using var budget = Budget(ct, 120);
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, budget.Token);
            if (!response.IsSuccessStatusCode) throw Status((int)response.StatusCode);
            var type = response.Content.Headers.ContentType?.MediaType;
            RequireValidResponse(image ? type is "image/jpeg" or "image/png" : type == "application/json");
            await using var stream = await response.Content.ReadAsStreamAsync(budget.Token);
            var bytes = await BoundedAsync(stream, image ? SourceLimit : 128 * 1024, budget.Token);
            if (!image)
            {
                using var json = JsonDocument.Parse(bytes);
                RequireValidResponse(json.RootElement.ValueKind == JsonValueKind.Object &&
                    json.RootElement.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.True &&
                    json.RootElement.TryGetProperty("data", out _));
            }
            return new(bytes, type!);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (HttpRequestException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (IOException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (JsonException) { throw Failure(502, "EMENDA_INVALID_RESPONSE"); }
    }
}
