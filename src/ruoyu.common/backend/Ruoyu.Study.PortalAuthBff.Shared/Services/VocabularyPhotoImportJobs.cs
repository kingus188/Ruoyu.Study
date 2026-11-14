using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ruoyu.Study.PortalAuthBff.Shared.Services;

/// <summary>Short-lived photo imports owned by a verified account and student in this portal instance.</summary>
public sealed class VocabularyPhotoImportJobs : IDisposable
{
    private const int MaxActive = 8;
    private const int MaxRetained = 256;
    private static readonly TimeSpan Retention = TimeSpan.FromHours(1);
    private readonly object _gate = new();
    private readonly Dictionary<Owner, Job> _jobs = new();
    private readonly IServiceScopeFactory _scopes;
    private readonly IHostApplicationLifetime _lifetime;
    private readonly ILogger<VocabularyPhotoImportJobs> _logger;
    private readonly Timer _cleanup;
    private int _active;

    public VocabularyPhotoImportJobs(IServiceScopeFactory scopes, IHostApplicationLifetime lifetime,
        ILogger<VocabularyPhotoImportJobs> logger)
    {
        _scopes = scopes;
        _lifetime = lifetime;
        _logger = logger;
        _cleanup = new Timer(_ => Prune(), null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
    }

    public readonly record struct Owner(string AccountId, string StudentId);
    public sealed record Selection([property: JsonRequired] int Key, string? Word, string? MeaningId, string? PartOfSpeech, string? Meaning);
    public sealed record Confirmation([property: JsonRequired] int Version, Selection[] Rows);
    public sealed record Status(Guid Id, int Version, string State, JsonArray? Candidates = null,
        string? Message = null, int Added = 0, int Failed = 0);

    private sealed class Job(Status status, CancellationToken stopping)
    {
        public Status Status { get; set; } = status;
        public CancellationTokenSource Cancellation { get; } = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        public DateTimeOffset? FinishedAt { get; set; }
        public Task? Canceling { get; set; }
    }

    public IActionResult Start(Owner owner, Func<IServiceProvider, CancellationToken, Task<IActionResult>> recognize,
        CancellationToken requestAborted)
    {
        lock (_gate)
        {
            requestAborted.ThrowIfCancellationRequested();
            PruneExpired();
            if (_jobs.TryGetValue(owner, out var existing) && existing.Status.State != "failed")
                return Result(existing.Status);
            if (_active >= MaxActive || (_jobs.Count >= MaxRetained && existing is null)) return Busy();

            var status = new Status(Guid.NewGuid(), 0, "recognizing");
            var job = new Job(status, _lifetime.ApplicationStopping);
            _jobs[owner] = job;
            Run(job, async (services, ct) =>
            {
                var result = await recognize(services, ct);
                if (Body(result)?["data"]?["candidates"] is not JsonArray candidates)
                    return status with { State = "failed", Message = Message(result, "拍照导入暂时不可用，请重试") };
                var rows = new JsonArray();
                foreach (var candidate in candidates.OfType<JsonObject>())
                {
                    var row = (JsonObject)candidate.DeepClone();
                    row["key"] = rows.Count;
                    rows.Add(row);
                }
                return status with { State = "ready", Candidates = rows };
            }, status with { State = "failed", Message = "拍照导入暂时不可用，请重试" });
            return Result(status);
        }
    }

    public IActionResult Get(Owner owner)
    {
        lock (_gate)
        {
            PruneExpired();
            return Result(_jobs.GetValueOrDefault(owner)?.Status);
        }
    }

    public IActionResult Close(Owner owner, Guid id)
    {
        lock (_gate)
        {
            if (!_jobs.TryGetValue(owner, out var job) || job.Status.Id != id) return Missing();
            if (job.Status.State == "adding") return Result(job.Status);
            _jobs.Remove(owner);
            if (job.FinishedAt is null) job.Canceling = job.Cancellation.CancelAsync();
            return Result(null);
        }
    }

    public IActionResult Confirm(Owner owner, Guid id, Confirmation confirmation,
        Func<IServiceProvider, JsonObject, CancellationToken, Task<IActionResult>> add, CancellationToken requestAborted)
    {
        lock (_gate)
        {
            requestAborted.ThrowIfCancellationRequested();
            PruneExpired();
            if (!_jobs.TryGetValue(owner, out var previous) || previous.Status.Id != id) return Missing();
            var status = previous.Status;
            if (status.Version != confirmation.Version || status.State == "adding") return Result(status);
            if (status is not { State: "ready", Candidates: { } candidates } || confirmation.Rows is not { Length: > 0 })
                return Invalid();
            var byKey = candidates.OfType<JsonObject>().ToDictionary(row => (int)row["key"]!);
            var selections = new Dictionary<int, Selection>();
            foreach (var row in confirmation.Rows)
            {
                if (row is null || !byKey.TryGetValue(row.Key, out var candidate) || !selections.TryAdd(row.Key, row)
                    || !IsComplete(row, candidate))
                    return Invalid();
            }
            if (_active >= MaxActive) return Busy();

            var accepted = status with { Version = status.Version + 1, State = "adding", Candidates = null, Added = 0, Failed = 0 };
            var job = new Job(accepted, _lifetime.ApplicationStopping);
            _jobs[owner] = job;
            Run(job, async (services, ct) =>
            {
                var remaining = new JsonArray();
                var added = 0;
                foreach (var row in candidates.OfType<JsonObject>())
                {
                    if (!selections.TryGetValue((int)row["key"]!, out var selection))
                    {
                        remaining.Add(row.DeepClone());
                        continue;
                    }
                    var body = new JsonObject { ["word"] = selection.Word, ["meaningId"] = selection.MeaningId,
                        ["partOfSpeech"] = selection.PartOfSpeech, ["meaning"] = selection.Meaning };
                    string? error;
                    try
                    {
                        var result = await add(services, body, ct);
                        error = Body(result)?["success"]?.GetValue<bool>() == true ? null : Message(result, "加入失败，请重试");
                    }
                    catch (Exception exception) when (!ct.IsCancellationRequested)
                    {
                        LogFailure(exception);
                        error = "加入结果暂时无法确认，请刷新生词本后重试";
                    }
                    if (error is null)
                    {
                        added++;
                        continue;
                    }
                    var failed = (JsonObject)row.DeepClone();
                    failed["selection"] = new JsonObject { ["word"] = selection.Word, ["meaningId"] = selection.MeaningId,
                        ["partOfSpeech"] = selection.PartOfSpeech, ["meaning"] = selection.Meaning };
                    failed["error"] = error;
                    remaining.Add(failed);
                }
                return accepted with { State = "ready", Candidates = remaining, Added = added, Failed = selections.Count - added };
            }, accepted with { State = "ready", Candidates = candidates, Message = "加入结果暂时无法确认，请刷新生词本后重试" });
            return Result(accepted);
        }
    }

    // The work owns a DI scope and a shutdown token. Only explicit cancellation stops an accepted preview.
    private void Run(Job job, Func<IServiceProvider, CancellationToken, Task<Status>> work, Status failure)
    {
        _active++;
        _ = Task.Run(async () =>
        {
            var status = failure;
            try
            {
                await using var scope = _scopes.CreateAsyncScope();
                status = await work(scope.ServiceProvider, job.Cancellation.Token);
            }
            catch (OperationCanceledException) when (job.Cancellation.IsCancellationRequested) { }
            catch (Exception exception) { LogFailure(exception); }
            finally
            {
                Task? canceling;
                lock (_gate)
                {
                    job.Status = status;
                    job.FinishedAt = DateTimeOffset.UtcNow;
                    _active--;
                    canceling = job.Canceling;
                }
                try { if (canceling is not null) await canceling; }
                catch (Exception exception) { LogFailure(exception); }
                finally { job.Cancellation.Dispose(); }
            }
        });
    }

    private void Prune()
    {
        lock (_gate) PruneExpired();
    }

    private void PruneExpired()
    {
        var cutoff = DateTimeOffset.UtcNow - Retention;
        foreach (var owner in _jobs.Where(entry => entry.Value.FinishedAt <= cutoff).Select(entry => entry.Key).ToArray())
            _jobs.Remove(owner);
    }

    private void LogFailure(Exception exception) =>
        _logger.LogWarning("Vocabulary photo import job failed. ErrorType={ErrorType}", exception.GetType().Name);

    private static bool IsComplete(Selection selection, JsonObject candidate)
    {
        if (string.IsNullOrWhiteSpace(selection.Word)) return false;
        if (string.IsNullOrWhiteSpace(selection.MeaningId)) return !string.IsNullOrWhiteSpace(selection.Meaning);
        return candidate["meanings"] is JsonArray meanings && meanings.OfType<JsonObject>().Any(meaning =>
            (string?)meaning["meaningId"] == selection.MeaningId && (string?)meaning["word"] == selection.Word);
    }

    private static JsonObject? Body(IActionResult result) => (result as ObjectResult)?.Value as JsonObject;
    private static string Message(IActionResult result, string fallback) => (result as ObjectResult)?.Value switch
    {
        JsonObject body => body["message"]?.GetValue<string>() ?? fallback,
        { } value => JsonSerializer.SerializeToNode(value)?["message"]?.GetValue<string>() ?? fallback,
        _ => fallback,
    };
    private static OkObjectResult Result(Status? status) => new(new { success = true, data = status });
    private static ObjectResult Busy() => Error(503, "拍照导入暂时繁忙，请稍后重试");
    private static ObjectResult Missing() => Error(404, "这次导入已关闭或过期，请重新选择照片");
    private static ObjectResult Invalid() => Error(400, "请选择要加入且释义完整的单词");
    private static ObjectResult Error(int status, string message) => new(new { success = false, message }) { StatusCode = status };

    public void Dispose() => _cleanup.Dispose();
}
