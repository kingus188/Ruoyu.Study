using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public sealed partial class EmendaHttpClient : IEmendaHttpClient
{
    private readonly HttpClient http;
    private readonly EmendaServiceOptions options;
    private readonly EmendaStudentAssertionSigner signer;

    public EmendaHttpClient(HttpClient http, EmendaServiceOptions options, EmendaStudentAssertionSigner signer)
    {
        this.http = http;
        this.options = options;
        this.signer = signer;
        options.Validate();
        http.DefaultRequestHeaders.Clear();
    }

    public const int MaxUploadImages = 30;
    private const string Extractions = "api/intake/extractions";
    private const int JsonLimit = 8 * 1024 * 1024;
    private const int SourceLimit = 15 * 1024 * 1024;
    private const int CropLimit = 64 * 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<List<EmendaJob>> ListJobsAsync(string studentId, int page, CancellationToken ct = default)
    {
        Student(studentId); RequireValidRequest(page is >= 1 and <= 100000);
        var jobs = await ReadAsync<List<EmendaJob>>(HttpMethod.Get, $"{Extractions}?studentId={Uri.EscapeDataString(studentId)}&page={page}", null, ct);
        RequireValidResponse(jobs.Count <= 20 && jobs.Select(j => j.Id).Distinct().Count() == jobs.Count);
        foreach (var job in jobs) { EmendaWireValidation.Job(job); RequireValidResponse(job.StudentId == studentId); }
        return jobs.Select(job => job.WithPortalImages(list: true)).ToList();
    }

    public async Task<EmendaJob> GetJobAsync(Guid id, CancellationToken ct = default)
    {
        Id(id);
        var job = await ReadAsync<EmendaJob>(HttpMethod.Get, $"{Extractions}/{id:D}", null, ct);
        EmendaWireValidation.Job(job); RequireValidResponse(job.Id == id); return job.WithPortalImages();
    }

    private sealed record AdjustmentReceipt(Guid JobId, string StudentId, Guid QuestionId, Guid ItemId, Guid RequestKey, string Status);

    public async Task<string> AdjustQuestionAsync(EmendaJob job, EmendaQuestionView target, int expectedVersion, Guid key, string instruction, CancellationToken ct)
    {
        var questionId = target.Question.Id;
        var receipt = await ReadAsync<AdjustmentReceipt>(HttpMethod.Post, $"{Extractions}/{job.Id:D}/questions/{questionId:D}/adjustment-requests",
            JsonContent.Create(new { requestKey = key, expectedVersion, itemId = target.ItemId, instruction }), ct, checkResponse: response =>
            {
                if ((int)response.StatusCode is 404 or 405 or 501) throw Failure(503, "EMENDA_ADJUST_UNAVAILABLE");
                if (response.IsSuccessStatusCode) RequireValidResponse(response.StatusCode == System.Net.HttpStatusCode.Accepted);
            });
        RequireValidResponse(receipt.JobId == job.Id && receipt.StudentId == job.StudentId && receipt.QuestionId == questionId &&
            receipt.ItemId == target.ItemId && receipt.RequestKey == key && receipt.Status is "Queued" or "Running" or "Succeeded" or "Failed");
        return receipt.Status;
    }

    private sealed record ReanalysisReceipt(Guid JobId, string StudentId, Guid RequestKey, string Status);

    public async Task<string> ReanalyzeAsync(EmendaJob job, int expectedVersion, Guid requestKey, string instruction, int[] allowedSubjects, CancellationToken ct)
    {
        if (!options.TaskReanalysisEnabled) throw Failure(503, "EMENDA_UNAVAILABLE");
        var receipt = await ReadAsync<ReanalysisReceipt>(HttpMethod.Post, $"{Extractions}/{job.Id:D}/reanalysis-requests",
            JsonContent.Create(new { expectedVersion, requestKey, instruction, allowedSubjects }), ct, checkResponse: response =>
            {
                if ((int)response.StatusCode is 404 or 405 or 501) throw Failure(503, "EMENDA_REANALYSIS_UNAVAILABLE");
                if ((int)response.StatusCode == 403) throw Failure(403, "EMENDA_SUBJECT_FORBIDDEN");
                if ((int)response.StatusCode == 422) throw Failure(422, "EMENDA_INVALID_HINT");
                if (response.IsSuccessStatusCode) RequireValidResponse(response.StatusCode == System.Net.HttpStatusCode.Accepted);
            });
        RequireValidResponse(receipt.JobId == job.Id && receipt.StudentId == job.StudentId && receipt.RequestKey == requestKey &&
            receipt.Status is "Queued" or "Running" or "Succeeded" or "Failed");
        return receipt.Status;
    }

    internal sealed record RemovalReceipt(Guid JobId, string StudentId, Guid QuestionId, Guid ItemId, int Version, bool CleanupComplete, bool JobDeleted = false, bool JobArchived = false);

    public async Task<(bool JobArchived, bool JobDeleted)> RemoveMistakeAsync(EmendaJob job, EmendaQuestionView target, CancellationToken ct)
    {
        if (target.ItemId is not Guid itemId) throw Failure(409, "EMENDA_REVIEW_REJECTED");
        var questionId = target.Question.Id;
        var receipt = await ReadAsync<RemovalReceipt>(HttpMethod.Post, $"{Extractions}/{job.Id:D}/questions/{questionId:D}/remove-mistake",
            JsonContent.Create(new { expectedVersion = job.Version, itemId, expectedReviewStatus = (int)MistakeReviewStatus.PendingReview }), ct, checkResponse: response =>
            {
                if ((int)response.StatusCode is 404 or 405 or 501) throw Failure(503, "EMENDA_REMOVE_UNAVAILABLE");
                if (response.IsSuccessStatusCode) RequireValidResponse(response.StatusCode == System.Net.HttpStatusCode.OK);
            });
        RequireValidResponse(receipt.JobId == job.Id && receipt.StudentId == job.StudentId && receipt.QuestionId == questionId &&
            receipt.ItemId == target.ItemId && receipt.Version == job.Version + 1 && receipt.CleanupComplete);
        return (receipt.JobArchived, receipt.JobDeleted);
    }

    public async Task<EmendaJob> UploadAsync(string studentId, IReadOnlyList<IFormFile> images, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested(); Student(studentId); EnsureEnabled();
        if (!options.CanUpload) throw Failure(503, "EMENDA_UNAVAILABLE");
        RequireValidRequest(images is { Count: >= 1 and <= MaxUploadImages });
        using var budget = Budget(ct, 120);
        using var form = new MultipartFormDataContent();
        try
        {
            foreach (var image in images)
            {
                RequireValidRequest(image != null && image.Length is > 0 and <= SourceLimit);
                RequireValidRequest(image.ContentType is "image/png" or "image/jpeg");
                var part = new EmendaFormFileContent(image);
                part.Headers.ContentType = new MediaTypeHeaderValue(image.ContentType);
                form.Add(part, "images", image.ContentType == "image/png" ? "image.png" : "image.jpg");
            }
            // Learner uploads wait in AwaitingStart until the learner starts analysis from the task list.
            var summary = await ReadAsync<JsonElement>(HttpMethod.Post, Extractions + "/images?start=manual", form, budget.Token, signer.Sign(studentId));
            return await AdmittedJobAsync(summary, studentId, budget.Token);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw new OperationCanceledException(ct); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (IOException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
    }

    public async Task<EmendaJob> SubmitPagesAsync(string studentId, Guid[] pages, CancellationToken ct = default)
    {
        Student(studentId);
        EnsureEnabled();
        if (!options.CanUpload) throw Failure(503, "EMENDA_UNAVAILABLE");
        RequireValidRequest(pages is { Length: >= 1 and <= 60 } && !pages.Contains(Guid.Empty));
        using var body = JsonContent.Create(new { pages });
        var summary = await ReadAsync<JsonElement>(HttpMethod.Post, Extractions + "/images?start=manual", body, ct, signer.Sign(studentId));
        return await AdmittedJobAsync(summary, studentId, ct);
    }

    private async Task<EmendaJob> AdmittedJobAsync(JsonElement summary, string studentId, CancellationToken ct)
    {
        RequireValidResponse(summary.ValueKind == JsonValueKind.Object
            && summary.EnumerateObject().Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() == summary.EnumerateObject().Count());
        RequireValidResponse(summary.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String && id.TryGetGuid(out var admitted) && admitted != Guid.Empty);
        RequireValidResponse(summary.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.String
            && status.GetString() is "Staging" or "AwaitingStart" or "Queued" or "Running" or "Succeeded" or "Failed");
        var job = await GetJobAsync(id.GetGuid(), ct);
        RequireValidResponse(job.StudentId == studentId);
        return job;
    }

    public async Task<EmendaJob> StartAsync(Guid id, CancellationToken ct = default)
    {
        Id(id);
        // The caller has just read the job, so a missing route means an Emenda older than emenda-extraction-v16.
        var job = await ReadAsync<EmendaJob>(HttpMethod.Post, $"{Extractions}/{id:D}/start", null, ct, checkResponse: response =>
        {
            if ((int)response.StatusCode is 404 or 405 or 501) throw Failure(503, "EMENDA_START_UNAVAILABLE");
        });
        EmendaWireValidation.Job(job); RequireValidResponse(job.Id == id); return job.WithPortalImages();
    }

    public async Task<EmendaJob> RetryAsync(Guid id, Guid requestKey, CancellationToken ct = default)
    {
        Id(id); Id(requestKey);
        var job = await ReadAsync<EmendaJob>(HttpMethod.Post, $"{Extractions}/{id:D}/retry", JsonContent.Create(new { requestKey }), ct);
        EmendaWireValidation.Job(job); RequireValidResponse(job.Id == id); return job.WithPortalImages();
    }

    public async Task<EmendaImage> ReadSourceAsync(Guid job, Guid source, CancellationToken ct = default)
    {
        Id(job); Id(source);
        using var budget = Budget(ct, 60);
        try
        {
            var metadata = (await GetJobAsync(job, budget.Token)).Sources.SingleOrDefault(s => s.Id == source);
            if (metadata == null) throw Failure(404, "EMENDA_NOT_FOUND");
            return await ReadImageAsync($"{Extractions}/{job:D}/sources/{source:D}", metadata.ContentType, metadata.Length, metadata.Sha256, SourceLimit, ct, budget.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
    }

    public async Task<EmendaImage> ReadCropAsync(Guid job, Guid question, int version, int index, CancellationToken ct = default)
    {
        Id(job); Id(question); RequireValidRequest(version > 0 && index is >= 0 and < 32);
        using var budget = Budget(ct, 60);
        try
        {
            var current = await GetJobAsync(job, budget.Token);
            if (current.Version != version) throw Failure(404, "EMENDA_NOT_FOUND");
            var view = current.Questions.SingleOrDefault(q => q.Question.Id == question);
            if (view == null || index >= view.Images.Count) throw Failure(404, "EMENDA_NOT_FOUND");
            var crop = view.Images[index];
            return await ReadImageAsync($"{Extractions}/{job:D}/questions/{question:D}/images/{version}/{index}", "image/png", crop.Length, crop.Sha256, CropLimit, ct, budget.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
    }

    public async Task<EmendaImage> ReadSourceVariantAsync(Guid job, Guid source, string size, CancellationToken ct = default)
    {
        Id(job); Id(source);
        var variant = Variant(size);
        using var budget = Budget(ct, 60);
        return await ReadDisplayAsync($"{Extractions}/{job:D}/sources/{source:D}?size={variant}", variant, ct, budget.Token);
    }

    public async Task<EmendaImage> ReadCropVariantAsync(Guid job, Guid question, int version, int index, string size, CancellationToken ct = default)
    {
        Id(job); Id(question); RequireValidRequest(version > 0 && index is >= 0 and < 32);
        var variant = Variant(size);
        using var budget = Budget(ct, 60);
        return await ReadDisplayAsync($"{Extractions}/{job:D}/questions/{question:D}/images/{version}/{index}?size={variant}", variant, ct, budget.Token);
    }

    public async Task<EmendaImage> ReadMistakeImageAsync(Guid item, int index, string size, CancellationToken ct = default)
    {
        Id(item); RequireValidRequest(index is >= 0 and < 256);
        var normalized = EmendaImageSize.Normalize(size);
        RequireValidRequest(normalized != null);
        using var budget = Budget(ct, 60);
        return await ReadDisplayAsync($"api/mistakes/{item:D}/images/{index}?size={normalized}", normalized!, ct, budget.Token);
    }

    private static string Variant(string size)
    {
        var normalized = EmendaImageSize.Normalize(size);
        RequireValidRequest(normalized is not null and not EmendaImageSize.Full);
        return normalized!;
    }

    // Variants are caches without a recorded digest: they are bounded, typed and signature-checked instead.
    private async Task<EmendaImage> ReadDisplayAsync(string path, string size, CancellationToken caller, CancellationToken ct)
    {
        EnsureEnabled(); caller.ThrowIfCancellationRequested();
        using var request = Request(HttpMethod.Get, path, null);
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode) throw Status((int)response.StatusCode);
            var type = response.Content.Headers.ContentType?.MediaType;
            RequireValidResponse(response.StatusCode == System.Net.HttpStatusCode.OK
                && (size == EmendaImageSize.Full ? type is "image/jpeg" or "image/png" or "image/webp" : type == "image/jpeg"));
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var bytes = await BoundedAsync(stream, size == EmendaImageSize.Full ? CropLimit : EmendaImageSize.VariantLimit, ct, response.Content.Headers.ContentLength);
            RequireValidResponse(type switch
            {
                "image/png" => bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
                "image/webp" => bytes.Length >= 12 && bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) && bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8),
                _ => bytes.Length >= 3 && bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255
            });
            return new EmendaImage(bytes, type!);
        }
        catch (OperationCanceledException) when (caller.IsCancellationRequested) { throw new OperationCanceledException(caller); }
        catch (OperationCanceledException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (HttpRequestException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (IOException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
    }

    public async Task<MistakeItemDto?> GetMistakeAsync(Guid id, CancellationToken ct = default)
    {
        Id(id);
        MistakeItemDto item;
        try { item = await ReadAsync<MistakeItemDto>(HttpMethod.Get, $"api/mistakes/{id:D}", null, ct); }
        catch (EmendaFailureException ex) when (ex.StatusCode == 404) { return null; }
        RequireValidResponse(Guid.TryParse(item.Id, out var actual) && actual == id && !string.IsNullOrWhiteSpace(item.StudentId)
            && item.StudentId.Length <= 36 && item.Subject is >= 1 and <= 9 && item.Grade is >= 0 and <= 12
            && (int)item.ReviewStatus is >= 1 and <= 3
            && item.SourceKind == MistakeSourceKind.Extraction
            && item.SourceUploadId.StartsWith("extract:", StringComparison.Ordinal)
            && Guid.TryParseExact(item.SourceUploadId[8..], "N", out var source) && source != Guid.Empty);
        var images = MistakeImages.ForDisplay(item);
        RequireValidResponse(item.Content.Images.Count <= images.Count);
        for (var i = 0; i < item.Content.Images.Count; i++)
        {
            var image = item.Content.Images[i];
            var links = images[i];
            image.DisplayUrl = links.DisplayUrl;
            image.ThumbnailUrl = links.ThumbnailUrl;
            image.DetailUrl = links.DetailUrl;
            image.FullscreenUrl = links.FullscreenUrl;
            image.OriginalUrl = links.OriginalUrl;
        }
        return item;
    }

    public async Task<ReviewMistakeItemResult> ReviewAsync(Guid job, Guid question, int expectedVersion, Guid item, int reviewStatus, string reviewerId, string? returnReason, CancellationToken ct = default)
    {
        Id(job); Id(question); Id(item); RequireValidRequest(expectedVersion > 0 && reviewStatus is 2 or 3);
        RequireValidRequest(!string.IsNullOrWhiteSpace(reviewerId) && reviewerId.Length <= 36
            && (returnReason?.Length ?? 0) <= 2000 && (reviewStatus != 3 || !string.IsNullOrWhiteSpace(returnReason)));
        var result = await ReadAsync<ReviewMistakeItemResult>(HttpMethod.Post, $"{Extractions}/{job:D}/questions/{question:D}/review",
            JsonContent.Create(new { expectedVersion, itemId = item, reviewStatus, reviewerId, returnReason }), ct);
        if (!result.Success) throw Failure(409, "EMENDA_REVIEW_FAILED");
        RequireValidResponse(!string.IsNullOrWhiteSpace(result.StudentId) && result.StudentId.Length <= 36
            && result.SourceUploadId == $"extract:{job:N}");
        result.ErrorMessage = "";
        return result;
    }

    private async Task<T> ReadAsync<T>(HttpMethod method, string path, HttpContent? content, CancellationToken ct, string? assertion = null, Action<HttpResponseMessage>? checkResponse = null)
    {
        EnsureEnabled(); ct.ThrowIfCancellationRequested();
        using var budget = Budget(ct, method == HttpMethod.Get ? 30 : 120);
        using var request = Request(method, path, content);
        if (assertion != null) request.Headers.Add("X-Emenda-Student-Assertion", assertion);
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, budget.Token);
            checkResponse?.Invoke(response);
            if (!response.IsSuccessStatusCode) throw Status((int)response.StatusCode);
            RequireValidResponse(response.StatusCode == System.Net.HttpStatusCode.OK || (method == HttpMethod.Post && response.StatusCode == System.Net.HttpStatusCode.Accepted));
            RequireValidResponse(response.Content.Headers.ContentType?.MediaType == "application/json");
            await using var stream = await response.Content.ReadAsStreamAsync(budget.Token);
            var bytes = await BoundedAsync(stream, JsonLimit, budget.Token, response.Content.Headers.ContentLength);
            using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 64 });
            var envelope = document.RootElement;
            RequireValidResponse(envelope.ValueKind == JsonValueKind.Object && envelope.TryGetProperty("success", out var success) && success.ValueKind is JsonValueKind.True or JsonValueKind.False);
            RequireValidResponse(envelope.EnumerateObject().Select(p => p.Name).Distinct(StringComparer.Ordinal).Count() == envelope.EnumerateObject().Count());
            if (!envelope.GetProperty("success").GetBoolean()) throw Failure(502, "EMENDA_DEPENDENCY_FAILED");
            RequireValidResponse(envelope.TryGetProperty("data", out var data) && data.ValueKind != JsonValueKind.Null);
            return Deserialize<T>(envelope.GetProperty("data"));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw new OperationCanceledException(ct); }
        catch (OperationCanceledException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (HttpRequestException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (IOException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (JsonException) { throw Failure(502, "EMENDA_INVALID_RESPONSE"); }
    }

    private async Task<EmendaImage> ReadImageAsync(string path, string type, long length, string sha256, int limit, CancellationToken caller, CancellationToken ct)
    {
        EnsureEnabled(); caller.ThrowIfCancellationRequested();
        using var request = Request(HttpMethod.Get, path, null);
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode) throw Status((int)response.StatusCode);
            RequireValidResponse(response.StatusCode == System.Net.HttpStatusCode.OK && response.Content.Headers.ContentType?.MediaType == type);
            RequireValidResponse(response.Content.Headers.ContentLength is null || response.Content.Headers.ContentLength == length);
            await using var stream = await response.Content.ReadAsStreamAsync(ct);
            var bytes = await BoundedAsync(stream, limit, ct, length);
            RequireValidResponse(bytes.LongLength == length && Convert.ToHexStringLower(SHA256.HashData(bytes)) == sha256);
            RequireValidResponse(type == "image/png" ? bytes.AsSpan().StartsWith(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) : bytes.Length >= 3 && bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255);
            return new EmendaImage(bytes, type);
        }
        catch (OperationCanceledException) when (caller.IsCancellationRequested) { throw new OperationCanceledException(caller); }
        catch (OperationCanceledException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (HttpRequestException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (IOException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
    }

    private HttpRequestMessage Request(HttpMethod method, string path, HttpContent? content)
    {
        var request = new HttpRequestMessage(method, new Uri(new Uri(options.BaseUrl.TrimEnd('/') + "/"), path)) { Content = content };
        request.Headers.Add("X-Emenda-Api-Key", options.ApiKey);
        return request;
    }

    private void EnsureEnabled()
    {
        options.Validate();
        if (!options.Enabled) throw Failure(503, "EMENDA_UNAVAILABLE");
    }

    private static T Deserialize<T>(JsonElement element)
    {
        EmendaWireValidation.Shape(element, typeof(T));
        return element.Deserialize<T>(Json) ?? throw Failure(502, "EMENDA_INVALID_RESPONSE");
    }

    private static async Task<byte[]> BoundedAsync(Stream stream, int limit, CancellationToken ct, long? length = null)
    {
        if (length is long expected)
        {
            RequireValidResponse(expected >= 0 && expected <= limit);
            var bytes = new byte[(int)expected];
            // A declared length is a budget, never proof of a complete response.
            var read = await stream.ReadAtLeastAsync(bytes, bytes.Length, throwOnEndOfStream: false, ct);
            RequireValidResponse(read == bytes.Length && await stream.ReadAsync(new byte[1], ct) == 0);
            return bytes;
        }

        using var result = new MemoryStream();
        var buffer = System.Buffers.ArrayPool<byte>.Shared.Rent(Math.Min(limit, 65536));
        try
        {
            int read;
            while ((read = await stream.ReadAsync(buffer, ct)) != 0)
            {
                RequireValidResponse(result.Length + read <= limit);
                result.Write(buffer, 0, read);
            }
            return result.ToArray();
        }
        finally
        {
            System.Buffers.ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private static CancellationTokenSource Budget(CancellationToken ct, int seconds)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(ct);
        source.CancelAfter(TimeSpan.FromSeconds(seconds)); return source;
    }

    private static EmendaFailureException Status(int status) => status switch
    {
        400 => Failure(400, "EMENDA_INVALID_REQUEST"), 404 => Failure(404, "EMENDA_NOT_FOUND"),
        409 => Failure(409, "EMENDA_CONFLICT"), 413 => Failure(413, "EMENDA_TOO_LARGE"),
        415 => Failure(415, "EMENDA_UNSUPPORTED_IMAGE"), 503 => Failure(503, "EMENDA_UNAVAILABLE"),
        _ => Failure(502, "EMENDA_DEPENDENCY_FAILED")
    };
    private static void Id(Guid id) => RequireValidRequest(id != Guid.Empty);
    private static void Student(string id) => RequireValidRequest(EmendaStudentAssertionSigner.ValidStudent(id));
    private static void RequireValidRequest([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool condition) { if (!condition) throw Failure(400, "EMENDA_INVALID_REQUEST"); }
    internal static void RequireValidResponse([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool condition) { if (!condition) throw Failure(502, "EMENDA_INVALID_RESPONSE"); }
    private static EmendaFailureException Failure(int status, string code) => new(status, code);
}
