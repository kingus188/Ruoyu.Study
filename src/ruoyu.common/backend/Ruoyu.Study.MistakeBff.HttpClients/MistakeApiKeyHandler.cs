namespace Ruoyu.Study.MistakeBff.HttpClients;

/// <summary>
/// Attaches the per-caller Emenda product credential (X-Emenda-Api-Key) to
/// every Mistake request when the deployment configures one. Emenda running
/// in standalone product mode authenticates callers with this header instead
/// of validating portal user JWTs. An empty key attaches no header, so the
/// same client keeps working against the legacy in-repo Mistake service
/// (JWT caller trust) during the transition. The key value is never logged,
/// rewritten or replaced with caller-supplied input.
/// </summary>
public sealed class MistakeApiKeyHandler : DelegatingHandler
{
    public const string HeaderName = "X-Emenda-Api-Key";

    private readonly string _apiKey;

    public MistakeApiKeyHandler(string apiKey)
    {
        _apiKey = apiKey ?? throw new ArgumentNullException(nameof(apiKey));
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(_apiKey))
        {
            request.Headers.TryAddWithoutValidation(HeaderName, _apiKey);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
