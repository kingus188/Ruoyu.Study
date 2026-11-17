using System.Security.Cryptography;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Ruoyu.Study.MistakeBff.HttpClients;
using Ruoyu.Study.MistakeBff.HttpClients.Emenda;

namespace Ruoyu.Study.PortalAuthBff.Shared.Emenda;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class EmendaControllerBase(IEmendaHttpClient client, EmendaServiceOptions options) : ControllerBase
{
    protected IEmendaHttpClient EmendaClient => client;
    protected bool EmendaEnabled => options.Enabled;

    protected async Task<IActionResult> ExecuteEmendaAsync(Func<Task<IActionResult>> operation, CancellationToken ct)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        if (!EmendaEnabled) return Failure(503, "EMENDA_UNAVAILABLE");
        if (Request.Query["studentId"].Count > 1) return Failure(400, "EMENDA_INVALID_REQUEST");
        try { return await operation(); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (EmendaResourceException error) { return Failure(error.StatusCode, error.ErrorCode); }
        catch (EmendaFailureException error) { return Failure(error.StatusCode, error.ErrorCode); }
        catch (BadHttpRequestException error) { return Failure(error.StatusCode, "EMENDA_INVALID_REQUEST"); }
        catch (InvalidDataException) { return Failure(400, "EMENDA_INVALID_REQUEST"); }
    }

    protected async Task<EmendaJob> RequireJobAsync(Guid id, string studentId, CancellationToken ct)
    {
        var job = await client.GetJobAsync(id, ct);
        if (job.Id != id || !string.Equals(job.StudentId, studentId, StringComparison.OrdinalIgnoreCase))
            throw new EmendaResourceException(403, "EMENDA_FORBIDDEN");
        return job;
    }

    protected static EmendaQuestionView RequireQuestion(IEnumerable<EmendaQuestionView> questions, Guid id)
    {
        var question = questions.SingleOrDefault(view => view.Question.Id == id);
        return question ?? throw new EmendaResourceException(404, "EMENDA_NOT_FOUND");
    }

    protected async Task<MistakeItemDto> RequireMistakeAsync(EmendaJob job, Guid questionId, CancellationToken ct)
    {
        var question = RequireQuestion(job.Questions, questionId);
        if (question.ItemId is not { } itemId || question.ItemDeleted)
            throw new EmendaResourceException(404, "EMENDA_NOT_FOUND");
        var item = await client.GetMistakeAsync(itemId, ct);
        if (item is null) throw new EmendaResourceException(404, "EMENDA_NOT_FOUND");
        if (!Guid.TryParse(item.Id, out var actualItem) || actualItem != itemId ||
            !string.Equals(item.StudentId, job.StudentId, StringComparison.OrdinalIgnoreCase) ||
            !Guid.TryParse(item.QuestionId, out var actualQuestion) || actualQuestion != questionId ||
            item.SourceUploadId != $"extract:{job.Id:N}" || item.Subject != question.Question.Subject)
            throw new EmendaResourceException(502, "EMENDA_INVALID_RESPONSE");
        return item;
    }

    protected async Task<EmendaSnapshot> RequireVersionAsync(EmendaJob job, int version, CancellationToken ct)
    {
        if (version < 1 || version > job.Version) throw new EmendaResourceException(404, "EMENDA_NOT_FOUND");
        return await client.GetVersionAsync(job.Id, version, ct);
    }

    protected IActionResult VerifiedImage(EmendaImage image, long expectedLength, string expectedHash, string contentType)
    {
        if (image.Bytes.LongLength != expectedLength || image.ContentType != contentType ||
            !string.Equals(Convert.ToHexStringLower(SHA256.HashData(image.Bytes)), expectedHash, StringComparison.Ordinal))
            throw new EmendaResourceException(502, "EMENDA_INVALID_IMAGE");
        return File(image.Bytes, contentType);
    }

    protected ObjectResult Failure(int status, string code) => StatusCode(status, new { success = false, errorCode = code });
}
