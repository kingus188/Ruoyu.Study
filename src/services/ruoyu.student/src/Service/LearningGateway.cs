using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ruoyu.Study.Student.Service;

internal static class LearningGateway
{
    private sealed class PendingHandoff(Guid operation) : Exception
    {
        internal Guid Operation { get; } = operation;
    }

    internal static async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        while (true)
        {
            try { await RouteAsync(context, next); return; }
            catch (PendingHandoff pending)
            {
                // Release the request-wide read lock before waiting for a particular handoff.
                var ct = context.RequestAborted;
                await using var gate = context.RequestServices.GetRequiredService<LearningRoutingDatabase>().Open();
                await gate.OpenAsync(ct);
                await using var transaction = await gate.BeginTransactionAsync(ct);
                await using var wait = new NpgsqlCommand("SELECT pg_advisory_xact_lock_shared(72786553492055145)", gate)
                    { CommandTimeout = 0 };
                await wait.ExecuteNonQueryAsync(ct);
                await using var check = new NpgsqlCommand("SELECT pending_operation FROM learning_destination", gate);
                if (await check.ExecuteScalarAsync(ct) is Guid operation && operation == pending.Operation)
                {
                    await UnavailableAsync(context);
                    return;
                }
            }
        }
    }

    private static Task UnavailableAsync(HttpContext context) =>
        Results.Json(new { success = false, code = "VOCAB_LEARNING_UNAVAILABLE",
            message = "Vocabulary learning is temporarily unavailable." }, statusCode: 503).ExecuteAsync(context);

    private static async Task RouteAsync(HttpContext context, RequestDelegate next)
    {
        var request = context.Request;
        if (!request.Path.StartsWithSegments("/api/vocabulary", out var suffix)
            || context.GetEndpoint() is not RouteEndpoint || suffix.StartsWithSegments("/catalog")
            || suffix == "/notebook/search")
        {
            await next(context);
            return;
        }

        var ct = context.RequestAborted;
        var provider = context.RequestServices.GetRequiredService<LearningProvider>();
        var database = context.RequestServices.GetRequiredService<LearningRoutingDatabase>();
        await using var gate = database.Open();
        await gate.OpenAsync(ct);
        await using var lease = await gate.BeginTransactionAsync(ct);
        var destination = await LearningRoutingDatabase.AcquireAsync(gate, ct);
        if (destination is null)
        {
            await next(context);
            return;
        }
        try
        {
            var route = request.RouteValues;
            if (destination.HistoryRetired && (route.ContainsKey("planId") || suffix.StartsWithSegments("/plans")))
            {
                await ForwardRetiredAsync(context, gate, provider, destination);
            }
            else if (route.TryGetValue("planId", out var plan) && Guid.TryParse(plan?.ToString(), out var planId))
            {
                var owners = await RemotePlansAsync([planId], gate, provider, destination, ct);
                if (owners.Contains(planId)) await provider.ForwardAsync(context, destination);
                else await next(context);
            }
            else if (suffix == "/plans/stats" || suffix == "/plans/batch-get")
                await LearningBatchGateway.InvokeAsync(context, next, gate, provider, destination, suffix == "/plans/stats");
            else
            {
                Guid student;
                if (!Guid.TryParse(route["studentId"]?.ToString(), out student) && route.ContainsKey("questionId"))
                {
                    if (HttpMethods.IsGet(request.Method)) Guid.TryParse(request.Query["studentId"], out student);
                    else
                    {
                        request.EnableBuffering();
                        try { student = (await request.ReadFromJsonAsync<AnswerVocabQuestionRequest>(ct))?.StudentId ?? Guid.Empty; }
                        catch (Exception ex) when (ex is JsonException or InvalidOperationException) { student = Guid.Empty; }
                        finally { request.Body.Position = 0; }
                    }
                }
                if (student == destination.PendingStudent) throw new PendingHandoff(destination.PendingOperation!.Value);
                var status = await StatusAsync(gate, student, ct);
                if (status.Remote)
                {
                    if (status.Provision)
                    {
                        using var registered = await provider.SendAsync(HttpMethod.Put, $"learners/{student:D}", null, destination, ct);
                        if (!registered.IsSuccessStatusCode) throw new LearningProviderUnavailableException();
                        await using var done = new NpgsqlCommand("UPDATE learning_student_route SET provision=false WHERE student_id=$1 AND provision", gate);
                        done.Parameters.AddWithValue(student);
                        await done.ExecuteNonQueryAsync(ct);
                    }
                    await provider.ForwardAsync(context, destination);
                }
                else if (destination.HistoryRetired)
                    await ForwardRetiredAsync(context, gate, provider, destination);
                else await next(context);
            }
            await lease.CommitAsync(ct);
        }
        catch (Exception error) when (!context.Response.HasStarted && !ct.IsCancellationRequested
            && error is HttpRequestException or OperationCanceledException or LearningProviderUnavailableException)
        {
            await UnavailableAsync(context);
        }
    }

    // A deleted profile can still exist in Lexarbor until its durable deletion is acknowledged.
    // Student-scoped requests with a live route hold a profile row lock and bypass this check.
    private static async Task ForwardRetiredAsync(HttpContext context, NpgsqlConnection gate,
        LearningProvider provider, LearningDestination destination)
    {
        await using var query = new NpgsqlCommand("SELECT EXISTS (SELECT FROM learning_delete_outbox)", gate);
        if (await query.ExecuteScalarAsync(context.RequestAborted) is true)
            throw new LearningProviderUnavailableException();
        await provider.ForwardAsync(context, destination);
    }

    private static async Task<(bool Remote, bool Provision)> StatusAsync(NpgsqlConnection gate, Guid student, CancellationToken ct)
    {
        await using var query = new NpgsqlCommand("SELECT remote,provision FROM learning_student_route r JOIN student_profile s ON s.id=r.student_id WHERE r.student_id=$1 FOR KEY SHARE OF s", gate);
        query.Parameters.AddWithValue(student);
        await using var reader = await query.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? (reader.GetBoolean(0),reader.GetBoolean(1)) : (false,false);
    }

    private sealed record Owner(Guid Id, Guid StudentId);

    internal static async Task<HashSet<Guid>> RemotePlansAsync(Guid[] ids, NpgsqlConnection gate,
        LearningProvider provider, LearningDestination destination, CancellationToken ct)
    {
        var unknown = ids.ToHashSet();
        var result = new HashSet<Guid>();
        await using (var query = new NpgsqlCommand("""
            SELECT p.id,coalesce(r.remote,false),p.student_id FROM vocab_plan p LEFT JOIN learning_student_route r
              ON r.student_id=p.student_id WHERE p.id=ANY($1)
            """, gate))
        {
            query.Parameters.AddWithValue(ids);
            await using var rows = await query.ExecuteReaderAsync(ct);
            while (await rows.ReadAsync(ct))
            {
                var id = rows.GetGuid(0);
                if (rows.GetGuid(2) == destination.PendingStudent) throw new PendingHandoff(destination.PendingOperation!.Value);
                unknown.Remove(id);
                if (rows.GetBoolean(1)) result.Add(id);
            }
        }
        if (unknown.Count == 0 || destination.Generation is null) return result;
        using var response = await provider.SendAsync(HttpMethod.Post, "plan-owners", JsonContent.Create(unknown), destination, ct);
        if (!response.IsSuccessStatusCode) throw new LearningProviderUnavailableException();
        var owners = await response.Content.ReadFromJsonAsync<Owner[]>(ct) ?? throw new LearningProviderUnavailableException();
        foreach (var owner in owners)
        {
            if (owner.StudentId == destination.PendingStudent) throw new PendingHandoff(destination.PendingOperation!.Value);
            if (unknown.Contains(owner.Id) && (await StatusAsync(gate, owner.StudentId, ct)).Remote)
                result.Add(owner.Id);
        }
        return result;
    }
}
