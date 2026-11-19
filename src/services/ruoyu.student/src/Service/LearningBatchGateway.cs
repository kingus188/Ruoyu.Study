using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Ruoyu.Study.Student.Domain.Services;

namespace Ruoyu.Study.Student.Service;

internal static class LearningBatchGateway
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    internal static async Task InvokeAsync(HttpContext context, RequestDelegate next, NpgsqlConnection gate,
        LearningProvider provider, LearningDestination destination, bool stats)
    {
        var request = context.Request;
        var ct = context.RequestAborted;
        request.EnableBuffering();
        Guid[] ids = [];
        int offset = 0;
        try
        {
            using var doc = await JsonDocument.ParseAsync(request.Body, cancellationToken: ct);
            var root = doc.RootElement;
            if (stats)
            {
                var array = root.GetProperty("planIds");
                if (array.GetArrayLength() is >= 1 and <= 100)
                    ids = array.EnumerateArray().Select(i => Guid.Parse(i.GetString()!)).ToArray();
                if (root.TryGetProperty("tzOffsetMinutes", out var zone)) offset = zone.GetInt32();
            }
            else ids = root.Deserialize<BatchGetVocabPlansRequest>(WebJson)?.PlanIds?.ToArray() ?? [];
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException
            or ArgumentException or KeyNotFoundException or OverflowException) { ids = []; }
        finally { request.Body.Position = 0; }
        if (ids.Length is < 1 or > 100 || (stats && (ids.Contains(Guid.Empty) || offset is < -720 or > 840)))
        {
            // Preserve the original input error and response contract.
            await next(context);
            return;
        }
        ids = ids.Distinct().ToArray();
        var remote = await LearningGateway.RemotePlansAsync(ids, gate, provider, destination, ct);
        if (remote.Count == 0) { await next(context); return; }
        if (remote.Count == ids.Length) { await provider.ForwardAsync(context, destination); return; }

        var localIds = ids.Where(id => !remote.Contains(id)).ToArray();
        using var response = await provider.SendAsync(HttpMethod.Post, request.Path.ToUriComponent().TrimStart('/'),
            JsonContent.Create(new { planIds = remote, tzOffsetMinutes = offset }), destination, ct);
        if (!response.IsSuccessStatusCode)
        {
            context.Response.StatusCode = (int)response.StatusCode;
            context.Response.ContentType = response.Content.Headers.ContentType?.ToString();
            await response.Content.CopyToAsync(context.Response.Body, ct);
            return;
        }
        var data = (await response.Content.ReadFromJsonAsync<JsonObject>(ct))?["data"];
        if (stats)
        {
            if (data is not JsonArray values) throw new LearningProviderUnavailableException();
            var service = context.RequestServices.GetRequiredService<VocabularyPlanStatsService>();
            IReadOnlyList<Domain.Models.VocabularyPlanStats> local;
            try { local = await service.GetAsync(localIds, offset, ct); }
            catch (Exception error) when (error is VocabularyStatisticsUnavailableException or VocabCatalogUnavailableException)
            {
                var failure = error is VocabCatalogUnavailableException
                    ? new { success = false, code = "VOCAB_CATALOG_UNAVAILABLE", message = "The vocabulary catalog is unavailable." }
                    : new { success = false, code = "VOCAB_STATISTICS_UNAVAILABLE", message = "Vocabulary statistics are temporarily unavailable." };
                await Results.Json(failure, statusCode: 503).ExecuteAsync(context);
                return;
            }
            var combined = local.Concat(values.Deserialize<Domain.Models.VocabularyPlanStats[]>(WebJson) ?? [])
                .ToDictionary(item => item.PlanId);
            var result = new VocabularyPlanStatsResponse(true, ids.Select(id => combined[id]).ToList());
            await Results.Json(result, VocabularyPlanStatsJsonContext.Default.VocabularyPlanStatsResponse).ExecuteAsync(context);
        }
        else
        {
            if (data?["plans"] is not JsonArray plans) throw new LearningProviderUnavailableException();
            var service = context.RequestServices.GetRequiredService<VocabularyPlanService>();
            foreach (var item in await service.ListByIdsAsync(localIds, ct))
                plans.Add(JsonSerializer.SerializeToNode(VocabularyPlanHttpEndpoints.ToDto(item), WebJson));
            await Results.Json(new { success = true, data = new { plans } }).ExecuteAsync(context);
        }
    }
}
