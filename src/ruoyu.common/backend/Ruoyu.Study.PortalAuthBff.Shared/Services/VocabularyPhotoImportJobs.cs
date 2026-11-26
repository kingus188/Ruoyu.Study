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
    private readonly Dictionary<(Owner Owner, Guid Id), Job> _jobs = new();
    private sealed record Removal(DateTimeOffset At, string Message);
    private readonly Dictionary<(Owner Owner, Guid Id), Removal> _removed = new();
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
    public sealed record AddedWord(int Key, string Word, string? Meaning);
    public sealed record Status(Guid Id, int Version, string State, JsonArray? Candidates = null,
        string? Message = null, int Added = 0, int Failed = 0)
    {
        [JsonIgnore] public bool Legacy { get; init; }
        public string FileName { get; init; } = "单词照片";
        public int AddedTotal { get; init; }
        public IReadOnlyList<AddedWord> AddedWords { get; init; } = [];
        public int Total { get; init; }
        public int Processed { get; init; }
        public DateTimeOffset StartedAt { get; init; } = DateTimeOffset.UtcNow;
    }

    private sealed class Job(Status status, CancellationToken stopping)
    {
        public Status Status { get; set; } = status;
        public CancellationTokenSource Cancellation { get; } = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        public DateTimeOffset? FinishedAt { get; set; }
        public Task? Canceling { get; set; }
    }

    public IActionResult Start(Owner owner, Func<IServiceProvider, CancellationToken, Task<IActionResult>> recognize,
        CancellationToken requestAborted, Guid? importId = null, string? fileName = null)
    {
        lock (_gate)
        {
            requestAborted.ThrowIfCancellationRequested();
            PruneExpired();
            if (importId.HasValue && _removed.TryGetValue((owner, importId.Value), out var removal)) return Gone(removal);
            var existing = importId is Guid requested
                ? _jobs.GetValueOrDefault((owner, requested))
                : LegacyJob(owner);
            if (existing != null && (importId.HasValue || existing.Status.State != "failed")) return Result(existing.Status);
            if (_active >= MaxActive || (_jobs.Count >= MaxRetained && existing == null)) return Busy();
            if (existing != null) _jobs.Remove((owner, existing.Status.Id));

            var name = Path.GetFileName(fileName?.Replace('\\', '/') ?? "");
            name = string.Concat(name.Where(c => !char.IsControl(c)).Take(160)).Trim();
            var status = new Status(importId ?? Guid.NewGuid(), 0, "recognizing")
            {
                Legacy = !importId.HasValue,
                FileName = name.Length == 0 ? "单词照片" : name,
            };
            var job = new Job(status, _lifetime.ApplicationStopping);
            _jobs[(owner, status.Id)] = job;
            Run(owner, job, async (services, ct) =>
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

    private Job? LegacyJob(Owner owner) =>
        _jobs.FirstOrDefault(pair => pair.Key.Owner == owner && pair.Value.Status.Legacy).Value;

    public IActionResult List(Owner owner)
    {
        lock (_gate)
        {
            PruneExpired();
            var items = _jobs.Where(pair => pair.Key.Owner == owner).Select(pair => pair.Value.Status)
                .Where(status => !Finished(status))
                .OrderByDescending(status => status.StartedAt)
                .Select(status => new { status.Id, status.FileName, status.StartedAt, status.State, status.Version,
                    status.AddedTotal, status.Failed, status.Processed, status.Total, remaining = status.Candidates?.Count ?? 0,
                    needsAttention = status.Message != null && status.State == "ready" }).ToArray();
            return new OkObjectResult(new { success = true, data = new { items } });
        }
    }

    public IActionResult Get(Owner owner, Guid? id = null)
    {
        lock (_gate)
        {
            PruneExpired();
            if (id == null) return Result(LegacyJob(owner)?.Status);
            return _jobs.TryGetValue((owner, id.Value), out var job) ? Result(job.Status) : MissingOrRemoved(owner, id.Value);
        }
    }

    public IActionResult Close(Owner owner, Guid id)
    {
        lock (_gate)
        {
            if (!_jobs.TryGetValue((owner, id), out var job)) return MissingOrRemoved(owner, id);
            if (job.Status.State == "adding") return Result(job.Status);
            _jobs.Remove((owner, id));
            if (!job.Status.Legacy)
                RecordRemoval(owner, id, "任务已移除。");
            if (job.FinishedAt is null && job.Canceling is null) job.Canceling = job.Cancellation.CancelAsync();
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
            if (!_jobs.TryGetValue((owner, id), out var previous)) return MissingOrRemoved(owner, id);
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

            var accepted = status with { Version = status.Version + 1, State = "adding", Candidates = null, Added = 0, Failed = 0, Total = selections.Count, Processed = 0 };
            var job = new Job(accepted, _lifetime.ApplicationStopping);
            _jobs[(owner, id)] = job;
            Run(owner, job, async (services, ct) =>
            {
                var remaining = new JsonArray();
                var addedWords = status.AddedWords.ToList();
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
                    lock (_gate) job.Status = job.Status with { Processed = job.Status.Processed + 1 };
                    if (error is null)
                    {
                        var meaning = string.IsNullOrWhiteSpace(selection.MeaningId) ? selection.Meaning
                            : (string?)SelectedMeaning(selection, row)?["meaning"];
                        addedWords.Add(new AddedWord(selection.Key, selection.Word!.Trim(), meaning?.Trim()));
                        continue;
                    }
                    var failed = (JsonObject)row.DeepClone();
                    failed["selection"] = new JsonObject { ["word"] = selection.Word, ["meaningId"] = selection.MeaningId,
                        ["partOfSpeech"] = selection.PartOfSpeech, ["meaning"] = selection.Meaning };
                    failed["error"] = error;
                    remaining.Add(failed);
                }
                var added = addedWords.Count - status.AddedWords.Count;
                return accepted with { State = "ready", Candidates = remaining, AddedWords = addedWords, AddedTotal = addedWords.Count,
                    Added = added, Failed = selections.Count - added, Processed = selections.Count };
            }, accepted with { State = "ready", Candidates = candidates, Message = "加入结果暂时无法确认，请刷新生词本后重试" });
            return Result(accepted);
        }
    }

    // The work owns a DI scope and a shutdown token. Only explicit cancellation stops an accepted preview.
    private void Run(Owner owner, Job job, Func<IServiceProvider, CancellationToken, Task<Status>> work, Status failure)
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
                    if (!status.Legacy && Finished(status) && _jobs.GetValueOrDefault((owner, status.Id)) == job)
                    {
                        _jobs.Remove((owner, status.Id));
                        var message = status.AddedTotal > 0 ? $"已加入 {status.AddedTotal} 个词条，任务已移除。" : "照片中没有识别到词条，任务已移除。";
                        RecordRemoval(owner, status.Id, message);
                    }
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

    // Retain only enough information to answer retries without recreating a removed import.
    private void RecordRemoval(Owner owner, Guid id, string message)
    {
        if (_removed.Count >= MaxRetained)
            _removed.Remove(_removed.MinBy(entry => entry.Value.At).Key);
        _removed[(owner, id)] = new(DateTimeOffset.UtcNow, message);
    }

    private static bool Finished(Status status) =>
        status is { State: "ready", Candidates.Count: 0, Failed: 0, Message: null };

    private IActionResult MissingOrRemoved(Owner owner, Guid id) =>
        _removed.TryGetValue((owner, id), out var removal) ? Gone(removal) : Missing();

    private static IActionResult Gone(Removal removal) =>
        new ObjectResult(new { success = false, code = "PHOTO_TASK_REMOVED", message = removal.Message }) { StatusCode = 410 };

    private void Prune()
    {
        lock (_gate) PruneExpired();
    }

    private void PruneExpired()
    {
        var cutoff = DateTimeOffset.UtcNow - Retention;
        foreach (var key in _removed.Where(entry => entry.Value.At <= cutoff).Select(entry => entry.Key).ToArray())
            _removed.Remove(key);
        foreach (var owner in _jobs.Where(entry => entry.Value.FinishedAt <= cutoff).Select(entry => entry.Key).ToArray())
            _jobs.Remove(owner);
    }

    private void LogFailure(Exception exception) =>
        _logger.LogWarning("Vocabulary photo import job failed. ErrorType={ErrorType}", exception.GetType().Name);

    private static bool IsComplete(Selection selection, JsonObject candidate)
    {
        if (string.IsNullOrWhiteSpace(selection.Word)) return false;
        if (string.IsNullOrWhiteSpace(selection.MeaningId)) return !string.IsNullOrWhiteSpace(selection.Meaning);
        return SelectedMeaning(selection, candidate) is not null;
    }

    private static JsonObject? SelectedMeaning(Selection selection, JsonObject candidate) =>
        (candidate["meanings"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault(meaning =>
            (string?)meaning["meaningId"] == selection.MeaningId && (string?)meaning["word"] == selection.Word);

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
