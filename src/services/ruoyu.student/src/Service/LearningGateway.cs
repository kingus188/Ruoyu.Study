using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ruoyu.Study.Student.Service;

public static class LearningGateway
{
    public static void MapLearningGateway(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/vocabulary");
        var students = group.MapGroup("/students/{studentId:guid}");
        students.MapGet("/plan", ForwardAsync);
        students.MapPost("/plans", ForwardAsync);
        students.MapGet("/today", ForwardAsync);
        students.MapPost("/questions/next", ForwardAsync);
        var practice = students.MapGroup("/unit-practice");
        practice.MapGet("", ForwardAsync);
        practice.MapPost("", ForwardAsync);
        practice.MapPost("/{sessionId:guid}/answers", ForwardAsync);
        practice.MapPut("/{sessionId:guid}/rounds/{round:int}", ForwardAsync);
        students.MapGet("/notebook", ForwardAsync);
        students.MapGet("/notebook/summary", ForwardAsync);
        students.MapGet("/notebook/query", ForwardAsync);
        students.MapPost("/notebook/membership", ForwardAsync);
        students.MapPost("/notebook/items", ForwardAsync);
        students.MapPost("/notebook/items/{itemId:guid}/remove", ForwardAsync);
        students.MapPost("/notebook/items/{itemId:guid}/resubmit", ForwardAsync);
        students.MapPost("/notebook/photo", ForwardAsync).DisableAntiforgery();
        students.MapGet("/word-family/sources", ForwardAsync);
        students.MapGet("/word-family/candidates", ForwardAsync);
        students.MapPost("/word-family/items", ForwardAsync);

        // These existing endpoints let the provider return its validation envelope for a malformed ID.
        var reports = group.MapGroup("/students/{studentId}");
        reports.MapGet("/overview", ForwardAsync);
        reports.MapGet("/check-ins", ForwardAsync);
        reports.MapGet("/words", ForwardAsync);
        reports.MapGet("/error-prone", ForwardAsync);
        reports.MapGet("/reviews", ForwardAsync);
        reports.MapPost("/reviews/next", ForwardAsync);

        group.MapPut("/plans/{planId:guid}", ForwardAsync);
        group.MapPost("/plans/{planId:guid}/adopt", ForwardAsync);
        group.MapPost("/plans/{planId:guid}/release", ForwardAsync);
        group.MapPost("/plans/{planId:guid}/end", ForwardAsync);
        group.MapPost("/plans/batch-get", ForwardAsync);
        group.MapPost("/plans/stats", ForwardAsync);
        group.MapPost("/questions/{questionId:guid}/answer", ForwardAsync);
        group.MapGet("/questions/{questionId:guid}/audio", ForwardAsync);
    }

    private static async Task ForwardAsync(HttpContext context)
    {
        var token = context.RequestAborted;
        var provider = context.RequestServices.GetRequiredService<LearningProvider>();
        var database = context.RequestServices.GetRequiredService<LearningRoutingDatabase>();
        try
        {
            await using var gate = database.Open();
            await gate.OpenAsync(token);
            await using var transaction = await gate.BeginTransactionAsync(token);
            var destination = await LearningRoutingDatabase.AcquireAsync(gate, token)
                ?? throw new LearningProviderUnavailableException();
            if (Guid.TryParse(context.Request.RouteValues["studentId"]?.ToString(), out var student))
            {
                await using var route = new NpgsqlCommand("""
                    SELECT r.provision FROM learning_student_route r JOIN student_profile s ON s.id=r.student_id
                    WHERE r.student_id=$1 AND r.remote FOR KEY SHARE OF s
                    """, gate);
                route.Parameters.AddWithValue(student);
                if (await route.ExecuteScalarAsync(token) is not bool provision)
                {
                    await Results.Json(new { success = false, code = "VOCAB_STUDENT_NOT_FOUND",
                        message = "Student was not found." }, statusCode: 404).ExecuteAsync(context);
                    return;
                }
                if (provision)
                {
                    using var response = await provider.SendAsync(HttpMethod.Put, $"learners/{student:D}", null, destination, token);
                    if (!response.IsSuccessStatusCode) throw new LearningProviderUnavailableException();
                    await using var done = new NpgsqlCommand("UPDATE learning_student_route SET provision=false WHERE student_id=$1 AND provision", gate);
                    done.Parameters.AddWithValue(student);
                    await done.ExecuteNonQueryAsync(token);
                }
            }
            else
            {
                // Plan and question IDs are owned by Lexarbor. A deleted identity can still be there until acknowledgement.
                await using var pending = new NpgsqlCommand("SELECT EXISTS (SELECT FROM learning_delete_outbox)", gate);
                if (await pending.ExecuteScalarAsync(token) is true) throw new LearningProviderUnavailableException();
            }
            await provider.ForwardAsync(context, destination);
            await transaction.CommitAsync(token);
        }
        catch (Exception error) when (!context.Response.HasStarted && !token.IsCancellationRequested
            && error is HttpRequestException or OperationCanceledException or LearningProviderUnavailableException or NpgsqlException)
        {
            await Results.Json(new { success = false, code = "VOCAB_LEARNING_UNAVAILABLE",
                message = "Vocabulary learning is temporarily unavailable." }, statusCode: 503).ExecuteAsync(context);
        }
    }
}
