using System.Data;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Protection;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Operations;

/// <summary>
/// Opt-in database operation boundary. No host registration, provisioning, provider call or session result.
/// Each call owns its context/transaction. Callers own replacement inputs and successful refresh buffers.
/// </summary>
public sealed class PortalRootOperations
{
    private readonly DbContextOptions<PortalSessionDbContext> _options;
    private readonly PortalPayloadProtector _protector;
    private readonly TimeSpan _recoveryInterval;

    public PortalRootOperations(DbContextOptions<PortalSessionDbContext> options, PortalPayloadProtector protector,
        TimeSpan? recoveryInterval = null)
    {
        _recoveryInterval = recoveryInterval ?? TimeSpan.FromSeconds(30);
        if (_recoveryInterval <= TimeSpan.Zero || _recoveryInterval > TimeSpan.FromSeconds(60) || _recoveryInterval.Ticks % 10 != 0)
            throw new ArgumentException("Invalid Portal recovery interval.");
        _protector = protector;
        _options = PortalSessionOptions.Sanitize(options);
    }

    public async Task<PortalOperationResult> AcquireAsync(byte[] rootId, string issuer, string subject, string epoch,
        string targetApplication, CancellationToken cancellationToken = default)
    {
        if (!ValidId(rootId) || !ValidText(issuer) || !ValidText(subject) || !ValidText(epoch) || !ValidText(targetApplication))
            return Result(PortalOperationOutcome.Invalid);
        var id = rootId.ToArray();
        return await ExecuteAsync(id, async (db, root, marker, now, token) =>
        {
            return await AcquireInTransactionAsync(db, root, marker, issuer, subject, epoch, targetApplication, now, token);
        }, cancellationToken);
    }

    // The caller already holds root/marker locks in a sanitized ReadCommitted transaction.
    // Success is uncommitted and must not escape until the caller's claim commits.
    internal async Task<PortalOperationResult> AcquireInTransactionAsync(PortalSessionDbContext db, PortalRoot? root,
        PortalRootOperation? marker, string issuer, string subject, string epoch, string targetApplication,
        DateTime now, CancellationToken token)
    {
        if (db.Database.CurrentTransaction?.GetDbTransaction().IsolationLevel != IsolationLevel.ReadCommitted ||
            !ValidText(issuer) || !ValidText(subject) || !ValidText(epoch) || !ValidText(targetApplication))
            return Result(PortalOperationOutcome.Invalid);
        if (!Active(root, now) || root!.Issuer != issuer || root.Subject != subject || root.AuthenticationEpoch != epoch)
            return Result(PortalOperationOutcome.Refused);
        if (marker is { State: PortalOperationState.Prepared or PortalOperationState.MayHaveSent }) return Result(PortalOperationOutcome.Busy);
        if (marker?.Fence == long.MaxValue || root.CredentialVersion == long.MaxValue) return Result(PortalOperationOutcome.Refused);
        var deadline = now + _recoveryInterval;
        if (deadline > root.AbsoluteDeadline) deadline = root.AbsoluteDeadline;
        if (deadline <= now) return Result(PortalOperationOutcome.Refused);
        var fence = (marker?.Fence ?? 0) + 1;
        if (marker is null) { marker = new PortalRootOperation { RootId = root.Id }; db.Operations.Add(marker); }
        marker.OperationId = RandomNumberGenerator.GetBytes(32);
        marker.Fence = fence;
        marker.TargetApplication = targetApplication;
        marker.CredentialVersion = root.CredentialVersion;
        marker.State = PortalOperationState.Prepared;
        marker.ResultVersion = null;
        marker.CreatedAt = marker.UpdatedAt = now;
        marker.RecoveryDeadline = deadline;
        await db.SaveChangesAsync(token);
        return Result(PortalOperationOutcome.Success, marker);
    }

    public async Task<PortalOperationResult> PrepareToSendAsync(PortalOperationReceipt receipt, CancellationToken cancellationToken = default)
    {
        if (!ValidReceipt(receipt)) return Result(PortalOperationOutcome.Invalid);
        var result = await ExecuteAsync(receipt.RootId, async (db, root, marker, now, token) =>
        {
            if (!Matches(root, marker, receipt) || marker!.State != PortalOperationState.Prepared) return Result(PortalOperationOutcome.Stale);
            if (!Active(root, now) || now >= marker.RecoveryDeadline) return Result(PortalOperationOutcome.Refused);
            // Standalone operations remain supported. An associated handoff must still be claimed.
            // A terminal local handle never releases new send authority. Previously released bytes cannot be recalled.
            var handoff = (await db.Handoffs.FromSqlInterpolated($"SELECT * FROM portal_auth.portal_handoffs WHERE operation_id={marker.OperationId} FOR UPDATE")
                .AsNoTracking().ToListAsync(token)).SingleOrDefault();
            now = await NowAsync(db, token);
            if (handoff is not null && (handoff.State != PortalHandoffState.Claimed || now >= handoff.HandleDeadline))
                return Result(PortalOperationOutcome.Refused);
            if (!Active(root, now) || now >= marker.RecoveryDeadline) return Result(PortalOperationOutcome.Refused);
            if (!_protector.TryUnprotect(Context(root!, root!.CredentialVersion), root.RefreshEnvelope, out var refresh))
            {
                root.Status = PortalRootStatus.Unusable; root.UpdatedAt = now;
                Finish(marker, PortalOperationState.Unsafe, now);
                await db.SaveChangesAsync(token);
                return Result(PortalOperationOutcome.Unsafe, marker);
            }
            try
            {
                marker.State = PortalOperationState.MayHaveSent; marker.UpdatedAt = now;
                await db.SaveChangesAsync(token);
                var result = Result(PortalOperationOutcome.Success, marker, refresh);
                refresh = null;
                return result;
            }
            finally { if (refresh is not null) CryptographicOperations.ZeroMemory(refresh); }
        }, cancellationToken);
        // A confirmed commit cannot be undone by a disconnected caller. Resolve under a separate budget.
        if (result.Refresh is not null && cancellationToken.IsCancellationRequested)
        {
            result.Dispose();
            await FailAsync(receipt);
            return Result(PortalOperationOutcome.Cancelled);
        }
        return result;
    }

    /// <summary>Known successful cross-app response; derived refresh is deliberately not an input.</summary>
    public Task<PortalOperationResult> CompleteCrossApplicationAsync(PortalOperationReceipt receipt, CancellationToken recoveryCancellationToken = default)
        => SettleAsync(receipt, null, true, recoveryCancellationToken);

    /// <summary>Persist known rotation before target checks. Pass a recovery token, never the HTTP disconnect token.</summary>
    public Task<PortalOperationResult> CompleteRotationAsync(PortalOperationReceipt receipt, ReadOnlyMemory<byte> replacement,
        CancellationToken recoveryCancellationToken = default) => SettleAsync(receipt, replacement, true, recoveryCancellationToken);

    /// <summary>Abort before send, or resolve failed/unknown/cancelled send conservatively.</summary>
    public Task<PortalOperationResult> FailAsync(PortalOperationReceipt receipt, CancellationToken recoveryCancellationToken = default)
        => SettleAsync(receipt, null, false, recoveryCancellationToken);

    private async Task<PortalOperationResult> SettleAsync(PortalOperationReceipt receipt, ReadOnlyMemory<byte>? replacement,
        bool success, CancellationToken recoveryCancellationToken)
    {
        if (!ValidReceipt(receipt)) return Result(PortalOperationOutcome.Invalid);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(recoveryCancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(30));
        return await ExecuteAsync(receipt.RootId, async (db, root, marker, now, token) =>
        {
            if (!SameReceipt(marker, receipt)) return Result(PortalOperationOutcome.Stale);
            if (marker!.State is not (PortalOperationState.Prepared or PortalOperationState.MayHaveSent))
                return Result(PortalOperationOutcome.Stale, marker);
            if (!Matches(root, marker, receipt) || root!.Status != PortalRootStatus.Active) return Result(PortalOperationOutcome.Stale);
            if (marker.State == PortalOperationState.Prepared)
            {
                if (success) return Result(PortalOperationOutcome.Refused);
                Finish(marker, PortalOperationState.Aborted, now);
            }
            else
            {
                var rotating = root.OriginalApplication == marker.TargetApplication;
                if (!rotating)
                {
                    if (replacement.HasValue) return Result(PortalOperationOutcome.Invalid);
                    Finish(marker, success ? PortalOperationState.Succeeded : PortalOperationState.Failed, now, success ? root.CredentialVersion : null);
                }
                else if (success && replacement.HasValue && root.CredentialVersion < long.MaxValue &&
                    _protector.TryProtect(Context(root, root.CredentialVersion + 1), replacement.Value.Span, out var envelope))
                {
                    root.RefreshEnvelope = envelope; root.CredentialVersion++; root.UpdatedAt = now;
                    Finish(marker, PortalOperationState.Succeeded, now, root.CredentialVersion);
                }
                else
                {
                    root.Status = PortalRootStatus.Unusable; root.UpdatedAt = now;
                    Finish(marker, PortalOperationState.Unsafe, now);
                }
            }
            await db.SaveChangesAsync(token);
            return Result(marker.State == PortalOperationState.Unsafe ? PortalOperationOutcome.Unsafe : PortalOperationOutcome.Success, marker);
        }, budget.Token);
    }

    public Task<PortalOperationResult> ReadAsync(PortalOperationReceipt receipt, CancellationToken cancellationToken = default)
    {
        if (!ValidReceipt(receipt)) return Task.FromResult(Result(PortalOperationOutcome.Invalid));
        return ExecuteAsync(receipt.RootId, (db, root, marker, now, token) => Task.FromResult(
            SameReceipt(marker, receipt) ? Result(PortalOperationOutcome.Success, marker) : Result(PortalOperationOutcome.Stale)), cancellationToken);
    }

    /// <summary>Trusted internal invalidation of exactly one root. This is not Portal-local logout.</summary>
    public Task<PortalOperationResult> RevokeAsync(byte[] rootId, CancellationToken cancellationToken = default)
    {
        if (!ValidId(rootId)) return Task.FromResult(Result(PortalOperationOutcome.Invalid));
        return ExecuteAsync(rootId.ToArray(), async (db, root, marker, now, token) =>
        {
            if (root is null) return Result(PortalOperationOutcome.Refused);
            root.Status = PortalRootStatus.Revoked; root.UpdatedAt = now;
            if (marker is { State: PortalOperationState.Prepared or PortalOperationState.MayHaveSent }) Finish(marker, PortalOperationState.Revoked, now);
            await db.SaveChangesAsync(token);
            return Result(PortalOperationOutcome.Success, marker);
        }, cancellationToken);
    }

    /// <summary>Finite ordered selection; locked roots are skipped, without a global mutex or deletion.</summary>
    public async Task<PortalOperationOutcome> RecoverAsync(int batchSize = 100, CancellationToken cancellationToken = default)
    {
        if (batchSize is < 1 or > 1000) return PortalOperationOutcome.Invalid;
        try
        {
            await using var db = new PortalSessionDbContext(_options);
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            if (!await PortalOperationSchema.CompatibleAsync(db, cancellationToken)) return PortalOperationOutcome.Unavailable;
            var roots = await db.Roots.FromSqlInterpolated($"""
                SELECT r.* FROM portal_auth.portal_roots r
                JOIN portal_auth.portal_root_operations o ON o.root_id=r.id
                WHERE o.state IN (1,2) AND o.recovery_deadline <= clock_timestamp()
                ORDER BY o.recovery_deadline, r.id LIMIT {batchSize} FOR UPDATE OF r SKIP LOCKED
                """).ToListAsync(cancellationToken);
            foreach (var root in roots)
            {
                var marker = await MarkerAsync(db, root.Id, cancellationToken);
                var now = await NowAsync(db, cancellationToken);
                if (marker is null || marker.RecoveryDeadline > now || marker.State is not (PortalOperationState.Prepared or PortalOperationState.MayHaveSent)) continue;
                var state = marker.State == PortalOperationState.Prepared ? PortalOperationState.Aborted : PortalOperationState.Failed;
                if (root.Status == PortalRootStatus.Active && marker.State == PortalOperationState.MayHaveSent && root.OriginalApplication == marker.TargetApplication)
                { root.Status = PortalRootStatus.Unusable; root.UpdatedAt = now; state = PortalOperationState.Unsafe; }
                if (root.Status == PortalRootStatus.Revoked) state = PortalOperationState.Revoked;
                Finish(marker, state, now);
            }
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return PortalOperationOutcome.Success;
        }
        catch (OperationCanceledException) { return PortalOperationOutcome.Cancelled; }
        catch (Exception) { return PortalOperationOutcome.Unavailable; }
    }

    private async Task<PortalOperationResult> ExecuteAsync(byte[] id,
        Func<PortalSessionDbContext, PortalRoot?, PortalRootOperation?, DateTime, CancellationToken, Task<PortalOperationResult>> action,
        CancellationToken token)
    {
        PortalOperationResult? pending = null;
        try
        {
            {
                await using var db = new PortalSessionDbContext(_options);
                await using var transaction = await db.Database.BeginTransactionAsync(token);
                if (!await PortalOperationSchema.CompatibleAsync(db, token)) return Result(PortalOperationOutcome.Unavailable);
                var root = (await db.Roots.FromSqlInterpolated($"SELECT * FROM portal_auth.portal_roots WHERE id={id} FOR UPDATE").ToListAsync(token)).SingleOrDefault();
                var marker = root is null ? null : await MarkerAsync(db, id, token);
                var now = await NowAsync(db, token);
                pending = await action(db, root, marker, now, token);
                await transaction.CommitAsync(token);
            }
            var confirmed = pending; pending = null;
            return confirmed;
        }
        catch (OperationCanceledException) { return Result(PortalOperationOutcome.Cancelled); }
        catch (Exception) { return Result(PortalOperationOutcome.Unavailable); }
        finally { pending?.Dispose(); }
    }

    private static async Task<PortalRootOperation?> MarkerAsync(PortalSessionDbContext db, byte[] id, CancellationToken token)
        => (await db.Operations.FromSqlInterpolated($"SELECT * FROM portal_auth.portal_root_operations WHERE root_id={id} FOR UPDATE").ToListAsync(token)).SingleOrDefault();
    private static Task<DateTime> NowAsync(PortalSessionDbContext db, CancellationToken token)
        => db.Database.SqlQueryRaw<DateTime>("SELECT clock_timestamp() AS \"Value\"").SingleAsync(token);
    private static void Finish(PortalRootOperation marker, PortalOperationState state, DateTime now, long? version = null)
    { marker.State = state; marker.UpdatedAt = now; marker.ResultVersion = version; }
    private static bool Active(PortalRoot? root, DateTime now) => root is { Status: PortalRootStatus.Active } && root.CreatedAt <= now && now < root.AbsoluteDeadline;
    private static bool SameReceipt(PortalRootOperation? marker, PortalOperationReceipt receipt) => marker is not null && marker.RootId.SequenceEqual(receipt.RootId) && marker.OperationId.SequenceEqual(receipt.OperationId) && marker.Fence == receipt.Fence && marker.CredentialVersion == receipt.CredentialVersion;
    private static bool Matches(PortalRoot? root, PortalRootOperation? marker, PortalOperationReceipt receipt) => root is not null && root.CredentialVersion == receipt.CredentialVersion && SameReceipt(marker, receipt);
    private static bool ValidId(byte[]? id) => id?.Length == 32;
    private static bool ValidReceipt(PortalOperationReceipt? receipt) => receipt is not null && ValidId(receipt.RootId) && ValidId(receipt.OperationId) && receipt.Fence > 0 && receipt.CredentialVersion > 0;
    private static bool ValidText(string? text) { try { return text is not null && PortalStorageEncoding.Encode(text).Length > 0; } catch (Exception) { return false; } }
    private static PortalOperationResult Result(PortalOperationOutcome outcome, PortalRootOperation? marker = null, byte[]? refresh = null) => new()
    { Outcome = outcome, Receipt = marker is null ? null : new(marker.RootId, marker.OperationId, marker.Fence, marker.CredentialVersion), State = marker?.State, ResultVersion = marker?.ResultVersion, Refresh = refresh };
    private static PortalPayloadContext Context(PortalRoot root, long version) => new()
    { Purpose = PortalPayloadPurpose.RootRefresh, RootId = Convert.ToHexString(root.Id).ToLowerInvariant(), Issuer = root.Issuer, Subject = root.Subject, OriginalApplication = root.OriginalApplication, AuthenticationEpoch = root.AuthenticationEpoch, CredentialVersion = version };
    public override string ToString() => nameof(PortalRootOperations);
}
