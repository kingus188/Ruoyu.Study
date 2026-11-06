using System.Net;
using System.Security.Claims;
using SignaCore.Client.AspNetCore;

namespace Ruoyu.Study.AdminConsole.Testing;

internal sealed record RecordedRequest(HttpMethod Method, string Path, string Query, string? Body, IReadOnlyDictionary<string, string> Headers);

/// <summary>An upstream service faked at the HTTP boundary: records each request and answers through <see cref="Respond"/>.</summary>
internal sealed class RecordingHandler : HttpMessageHandler
{
    private readonly List<RecordedRequest> _requests = [];

    public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = _ => new HttpResponseMessage(HttpStatusCode.InternalServerError);

    public IReadOnlyList<RecordedRequest> Requests { get { lock (_requests) return _requests.ToList(); } }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        var headers = request.Headers.ToDictionary(h => h.Key, h => string.Join(",", h.Value), StringComparer.OrdinalIgnoreCase);
        lock (_requests) _requests.Add(new RecordedRequest(request.Method, request.RequestUri!.AbsolutePath, request.RequestUri.Query, body, headers));
        return Respond(request);
    }
}

/// <summary>A SignaCore ticket store holding one live administrator session under <see cref="Key"/>.</summary>
internal sealed class OneSessionTicketStore : ITicketStore
{
    public const string Key = "test-session";
    public const string AccessToken = "admin-access-token-canary";

    public Task<string?> StoreAsync(SignaCoreSessionTicket ticket, CancellationToken cancellationToken) => Task.FromResult<string?>(null);

    public Task<SignaCoreSessionTicket?> RetrieveAsync(string key, CancellationToken cancellationToken)
        => Task.FromResult(key == Key
            ? new SignaCoreSessionTicket(new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "admin-1")], "test")),
                DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(10), AccessToken, "id-token")
            : null);

    public Task RemoveAsync(string key, CancellationToken cancellationToken) => Task.CompletedTask;

    public int RemoveExpired(CancellationToken cancellationToken) => 0;
}
