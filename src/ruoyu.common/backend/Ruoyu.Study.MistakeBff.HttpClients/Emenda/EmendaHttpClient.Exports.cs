using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Ruoyu.Study.MistakeBff.HttpClients.Emenda;

public enum ExamExportAction { Options, Start, Status, Cancel, File }
public sealed record ExamExportRequest(string Mode, int? Revision, Guid RequestKey);

public sealed record ExamExportCall(Guid Binding, ExamExportAction Action, Guid? Job = null, ExamExportRequest? Input = null)
{
    public static Guid Session(ClaimsPrincipal user)
    {
        var account = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(account)) return Guid.Empty;
        var session = user.FindFirst("sid")?.Value ?? user.FindFirst(ClaimTypes.Sid)?.Value;
        return new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { account, session }))).AsSpan(0, 16));
    }

    private sealed record Choices(int? Published, int? Draft, bool Compilation, string[] Omissions);
    private sealed record Receipt(Guid JobId, string Mode, int? Revision);
    private sealed record Status(Guid JobId, string Mode, int? Revision, string State, int Progress, int Total,
        DateTime ExpiresAt, string? Failure, bool Retryable, int? Length, string? Sha256);

    internal static bool Allowed(string mode, int? revision, bool teacher) => mode switch
    {
        "compilation" => revision == null,
        "published" => revision > 0,
        "draft" => teacher && revision > 0,
        _ => false
    };

    internal static object Project(ExamExportCall call, bool teacher, JsonElement data, JsonSerializerOptions wire)
    {
        switch (call.Action)
        {
            case ExamExportAction.Options when data.Deserialize<Choices>(wire) is { Omissions: not null } choices &&
                choices.Published is not <= 0 && choices.Draft is not <= 0 &&
                (!choices.Compilation || choices.Published == null && choices.Omissions.Length > 0):
                return choices with { Draft = teacher ? choices.Draft : null };
            case ExamExportAction.Start when data.Deserialize<Receipt>(wire) is { } receipt &&
                receipt.JobId != Guid.Empty && receipt.Mode == call.Input?.Mode && receipt.Revision == call.Input?.Revision:
                return receipt;
            case ExamExportAction.Status or ExamExportAction.Cancel when data.Deserialize<Status>(wire) is { } status &&
                status.JobId == call.Job && Allowed(status.Mode, status.Revision, teacher) &&
                status.State is "queued" or "rendering" or "ready" or "cancelled" or "failed" or "expired" &&
                status.Total > 0 && status.Progress >= 0 && status.Progress <= status.Total &&
                (status.State != "ready" || status.Length is > 0 and <= 134217728 && status.Sha256 is { Length: 64 } &&
                    status.Sha256.All(char.IsAsciiHexDigitLower)):
                return status;
            default: throw new JsonException();
        }
    }
}

public sealed partial class EmendaHttpClient
{
    private (HttpMethod, string) ExportRoute(ExamExportCall export, bool teacher)
    {
        if (!options.ExamExportsEnabled) throw Failure(503, "EXAM_EXPORT_DISABLED");
        Id(export.Binding);
        var path = $"exports/{export.Binding:D}";
        if (export.Action == ExamExportAction.Start && export.Input is { } input && export.Job == null)
        {
            Id(input.RequestKey);
            RequireValidRequest(ExamExportCall.Allowed(input.Mode, input.Revision, teacher));
            return (HttpMethod.Post, path);
        }
        RequireValidRequest(export.Input == null);
        if (export.Action == ExamExportAction.Options && export.Job == null) return (HttpMethod.Get, path + "/options");
        Id(export.Job ?? Guid.Empty);
        path += $"/{export.Job:D}";
        return export.Action switch
        {
            ExamExportAction.Status => (HttpMethod.Get, path),
            ExamExportAction.Cancel => (HttpMethod.Delete, path),
            ExamExportAction.File => (HttpMethod.Get, path + "/file"),
            _ => throw Failure(400, "EMENDA_INVALID_REQUEST")
        };
    }
}
