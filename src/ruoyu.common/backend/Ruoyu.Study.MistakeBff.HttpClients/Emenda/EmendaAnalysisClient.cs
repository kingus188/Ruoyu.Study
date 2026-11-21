using System.Net.Http.Json;
using System.Text.Json;

namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed class EmendaAnalysisClient(HttpClient http, EmendaServiceOptions options)
{
    private sealed record AnalysisResult(string Model, List<EmendaQuestion> Questions);

    public async Task<List<EmendaQuestion>> AnalyzeAsync(int grade, EmendaRegion region, string preview, int width, int height, CancellationToken ct)
    {
        if (!options.RegionAnalysisEnabled) throw new EmendaFailureException(503, "EMENDA_UNAVAILABLE");
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(options.TutorBaseUrl), "/api/v1/problems/analyze-images"));
        request.Headers.Add("X-Emenda-Analysis-Key", options.TutorAnalysisKey);
        request.Content = JsonContent.Create(new { grade, images = new[] { new { region.SourceId, dataUrl = preview, width, height, regions = new[] { region } } } });
        try
        {
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode) throw new EmendaFailureException(503, "EMENDA_ANALYSIS_UNAVAILABLE");
            var result = await response.Content.ReadFromJsonAsync<AnalysisResult>(ct);
            if (result?.Questions is not { Count: <= 32 } || string.IsNullOrWhiteSpace(result.Model))
                throw new EmendaFailureException(502, "EMENDA_INVALID_RESPONSE");
            return result.Questions;
        }
        catch (HttpRequestException) { throw new EmendaFailureException(503, "EMENDA_ANALYSIS_UNAVAILABLE"); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new EmendaFailureException(504, "EMENDA_ANALYSIS_TIMEOUT"); }
        catch (JsonException) { throw new EmendaFailureException(502, "EMENDA_INVALID_RESPONSE"); }
    }
}
