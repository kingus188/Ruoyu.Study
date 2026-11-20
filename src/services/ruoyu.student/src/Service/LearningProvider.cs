using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ruoyu.Study.Student.Service;

internal sealed class LearningProviderUnavailableException : Exception;

/// <summary>Only the learning key and the durable handoff generation leave the Student boundary.</summary>
internal sealed class LearningProvider(IHttpClientFactory clients, IConfiguration config)
{
    internal static void Register(IServiceCollection services, string? connection)
    {
        services.AddSingleton(new LearningRoutingDatabase(connection ?? throw new InvalidOperationException("Student database connection is required.")));
        services.AddSingleton<LearningProvider>();
        services.AddHttpClient(nameof(LearningProvider), client => client.Timeout = TimeSpan.FromMinutes(6))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false })
            .RemoveAllLoggers();
    }

    internal async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, HttpContent? content,
        LearningDestination destination, CancellationToken ct)
    {
        var url = config["Lexarbor:BaseUrl"]?.TrimEnd('/') ?? "";
        var key = config["Lexarbor:Learning:ApiKey"] ?? "";
        if (!LexarborApiKey.IsValid(key) || !LexarborApiKey.IsAllowedEndpoint(url, config.GetValue<bool>("Lexarbor:AllowInsecureHttp")))
            throw new LearningProviderUnavailableException();
        using var request = new HttpRequestMessage(method, url + "/learning/v1/" + path);
        request.Content = content;
        request.Headers.Add(LexarborApiKey.HeaderName, key);
        request.Headers.Add("X-Learning-Store", destination.StoreId.ToString());
        if (destination.PendingOperation is Guid pending) request.Headers.Add("X-Learning-Pending", pending.ToString());
        if (destination.Generation is Guid generation)
            request.Headers.Add("X-Learning-Generation", generation.ToString());
        var response = await clients.CreateClient(nameof(LearningProvider)).SendAsync(request, ct);
        if (!response.Headers.TryGetValues("X-Learning-Store", out var stores)
            || !Guid.TryParse(stores.SingleOrDefault(), out var store) || store != destination.StoreId
            || response.StatusCode == HttpStatusCode.Conflict && response.Content.Headers.ContentType is null)
        {
            response.Dispose();
            throw new LearningProviderUnavailableException();
        }
        return response;
    }

    internal async Task ForwardAsync(HttpContext context, LearningDestination destination)
    {
        var req = context.Request;
        HttpContent? content = null;
        if (context.Features.Get<Microsoft.AspNetCore.Http.Features.IHttpRequestBodyDetectionFeature>()?.CanHaveBody
            ?? (req.ContentLength > 0 || req.Headers.ContainsKey("Transfer-Encoding")))
        {
            // Student owns the request stream. This HttpContent copies it without taking ownership.
            content = new RequestContent(req.Body, req.ContentLength);
            if (req.ContentType is not null) content.Headers.TryAddWithoutValidation("Content-Type", req.ContentType);
        }
        using var response = await SendAsync(new HttpMethod(req.Method),
            req.Path.ToUriComponent().TrimStart('/') + req.QueryString.ToUriComponent(), content, destination, context.RequestAborted);
        context.Response.StatusCode = (int)response.StatusCode;
        context.Response.ContentType = response.Content.Headers.ContentType?.ToString();
        context.Response.Headers.CacheControl = "no-store";
        await response.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
    }

    private sealed class RequestContent(Stream source, long? length) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => source.CopyToAsync(stream);
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken ct) =>
            source.CopyToAsync(stream, ct);
        protected override bool TryComputeLength(out long size) { size = length ?? 0; return length.HasValue; }
    }
}

internal sealed record LearningDestination(Guid StoreId, Guid? Generation, Guid? PendingStudent, Guid? PendingOperation, bool HistoryRetired);
internal sealed class LearningRoutingDatabase(string connection)
{
    internal NpgsqlConnection Open() => new(new NpgsqlConnectionStringBuilder(connection)
        { ApplicationName = "Student learning request gate" }.ConnectionString);

    internal static async Task<LearningDestination?> AcquireAsync(NpgsqlConnection gate, CancellationToken ct)
    {
        await using var acquire = new NpgsqlCommand("SELECT pg_advisory_xact_lock_shared(72786553492055144)", gate);
        await acquire.ExecuteNonQueryAsync(ct);
        await using var command = new NpgsqlCommand("SELECT store_id,generation,pending_student,pending_operation, to_regclass('public.learning_history_retirement') IS NOT NULL FROM learning_destination", gate);
        await using var rows = await command.ExecuteReaderAsync(ct);
        return await rows.ReadAsync(ct) ? new(rows.GetGuid(0),rows.IsDBNull(1) ? null : rows.GetGuid(1),
            rows.IsDBNull(2) ? null : rows.GetGuid(2), rows.IsDBNull(3) ? null : rows.GetGuid(3), rows.GetBoolean(4)) : null;
    }
}
