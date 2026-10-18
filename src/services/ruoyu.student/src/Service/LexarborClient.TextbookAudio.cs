using System.Text.Json;

namespace Ruoyu.Study.Student.Service;

public sealed partial class LexarborClient
{
    private static readonly JsonSerializerOptions TextbookJsonOptions = new(JsonSerializerDefaults.Web)
    { NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.Strict };

    public async Task<TextbookAudioPage> GetTextbookAudioPageAsync(string bookId, string unitId, int page, int size,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(bookId) || string.IsNullOrWhiteSpace(unitId) || page < 1 || size is < 1 or > 100)
            throw new TextbookAudioException(400);
        bookId = bookId.Trim(); unitId = unitId.Trim();
        var result = await GetTextbookAudioAsync<TextbookAudioPage>(TextbookPath(bookId, unitId)
            + $"?page={page}&size={size}", cancellationToken).ConfigureAwait(false);
        var expected = Math.Max(0L, Math.Min(size, (long)result.TotalCount - ((long)page - 1) * size));
        if (result.Items is null || result.TotalCount < 0 || result.TotalPage != ((long)result.TotalCount + size - 1) / size
            || result.Items.Count != expected || result.Items.Any(item => item is null
                || string.IsNullOrWhiteSpace(item.Id) || item.BookId != bookId || item.UnitId != unitId
                || string.IsNullOrWhiteSpace(item.Title) || item.DisplayOrder < 0
                || !double.IsFinite(item.DurationSeconds) || item.DurationSeconds <= 0
                || string.IsNullOrWhiteSpace(item.Version)))
            throw new TextbookAudioException(503);
        return result;
    }

    public async Task<TextbookAudioPlayback> GetTextbookAudioPlaybackAsync(string bookId, string unitId, string trackId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(bookId) || string.IsNullOrWhiteSpace(unitId) || string.IsNullOrWhiteSpace(trackId))
            throw new TextbookAudioException(400);
        bookId = bookId.Trim(); unitId = unitId.Trim(); trackId = trackId.Trim();
        var result = await GetTextbookAudioAsync<TextbookAudioPlayback>(TextbookPath(bookId, unitId)
            + "/" + EscapeSegment(trackId) + "/playback", cancellationToken).ConfigureAwait(false);
        if (result.TrackId != trackId || !Uri.TryCreate(result.Url, UriKind.Absolute, out var url)
            || url.Scheme is not ("http" or "https") || result.ExpiresAt.Offset != TimeSpan.Zero)
            throw new TextbookAudioException(503);
        return result;
    }

    private static string TextbookPath(string bookId, string unitId) =>
        "api/vocabulary-books/" + EscapeSegment(bookId) + "/units/" + EscapeSegment(unitId) + "/audio-tracks";

    private async Task<T> GetTextbookAudioAsync<T>(string path, CancellationToken cancellationToken) where T : class
    {
        var baseUrl = (_options.BaseUrl ?? string.Empty).TrimEnd('/');
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new TextbookAudioException(503);
        using var transport = _textbookClients?.CreateClient("LexarborTextbookAudio");
        var client = transport ?? _httpClient;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (client.Timeout != Timeout.InfiniteTimeSpan) deadline.CancelAfter(client.Timeout);
        try
        {
            using var response = await client.GetAsync(baseUrl + "/" + path, HttpCompletionOption.ResponseHeadersRead,
                deadline.Token).ConfigureAwait(false);
            var status = (int)response.StatusCode;
            if (status != 200)
                throw new TextbookAudioException(status is 404 or 422 or 429 ? status : 503,
                    status == 429 ? BoundedRetryAfter(response) : null);
            await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token).ConfigureAwait(false);
            var envelope = await JsonSerializer.DeserializeAsync<LexarborEnvelope<T>>(stream, TextbookJsonOptions, deadline.Token).ConfigureAwait(false);
            return envelope is { Success: true, Data: not null } ? envelope.Data : throw new TextbookAudioException(503);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { throw new TextbookAudioException(503); }
        catch (HttpRequestException) { cancellationToken.ThrowIfCancellationRequested(); throw new TextbookAudioException(503); }
        catch (IOException) { cancellationToken.ThrowIfCancellationRequested(); throw new TextbookAudioException(503); }
        catch (JsonException) { cancellationToken.ThrowIfCancellationRequested(); throw new TextbookAudioException(503); }
    }

    private static int? BoundedRetryAfter(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Retry-After", out var values)) return null;
        var headers = values.ToArray();
        if (headers.Length != 1 || !System.Net.Http.Headers.RetryConditionHeaderValue.TryParse(headers[0], out var retry)) return null;
        var seconds = retry?.Delta?.TotalSeconds ?? (retry?.Date - DateTimeOffset.UtcNow)?.TotalSeconds;
        return seconds is > 0 and <= 86400 ? (int)Math.Ceiling(seconds.Value) : null;
    }
}
