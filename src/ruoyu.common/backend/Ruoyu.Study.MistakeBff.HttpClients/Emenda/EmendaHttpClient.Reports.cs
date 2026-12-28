using System.Net.Http.Json;
using System.Text.Json;

namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public enum ExamReportAction { Published, History, Draft, Save, Preview, Publish, Export }
public sealed record ExamDraftEdit(int ExpectedRevision, Guid RequestKey, int FormatVersion, string Body, string Reason);
public sealed record ExamPublish(int ExpectedRevision, int? ExpectedPublished, string Fingerprint, Guid RequestKey);
public sealed record ExamReportCall(Guid Student, Guid Exam, int Subject, Guid? Teacher, ExamReportAction Action,
    int? Revision = null, ExamDraftEdit? Edit = null, ExamPublish? Publication = null, ExamExportCall? Export = null);

public sealed partial class EmendaHttpClient
{
    public async Task<EmendaCollectionResponse> ReportAsync(ExamReportCall call, CancellationToken ct)
    {
        EnsureEnabled();
        Id(call.Student);
        Id(call.Exam);
        RequireValidRequest(call.Subject is >= 1 and <= 9 && call.Teacher != Guid.Empty &&
            (call.Teacher.HasValue || call.Action is ExamReportAction.Published or ExamReportAction.History or ExamReportAction.Export) &&
            (call.Action == ExamReportAction.Export) == (call.Export != null) &&
            (call.Revision == null || call.Revision > 0 && call.Action is ExamReportAction.Published or ExamReportAction.Draft));
        var (method, resource) = call.Action switch
        {
            ExamReportAction.Published => (HttpMethod.Get, "published"),
            ExamReportAction.History => (HttpMethod.Get, "history"),
            ExamReportAction.Draft => (HttpMethod.Get, "draft"),
            ExamReportAction.Save when call.Edit != null => (HttpMethod.Put, "draft"),
            ExamReportAction.Preview => (HttpMethod.Get, "preview"),
            ExamReportAction.Publish when call.Publication != null => (HttpMethod.Post, "publish"),
            ExamReportAction.Export => ExportRoute(call.Export!, call.Teacher.HasValue),
            _ => throw Failure(400, "EMENDA_INVALID_REQUEST")
        };
        var actor = call.Teacher?.ToString("D") ?? "family";
        var path = $"api/exam-reports/{call.Student:D}/{call.Exam:D}/{call.Subject}/{resource}";
        var query = call.Revision == null ? "" : $"?revision={call.Revision}";
        using var request = Request(method, path + query, call.Action switch
        {
            ExamReportAction.Save => JsonContent.Create(call.Edit),
            ExamReportAction.Publish => JsonContent.Create(call.Publication),
            ExamReportAction.Export when call.Export!.Input != null => JsonContent.Create(call.Export.Input),
            _ => null
        });
        request.Headers.Add("X-Emenda-Report-Actor", actor);
        request.Headers.Add("X-Emenda-Student-Assertion", signer.Sign(call.Student.ToString("D"),
            $"exam-report:{method.Method}:{actor}", "/" + path));
        using var budget = Budget(ct, 60);
        try
        {
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, budget.Token);
            int status = (int)response.StatusCode;
            // The portal has already checked the current paper. An older or gated
            // renderer must leave its independent standard export available.
            if (call.Export?.Action == ExamExportAction.Options && status is 403 or 404)
                throw Failure(503, "EXAM_EXPORT_DISABLED");
            if (status is 401 or 403) throw Failure(403, "REPORT_ACCESS_DENIED");
            if (status >= 500) throw Failure(503, "EMENDA_UNAVAILABLE");
            if (!response.Headers.TryGetValues("X-Emenda-Report-Version", out var versions) || !versions.SequenceEqual(["1"]))
                throw Failure(503, "EXAM_REPORT_UNSUPPORTED");
            if (status == 200 && call.Export?.Action == ExamExportAction.File)
            {
                RequireValidResponse(response.Content.Headers.ContentType?.MediaType == "application/pdf");
                await using var file = await response.Content.ReadAsStreamAsync(budget.Token);
                var pdf = await BoundedAsync(file, 128 * 1024 * 1024, budget.Token, response.Content.Headers.ContentLength);
                RequireValidResponse(pdf.AsSpan().StartsWith("%PDF-"u8) && pdf.AsSpan(Math.Max(0, pdf.Length - 64)).IndexOf("%%EOF"u8) >= 0);
                return new(pdf, "application/pdf");
            }
            RequireValidResponse(response.Content.Headers.ContentType?.MediaType == "application/json");
            await using var stream = await response.Content.ReadAsStreamAsync(budget.Token);
            int limit = status == 200 ? 40 * 1024 * 1024 : 16 * 1024;
            var bytes = await BoundedAsync(stream, limit, budget.Token, response.Content.Headers.ContentLength);
            return ExamReportProjection.Read(call, status, bytes);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (HttpRequestException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (IOException) { throw Failure(503, "EMENDA_UNAVAILABLE"); }
        catch (JsonException) { throw Failure(502, "EMENDA_INVALID_RESPONSE"); }
    }
}
