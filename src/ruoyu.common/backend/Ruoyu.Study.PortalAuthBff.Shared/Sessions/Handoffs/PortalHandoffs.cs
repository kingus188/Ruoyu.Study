using System.Data;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Admission;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Bindings;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Operations;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Protection;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Handoffs;

/// <summary>
/// Trusted local storage only. Caller owns JWT/profile/admission/origin/CSRF validation and a single provider send.
/// No call spans provider I/O. Keep input buffers stable until completion; dispose every returned result.
/// </summary>
public sealed class PortalHandoffs
{
    private readonly DbContextOptions<PortalSessionDbContext> _options;
    private readonly PortalPayloadProtector _protector;
    private readonly PortalRootOperations _operations;
    private readonly PortalHandoffLimits _limits;

    public PortalHandoffs(DbContextOptions<PortalSessionDbContext> options, PortalPayloadProtector protector,
        PortalHandoffLimits? limits = null, TimeSpan? recoveryInterval = null)
    {
        _limits = limits ?? new PortalHandoffLimits();
        if (!_limits.Valid) throw new ArgumentException("Invalid Portal handoff limits.");
        _options = PortalSessionOptions.Sanitize(options); _protector = protector;
        _operations = new PortalRootOperations(_options, protector, recoveryInterval);
    }

    public Task<PortalHandoffResult> InitiateAsync(byte[] contextCookie, byte[] sourceCookie, PortalKind source,
        string issuer, string subject, PortalKind target, string targetApplication, CancellationToken cancellationToken = default)
    {
        if (!Proof(contextCookie, sourceCookie, target, targetApplication) || !Portal(source) || source == target || !Text(issuer) || !Text(subject))
            return Task.FromResult(Result(PortalHandoffOutcome.Invalid));
        return ExecuteAsync(async (db, token) =>
        {
            // Shared short count/create coordination precedes all root/context/slot locks.
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({PortalRootAdmission.AdmissionLock})", token);
            using var resolved = await PortalBindings.ResolveInTransactionAsync(db, contextCookie, sourceCookie, source, issuer, subject, null, token);
            if (resolved.Outcome != PortalBindingOutcome.Success) return Result(Map(resolved.Outcome));
            var context = resolved.Slot!.ContextDigest; var generation = resolved.Slot.Generation;
            var browser = await ContextAsync(db, context, token);
            var now = await NowAsync(db, token);
            // Legitimately matched expired handles release only the nonterminal exclusion, never retained capacity.
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                WITH locked AS MATERIALIZED (SELECT handle_digest FROM portal_auth.portal_handoffs
                    WHERE context_digest={context} AND source_portal={(int)source} AND source_generation={generation}
                        AND state IN (1,2) AND handle_deadline<=clock_timestamp() ORDER BY handle_digest FOR UPDATE)
                UPDATE portal_auth.portal_handoffs h SET state=4,updated_at=clock_timestamp()
                FROM locked WHERE h.handle_digest=locked.handle_digest
                """, token);
            if (await db.Handoffs.AnyAsync(h => h.ContextDigest == context && h.SourcePortal == source && h.SourceGeneration == generation &&
                (h.State == PortalHandoffState.Pending || h.State == PortalHandoffState.Claimed), token)) return Result(PortalHandoffOutcome.Busy, true);
            if (await db.Handoffs.LongCountAsync(token) >= _limits.Global ||
                await db.Handoffs.LongCountAsync(h => h.ContextDigest == context, token) >= _limits.PerBrowser ||
                await db.Handoffs.LongCountAsync(h => h.Issuer == issuer && h.Subject == subject, token) >= _limits.PerAccount)
                return Result(PortalHandoffOutcome.Capacity, true);
            var raw = RandomNumberGenerator.GetBytes(32);
            try
            {
                now = await NowAsync(db, token);
                var deadline = Min(now.AddSeconds(60), resolved.AbsoluteDeadline!.Value, resolved.Root!.AbsoluteDeadline, browser!.AbsoluteDeadline);
                if (now >= deadline) return Result(PortalHandoffOutcome.Expired, true);
                db.Handoffs.Add(new PortalHandoff { HandleDigest = SHA256.HashData(raw), ContextDigest = context,
                    SourcePortal = source, SourceBindingDigest = resolved.Slot.BindingDigest!, SourceGeneration = generation,
                    RootId = resolved.Root.RootId, Issuer = issuer, Subject = subject, AuthenticationEpoch = resolved.Root.AuthenticationEpoch,
                    TargetPortal = target, TargetApplication = targetApplication, SourceDeadline = resolved.AbsoluteDeadline.Value,
                    CreatedAt = now, UpdatedAt = now, HandleDeadline = deadline, State = PortalHandoffState.Pending });
                await db.SaveChangesAsync(token);
                var result = new PortalHandoffResult { Outcome = PortalHandoffOutcome.Success, Handle = raw, Deadline = deadline, Commit = true, CommitDeadline = deadline };
                raw = null; return result;
            }
            finally { Clear(raw); }
        }, cancellationToken);
    }

    public Task<PortalHandoffResult> ClaimAsync(byte[] contextCookie, byte[] sourceCookie, byte[] handle,
        PortalKind target, string targetApplication, CancellationToken cancellationToken = default)
    {
        if (!Proof(contextCookie, sourceCookie, target, targetApplication) || !Cookie(handle)) return Task.FromResult(Result(PortalHandoffOutcome.Invalid));
        var digest = SHA256.HashData(handle);
        return ExecuteAsync(async (db, token) =>
        {
            var locked = await LockAsync(db, digest, contextCookie, sourceCookie, target, targetApplication, token);
            if (locked is null) return Result(PortalHandoffOutcome.Refused);
            var (h, root, marker, context, source, destination) = locked.Value;
            if (h.State != PortalHandoffState.Pending) return Result(PortalHandoffOutcome.Stale);
            var now = await NowAsync(db, token);
            if (!Live(h, root, context, source, now)) return await TerminalAsync(db, h, PortalHandoffOutcome.Expired, false, token);
            using var operation = await _operations.AcquireInTransactionAsync(db, root, marker, h.Issuer, h.Subject, h.AuthenticationEpoch, h.TargetApplication, now, token);
            if (operation.Outcome != PortalOperationOutcome.Success)
                return Result(operation.Outcome == PortalOperationOutcome.Busy ? PortalHandoffOutcome.Busy : PortalHandoffOutcome.Refused);
            h.TargetGeneration = destination.Generation; h.TargetBindingDigest = destination.BindingDigest;
            h.OperationId = operation.Receipt!.OperationId; h.OperationFence = operation.Receipt.Fence; h.CredentialVersion = operation.Receipt.CredentialVersion;
            h.State = PortalHandoffState.Claimed; h.UpdatedAt = await NowAsync(db, token);
            await db.SaveChangesAsync(token);
            return new PortalHandoffResult { Outcome = PortalHandoffOutcome.Success, Claim = Receipt(h), Deadline = h.HandleDeadline, Commit = true, CommitDeadline = h.HandleDeadline };
        }, cancellationToken);
    }

    /// <summary>Use only after known operation settlement and independently validated target admission.</summary>
    public Task<PortalHandoffResult> FinalizeAsync(byte[] contextCookie, byte[] sourceCookie, PortalHandoffReceipt claim,
        string issuer, string subject, PortalKind target, string targetApplication, DateTime targetAccessDeadline,
        ReadOnlyMemory<byte> accessProfile, CancellationToken cancellationToken = default)
    {
        if (!Proof(contextCookie, sourceCookie, target, targetApplication) || !Valid(claim) || !Text(issuer) || !Text(subject) || accessProfile.Length is < 1 or > 61440)
            return Task.FromResult(Result(PortalHandoffOutcome.Invalid));
        try { targetAccessDeadline = PortalStorageEncoding.Timestamp(targetAccessDeadline); }
        catch (Exception) { return Task.FromResult(Result(PortalHandoffOutcome.Invalid)); }
        return ExecuteAsync(async (db, token) =>
        {
            var locked = await LockAsync(db, claim.HandleDigest, contextCookie, sourceCookie, target, targetApplication, token);
            if (locked is null) return Result(PortalHandoffOutcome.Refused);
            var (h, root, marker, context, source, destination) = locked.Value;
            // Mismatched callers cannot terminalize another legitimate handle.
            if (!Same(h, claim) || h.Issuer != issuer || h.Subject != subject) return Result(PortalHandoffOutcome.Refused);
            if (h.State != PortalHandoffState.Claimed) return Result(PortalHandoffOutcome.Stale);
            var now = await NowAsync(db, token);
            if (!Live(h, root, context, source, now) || now >= targetAccessDeadline)
                return await TerminalAsync(db, h, PortalHandoffOutcome.Expired, false, token);
            if (destination.Generation != h.TargetGeneration || !Equal(destination.BindingDigest, h.TargetBindingDigest) || destination.Generation == long.MaxValue ||
                marker is not { State: PortalOperationState.Succeeded } || !Same(marker, claim.Operation) || marker.TargetApplication != h.TargetApplication ||
                marker.ResultVersion != root.CredentialVersion || marker.ResultVersion != h.CredentialVersion + (root.OriginalApplication == h.TargetApplication ? 1 : 0))
                return await TerminalAsync(db, h, PortalHandoffOutcome.Stale, false, token);
            var binding = RandomNumberGenerator.GetBytes(32); var completion = RandomNumberGenerator.GetBytes(32);
            try
            {
                h.NewBindingDigest = SHA256.HashData(binding); h.NewGeneration = destination.Generation + 1;
                h.CompletionDigest = SHA256.HashData(completion); h.ProtectionVersion = marker.ResultVersion;
                h.SessionDeadline = Min(root.AbsoluteDeadline, h.SourceDeadline, targetAccessDeadline);
                if (!_protector.TryProtect(Protection(h, root), accessProfile.Span, out var envelope))
                    return Result(PortalHandoffOutcome.Unavailable);
                h.CompletionEnvelope = envelope;
                now = await NowAsync(db, token); h.CompletedAt = h.UpdatedAt = now;
                h.CompletionDeadline = Min(now.AddSeconds(60), h.SessionDeadline.Value); h.State = PortalHandoffState.Completed;
                if (now >= h.HandleDeadline || now >= h.CompletionDeadline) return Result(PortalHandoffOutcome.Expired);
                // Slot replacement and completion are the same transaction, with final database-time checks.
                var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
                    WITH instant AS MATERIALIZED (SELECT clock_timestamp() AS now)
                    UPDATE portal_auth.portal_slots SET generation={h.NewGeneration},status=2,binding_digest={h.NewBindingDigest},
                        root_id={h.RootId},issuer={PortalStorageEncoding.Encode(h.Issuer)},subject={PortalStorageEncoding.Encode(h.Subject)},
                        authentication_epoch={PortalStorageEncoding.Encode(h.AuthenticationEpoch)},absolute_deadline={h.SessionDeadline},updated_at=instant.now
                    FROM instant WHERE context_digest={h.ContextDigest} AND portal={(int)h.TargetPortal} AND generation={h.TargetGeneration}
                        AND instant.now < {h.HandleDeadline} AND instant.now < {h.SessionDeadline} AND instant.now < {context.AbsoluteDeadline}
                    """, token);
                if (changed != 1) return Result(PortalHandoffOutcome.Expired);
                await PortalHandoffInvalidation.SourceAsync(db, h.ContextDigest, h.TargetPortal, destination.Generation, token);
                await db.SaveChangesAsync(token);
                var result = new PortalHandoffResult { Outcome = PortalHandoffOutcome.Success, BindingCookie = binding, CompletionCookie = completion,
                    Deadline = h.SessionDeadline, Commit = true, CommitDeadline = Min(h.HandleDeadline, h.CompletionDeadline.Value, context.AbsoluteDeadline) };
                binding = completion = null; return result;
            }
            finally { Clear(binding); Clear(completion); }
        }, cancellationToken, claim);
    }

    /// <summary>Terminalizes only this claim, never settles/erases a possibly sent root operation.</summary>
    public Task<PortalHandoffResult> FailAsync(PortalHandoffReceipt claim, bool cancelled = false, CancellationToken cancellationToken = default)
    {
        if (!Valid(claim)) return Task.FromResult(Result(PortalHandoffOutcome.Invalid));
        return ExecuteAsync(async (db, token) =>
        {
            var h = await HandleAsync(db, claim.HandleDigest, token);
            if (h is null || !Same(h, claim)) return Result(PortalHandoffOutcome.Refused);
            if (h.State is not (PortalHandoffState.Pending or PortalHandoffState.Claimed)) return Result(PortalHandoffOutcome.Stale);
            return await TerminalAsync(db, h, PortalHandoffOutcome.Success, cancelled, token);
        }, cancellationToken);
    }

    public Task<PortalHandoffResult> CancelAsync(byte[] contextCookie, byte[] sourceCookie, byte[] handle,
        PortalKind target, string targetApplication, CancellationToken cancellationToken = default)
    {
        if (!Proof(contextCookie, sourceCookie, target, targetApplication) || !Cookie(handle)) return Task.FromResult(Result(PortalHandoffOutcome.Invalid));
        return ExecuteAsync(async (db, token) =>
        {
            var h = await HandleAsync(db, SHA256.HashData(handle), token);
            if (h is null || !Proof(h, contextCookie, sourceCookie, target, targetApplication)) return Result(PortalHandoffOutcome.Refused);
            if (h.State is not (PortalHandoffState.Pending or PortalHandoffState.Claimed)) return Result(PortalHandoffOutcome.Stale);
            return await TerminalAsync(db, h, PortalHandoffOutcome.Success, true, token);
        }, cancellationToken);
    }

    public Task<PortalHandoffResult> ConsumeAsync(byte[] contextCookie, byte[] targetCookie, byte[] completionCookie,
        PortalKind target, CancellationToken cancellationToken = default)
    {
        if (!Cookie(contextCookie) || !Cookie(targetCookie) || !Cookie(completionCookie) || !Portal(target)) return Task.FromResult(Result(PortalHandoffOutcome.Invalid));
        var digest = SHA256.HashData(completionCookie); var browser = SHA256.HashData(contextCookie); var binding = SHA256.HashData(targetCookie);
        return ExecuteAsync(async (db, token) =>
        {
            var candidate = await db.Handoffs.AsNoTracking().SingleOrDefaultAsync(h => h.CompletionDigest == digest, token);
            if (candidate is null || !candidate.ContextDigest.SequenceEqual(browser) || candidate.TargetPortal != target || !Equal(candidate.NewBindingDigest, binding))
                return Result(PortalHandoffOutcome.Refused);
            var root = await RootAsync(db, candidate.RootId, token);
            var context = await ContextAsync(db, browser, token);
            var destination = await SlotAsync(db, browser, target, token);
            var h = await HandleAsync(db, candidate.HandleDigest, token);
            if (h is null || h.State != PortalHandoffState.Completed || h.Consumed) return Result(PortalHandoffOutcome.Stale);
            var now = await NowAsync(db, token);
            var live = root is { Status: PortalRootStatus.Active } && context is not null && destination is { Status: PortalSlotStatus.Active } &&
                now < h.CompletionDeadline && now < h.SessionDeadline && now < root.AbsoluteDeadline && now < context.AbsoluteDeadline && now < destination.AbsoluteDeadline &&
                root.AuthenticationEpoch == h.AuthenticationEpoch && root.Issuer == h.Issuer && root.Subject == h.Subject && root.BrowserContextDigest.SequenceEqual(browser) &&
                destination.Generation == h.NewGeneration && Equal(destination.BindingDigest, h.NewBindingDigest) && Equal(destination.RootId, h.RootId) &&
                destination.AuthenticationEpoch == h.AuthenticationEpoch && destination.Issuer == h.Issuer && destination.Subject == h.Subject;
            byte[]? plaintext = null;
            try
            {
                if (!live || !_protector.TryUnprotect(Protection(h, root!), h.CompletionEnvelope, out plaintext))
                {
                    h.Consumed = true; h.CompletionEnvelope = null; h.UpdatedAt = now;
                    await db.SaveChangesAsync(token);
                    return Result(PortalHandoffOutcome.Refused, true);
                }
                h.Consumed = true; h.CompletionEnvelope = null; h.UpdatedAt = now;
                await db.SaveChangesAsync(token);
                var result = new PortalHandoffResult { Outcome = PortalHandoffOutcome.Success, Payload = plaintext, Deadline = h.SessionDeadline,
                    Commit = true, CommitDeadline = Min(h.CompletionDeadline!.Value, h.SessionDeadline!.Value, context!.AbsoluteDeadline, root!.AbsoluteDeadline, destination!.AbsoluteDeadline!.Value) };
                plaintext = null; return result;
            }
            finally { Clear(plaintext); }
        }, cancellationToken, expiredCompletion: async () =>
        {
            using var cleanup = await ExecuteAsync(async (db, token) =>
            {
                var h = (await db.Handoffs.FromSqlInterpolated($"SELECT * FROM portal_auth.portal_handoffs WHERE completion_digest={digest} FOR UPDATE").ToListAsync(token)).SingleOrDefault();
                var now = await NowAsync(db, token);
                if (h is not { State: PortalHandoffState.Completed, Consumed: false } || !Equal(h.ContextDigest, browser) ||
                    h.TargetPortal != target || !Equal(h.NewBindingDigest, binding) || (now < h.CompletionDeadline && now < h.SessionDeadline))
                    return Result(PortalHandoffOutcome.Stale);
                h.Consumed = true; h.CompletionEnvelope = null; h.UpdatedAt = now;
                await db.SaveChangesAsync(token); return Result(PortalHandoffOutcome.Success, true);
            }, CancellationToken.None);
        });
    }

    // Root then marker, context, both slots in enum order, then handle. No target-root lock is needed to replace a captured slot.
    private static async Task<(PortalHandoff Handoff, PortalRoot Root, PortalRootOperation? Marker, PortalBrowserContext Context, PortalSlot Source, PortalSlot Target)?> LockAsync(
        PortalSessionDbContext db, byte[] digest, byte[] contextCookie, byte[] sourceCookie, PortalKind target, string application, CancellationToken token)
    {
        var candidate = await db.Handoffs.AsNoTracking().SingleOrDefaultAsync(h => h.HandleDigest == digest, token);
        if (candidate is null || !Proof(candidate, contextCookie, sourceCookie, target, application)) return null;
        var root = await RootAsync(db, candidate.RootId, token);
        var marker = (await db.Operations.FromSqlInterpolated($"SELECT * FROM portal_auth.portal_root_operations WHERE root_id={candidate.RootId} FOR UPDATE").ToListAsync(token)).SingleOrDefault();
        var context = await ContextAsync(db, candidate.ContextDigest, token);
        var slots = await db.Slots.FromSqlInterpolated($"SELECT * FROM portal_auth.portal_slots WHERE context_digest={candidate.ContextDigest} ORDER BY portal FOR UPDATE").AsNoTracking().ToListAsync(token);
        // Lock the bounded context aggregate in digest order before target-source invalidation.
        var handles = await db.Handoffs.FromSqlInterpolated($"SELECT * FROM portal_auth.portal_handoffs WHERE context_digest={candidate.ContextDigest} ORDER BY handle_digest FOR UPDATE").ToListAsync(token);
        var h = handles.SingleOrDefault(row => row.HandleDigest.SequenceEqual(digest));
        if (root is null || context is null || h is null || slots.Count != 3 || !Proof(h, contextCookie, sourceCookie, target, application)) return null;
        return (h, root, marker, context, slots.Single(s => s.Portal == h.SourcePortal), slots.Single(s => s.Portal == h.TargetPortal));
    }

    private async Task<PortalHandoffResult> ExecuteAsync(Func<PortalSessionDbContext, CancellationToken, Task<PortalHandoffResult>> action,
        CancellationToken cancellationToken, PortalHandoffReceipt? failureClaim = null, Func<Task>? expiredCompletion = null)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); budget.CancelAfter(TimeSpan.FromSeconds(30));
        PortalHandoffResult? pending = null; PortalHandoffResult? failure = null;
        try
        {
            {
                await using var db = new PortalSessionDbContext(_options);
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, budget.Token);
                if (!await PortalOperationSchema.CompatibleAsync(db, budget.Token)) return Result(PortalHandoffOutcome.Unavailable);
                pending = await action(db, budget.Token);
                if (!pending.Commit) failure = Result(pending.Outcome);
                else if (pending.CommitDeadline is { } deadline && await NowAsync(db, budget.Token) >= deadline) failure = Result(PortalHandoffOutcome.Expired);
                else await transaction.CommitAsync(budget.Token);
            }
            if (failure is null && budget.IsCancellationRequested) failure = Result(PortalHandoffOutcome.Cancelled);
            if (failure is null) { var confirmed = pending; pending = null; return confirmed; }
        }
        catch (OperationCanceledException) { failure = Result(PortalHandoffOutcome.Cancelled); }
        catch (Exception) { failure = Result(PortalHandoffOutcome.Unavailable); }
        finally { pending?.Dispose(); }
        // Independent bounded cleanup is safe even if finalization committed: terminal completion is never undone.
        if (failureClaim is not null && failure!.Outcome is PortalHandoffOutcome.Cancelled or PortalHandoffOutcome.Expired or PortalHandoffOutcome.Unavailable)
            using (await FailAsync(failureClaim, failure.Outcome == PortalHandoffOutcome.Cancelled)) { }
        if (expiredCompletion is not null && failure!.Outcome == PortalHandoffOutcome.Expired) await expiredCompletion();
        return failure!;
    }

    private static async Task<PortalHandoffResult> TerminalAsync(PortalSessionDbContext db, PortalHandoff h, PortalHandoffOutcome outcome, bool cancelled, CancellationToken token)
    { h.State = cancelled ? PortalHandoffState.Cancelled : PortalHandoffState.Failed; h.UpdatedAt = await NowAsync(db, token); await db.SaveChangesAsync(token); return Result(outcome, true); }
    private static bool Live(PortalHandoff h, PortalRoot root, PortalBrowserContext context, PortalSlot source, DateTime now)
        => now >= h.CreatedAt && now < h.HandleDeadline && now < h.SourceDeadline && now < root.AbsoluteDeadline && now < context.AbsoluteDeadline &&
            root.Status == PortalRootStatus.Active && root.Issuer == h.Issuer && root.Subject == h.Subject && root.AuthenticationEpoch == h.AuthenticationEpoch &&
            root.BrowserContextDigest.SequenceEqual(h.ContextDigest) && source.Status == PortalSlotStatus.Active && source.Generation == h.SourceGeneration &&
            Equal(source.BindingDigest, h.SourceBindingDigest) && Equal(source.RootId, h.RootId) && source.Issuer == h.Issuer && source.Subject == h.Subject &&
            source.AuthenticationEpoch == h.AuthenticationEpoch && source.AbsoluteDeadline == h.SourceDeadline;
    private static bool Same(PortalHandoff h, PortalHandoffReceipt claim) => h.HandleDigest.SequenceEqual(claim.HandleDigest) && Equal(h.RootId, claim.Operation.RootId) &&
        Equal(h.OperationId, claim.Operation.OperationId) && h.OperationFence == claim.Operation.Fence && h.CredentialVersion == claim.Operation.CredentialVersion;
    private static bool Same(PortalRootOperation marker, PortalOperationReceipt receipt) => Equal(marker.RootId, receipt.RootId) && Equal(marker.OperationId, receipt.OperationId) && marker.Fence == receipt.Fence && marker.CredentialVersion == receipt.CredentialVersion;
    private static bool Proof(PortalHandoff h, byte[] context, byte[] source, PortalKind target, string app) => Equal(h.ContextDigest, SHA256.HashData(context)) && Equal(h.SourceBindingDigest, SHA256.HashData(source)) && h.TargetPortal == target && h.TargetApplication == app;
    private static bool Proof(byte[] context, byte[] source, PortalKind target, string app) => Cookie(context) && Cookie(source) && Portal(target) && Text(app);
    private static bool Valid(PortalHandoffReceipt? claim) => claim is not null && Cookie(claim.HandleDigest) && Cookie(claim.Operation.RootId) && Cookie(claim.Operation.OperationId) && claim.Operation.Fence > 0 && claim.Operation.CredentialVersion > 0;
    private static bool Cookie(byte[]? value) => value?.Length == 32;
    private static bool Portal(PortalKind value) => value is PortalKind.Student or PortalKind.Teacher or PortalKind.Assistant;
    private static bool Text(string? value) { try { return value is not null && PortalStorageEncoding.Encode(value).Length > 0; } catch (Exception) { return false; } }
    private static bool Equal(byte[]? a, byte[]? b) => a is null ? b is null : b is not null && CryptographicOperations.FixedTimeEquals(a, b);
    private static DateTime Min(params DateTime[] times) => times.Min();
    private static void Clear(byte[]? value) { if (value is not null) CryptographicOperations.ZeroMemory(value); }
    private static PortalHandoffResult Result(PortalHandoffOutcome outcome, bool commit = false) => new() { Outcome = outcome, Commit = commit };
    private static PortalHandoffReceipt Receipt(PortalHandoff h) => new(h.HandleDigest, new(h.RootId, h.OperationId!, h.OperationFence!.Value, h.CredentialVersion!.Value));
    private static PortalPayloadContext Protection(PortalHandoff h, PortalRoot root) => new()
    { Purpose = PortalPayloadPurpose.Completion, RootId = Hex(h.RootId), Issuer = h.Issuer, Subject = h.Subject, OriginalApplication = root.OriginalApplication,
        AuthenticationEpoch = h.AuthenticationEpoch, CredentialVersion = h.ProtectionVersion!.Value, TransactionId = Hex(h.HandleDigest),
        TargetApplication = h.TargetApplication, TargetBindingId = Hex(h.NewBindingDigest!), BindingGeneration = h.NewGeneration!.Value };
    private static string Hex(byte[] value) => Convert.ToHexString(value).ToLowerInvariant();
    private static Task<DateTime> NowAsync(PortalSessionDbContext db, CancellationToken token) => db.Database.SqlQueryRaw<DateTime>("SELECT clock_timestamp() AS \"Value\"").SingleAsync(token);
    private static async Task<PortalRoot?> RootAsync(PortalSessionDbContext db, byte[] id, CancellationToken token) => (await db.Roots.FromSqlInterpolated($"SELECT * FROM portal_auth.portal_roots WHERE id={id} FOR UPDATE").AsNoTracking().ToListAsync(token)).SingleOrDefault();
    private static async Task<PortalBrowserContext?> ContextAsync(PortalSessionDbContext db, byte[] id, CancellationToken token) => (await db.BrowserContexts.FromSqlInterpolated($"SELECT * FROM portal_auth.portal_browser_contexts WHERE digest={id} FOR UPDATE").AsNoTracking().ToListAsync(token)).SingleOrDefault();
    private static async Task<PortalSlot?> SlotAsync(PortalSessionDbContext db, byte[] context, PortalKind portal, CancellationToken token) => (await db.Slots.FromSqlInterpolated($"SELECT * FROM portal_auth.portal_slots WHERE context_digest={context} AND portal={(int)portal} FOR UPDATE").AsNoTracking().ToListAsync(token)).SingleOrDefault();
    private static async Task<PortalHandoff?> HandleAsync(PortalSessionDbContext db, byte[] id, CancellationToken token) => (await db.Handoffs.FromSqlInterpolated($"SELECT * FROM portal_auth.portal_handoffs WHERE handle_digest={id} FOR UPDATE").ToListAsync(token)).SingleOrDefault();
    private static PortalHandoffOutcome Map(PortalBindingOutcome outcome) => outcome switch
    { PortalBindingOutcome.Invalid => PortalHandoffOutcome.Invalid, PortalBindingOutcome.Expired => PortalHandoffOutcome.Expired, PortalBindingOutcome.Unavailable => PortalHandoffOutcome.Unavailable, _ => PortalHandoffOutcome.Refused };
    public override string ToString() => nameof(PortalHandoffs);
}
