using System.Data;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Admission;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Operations;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Protection;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Bindings;

/// <summary>
/// Trusted storage operations only. Call establishment at most once per validated direct grant.
/// No provider I/O, HTTP authentication, cookie writer, retry, cleanup or host activation lives here.
/// </summary>
public sealed class PortalBindings
{
    private readonly DbContextOptions<PortalSessionDbContext> _options;
    private readonly PortalRootAdmission _admission;
    private readonly PortalBindingLimits _limits;

    public PortalBindings(DbContextOptions<PortalSessionDbContext> options, PortalPayloadProtector protector,
        PortalBindingLimits? limits = null, PortalRootLimits? rootLimits = null)
    {
        _limits = limits ?? new PortalBindingLimits();
        if (!_limits.Valid) throw new ArgumentException("Invalid Portal binding limits.");
        _options = PortalSessionOptions.Sanitize(options);
        _admission = new PortalRootAdmission(_options, protector, rootLimits);
    }

    public Task<PortalBindingResult> BootstrapAsync(CancellationToken cancellationToken = default)
        => ExecuteAsync(async (db, token) =>
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({PortalRootAdmission.AdmissionLock})", token);
            if (await db.BrowserContexts.LongCountAsync(token) >= _limits.Contexts ||
                await db.Slots.LongCountAsync(token) > _limits.Slots - 3)
                return Result(PortalBindingOutcome.Capacity);
            var cookie = RandomNumberGenerator.GetBytes(32);
            try
            {
                var digest = SHA256.HashData(cookie);
                var now = await NowAsync(db, token);
                var deadline = now.AddSeconds(60);
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    INSERT INTO portal_auth.portal_browser_contexts (digest,established,created_at,updated_at,absolute_deadline)
                    VALUES ({digest},false,{now},{now},{deadline});
                    INSERT INTO portal_auth.portal_slots (context_digest,portal,generation,status,created_at,updated_at)
                    VALUES ({digest},1,1,1,{now},{now}),({digest},2,1,1,{now},{now}),({digest},3,1,1,{now},{now})
                    """, token);
                var result = new PortalBindingResult { Outcome = PortalBindingOutcome.Success, Cookie = cookie, AbsoluteDeadline = deadline };
                cookie = null;
                return result;
            }
            finally { if (cookie is not null) CryptographicOperations.ZeroMemory(cookie); }
        }, cancellationToken);

    /// <summary>Capture before awaiting a provider. A receipt is never a reusable authorization lease.</summary>
    public Task<PortalBindingResult> CaptureAsync(byte[] contextCookie, PortalKind portal, CancellationToken cancellationToken = default)
    {
        if (!ValidCookie(contextCookie) || !ValidPortal(portal)) return Task.FromResult(Result(PortalBindingOutcome.Invalid));
        var digest = SHA256.HashData(contextCookie);
        return ExecuteAsync(async (db, token) =>
        {
            var context = await ContextAsync(db, digest, token);
            var slot = await SlotAsync(db, digest, portal, token);
            var now = await NowAsync(db, token);
            if (!Live(context, now)) return Result(PortalBindingOutcome.Expired);
            return slot is null ? Result(PortalBindingOutcome.Refused) : new PortalBindingResult
                { Outcome = PortalBindingOutcome.Success, Slot = Receipt(slot), AbsoluteDeadline = context!.AbsoluteDeadline };
        }, cancellationToken);
    }

    public Task<PortalBindingResult> EstablishAsync(byte[] contextCookie, PortalSlotReceipt expected,
        string issuer, string subject, string originalApplication, IdentityTokenGrant grant,
        ReadOnlyMemory<byte> refresh, DateTime absoluteDeadline, CancellationToken cancellationToken = default)
    {
        if (!ValidCookie(contextCookie) || expected is null || !ValidPortal(expected.Portal))
            return Task.FromResult(Result(PortalBindingOutcome.Invalid));
        var digest = SHA256.HashData(contextCookie);
        if (!digest.SequenceEqual(expected.ContextDigest)) return Task.FromResult(Result(PortalBindingOutcome.Stale));
        return ExecuteAsync(async (db, token) =>
        {
            // Admission coordination precedes all row locks. Its newly inserted root is owned by this transaction.
            // Existing-root final readers lock root IDs first, then context digests, then Portal order.
            var admission = await _admission.AdmitInTransactionAsync(db, issuer, subject, originalApplication, digest,
                grant, refresh, absoluteDeadline, token);
            if (admission.Outcome != PortalAdmissionOutcome.Success) return Result(AdmissionOutcome(admission.Outcome));
            var root = admission.Root!;
            var context = await ContextAsync(db, digest, token);
            var slot = await SlotAsync(db, digest, expected.Portal, token);
            var now = await NowAsync(db, token);
            if (!Live(context, now) || root.AbsoluteDeadline <= now) return Result(PortalBindingOutcome.Expired);
            if (!Same(slot, expected)) return Result(PortalBindingOutcome.Stale);
            if (slot!.Generation == long.MaxValue) return Result(PortalBindingOutcome.Refused);
            var cookie = RandomNumberGenerator.GetBytes(32);
            try
            {
                var binding = SHA256.HashData(cookie);
                var deadline = root.AbsoluteDeadline;
                var issuerBytes = PortalStorageEncoding.Encode(issuer);
                var subjectBytes = PortalStorageEncoding.Encode(subject);
                var epoch = PortalStorageEncoding.Encode(root.AuthenticationEpoch);
                // One statement checks database time at the final write, after all waits and protection.
                var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
                    WITH instant AS MATERIALIZED (SELECT clock_timestamp() AS now)
                    UPDATE portal_auth.portal_slots SET generation=generation+1,status=2,binding_digest={binding},
                        root_id={root.RootId},issuer={issuerBytes},subject={subjectBytes},authentication_epoch={epoch},
                        absolute_deadline={deadline},updated_at=instant.now
                    FROM instant WHERE context_digest={digest} AND portal={(int)expected.Portal}
                        AND generation={expected.Generation} AND instant.now < {deadline} AND instant.now < {context!.AbsoluteDeadline}
                    """, token);
                if (changed != 1) return Result(PortalBindingOutcome.Expired);
                await Handoffs.PortalHandoffInvalidation.SourceAsync(db, digest, expected.Portal, expected.Generation, token);
                var contextDeadline = context.Established && context.AbsoluteDeadline > deadline ? context.AbsoluteDeadline : deadline;
                await db.Database.ExecuteSqlInterpolatedAsync($"""
                    UPDATE portal_auth.portal_browser_contexts SET established=true,absolute_deadline={contextDeadline},updated_at=clock_timestamp()
                    WHERE digest={digest}
                    """, token);
                // The old context deadline still fences a slow first login; a new deadline cannot revive it.
                now = await NowAsync(db, token);
                if (now >= context.AbsoluteDeadline || now >= deadline) return Result(PortalBindingOutcome.Expired);
                var result = new PortalBindingResult { Outcome = PortalBindingOutcome.Success, Cookie = cookie,
                    Root = root, Slot = new PortalSlotReceipt(digest, expected.Portal, expected.Generation + 1, binding), AbsoluteDeadline = deadline };
                cookie = null;
                return result;
            }
            finally { if (cookie is not null) CryptographicOperations.ZeroMemory(cookie); }
        }, cancellationToken);
    }

    public Task<PortalBindingResult> ResolveAsync(byte[] contextCookie, byte[] bindingCookie, PortalKind portal,
        string issuer, string subject, CancellationToken cancellationToken = default)
        => ExecuteAsync((db, token) => ResolveInTransactionAsync(db, contextCookie, bindingCookie, portal, issuer, subject, null, token), cancellationToken);

    /// <summary>
    /// Narrow final-writer fence. Requires sanitized ReadCommitted context and root-before-context-before-slot order.
    /// Locks remain owned by the caller's short transaction. Check all participating snapshots in deterministic order,
    /// recheck deadlines at the final write, and expose no authority before confirmed commit. No provider I/O here.
    /// </summary>
    internal static async Task<PortalBindingResult> ResolveInTransactionAsync(PortalSessionDbContext db,
        byte[] contextCookie, byte[] bindingCookie, PortalKind portal, string issuer, string subject,
        PortalSlotReceipt? expected, CancellationToken token)
    {
        if (db.Database.CurrentTransaction?.GetDbTransaction().IsolationLevel != IsolationLevel.ReadCommitted ||
            !ValidCookie(contextCookie) || !ValidCookie(bindingCookie) || !ValidPortal(portal) || !ValidText(issuer) || !ValidText(subject))
            return Result(PortalBindingOutcome.Invalid);
        if (!await PortalOperationSchema.CompatibleAsync(db, token)) return Result(PortalBindingOutcome.Unavailable);
        var digest = SHA256.HashData(contextCookie); var binding = SHA256.HashData(bindingCookie);
        // This first read only selects the root lock. The locked slot is re-read and compared below.
        var candidate = await db.Slots.AsNoTracking().SingleOrDefaultAsync(s => s.ContextDigest == digest && s.Portal == portal, token);
        if (candidate?.RootId is null) return Result(PortalBindingOutcome.Refused);
        var root = (await db.Roots.FromSqlInterpolated($"SELECT * FROM portal_auth.portal_roots WHERE id={candidate.RootId} FOR UPDATE")
            .AsNoTracking().ToListAsync(token)).SingleOrDefault();
        var context = await ContextAsync(db, digest, token);
        var slot = await SlotAsync(db, digest, portal, token);
        var now = await NowAsync(db, token);
        if (!Live(context, now) || slot?.AbsoluteDeadline <= now || root?.AbsoluteDeadline <= now) return Result(PortalBindingOutcome.Expired);
        if (expected is not null && !Same(slot, expected)) return Result(PortalBindingOutcome.Stale);
        if (slot is not { Status: PortalSlotStatus.Active } || !Matches(slot, binding, issuer, subject) ||
            !Same(slot, Receipt(candidate)) || root is not { Status: PortalRootStatus.Active } ||
            !root.Id.SequenceEqual(slot.RootId!) || !root.BrowserContextDigest.SequenceEqual(digest) ||
            root.Issuer != issuer || root.Subject != subject || root.AuthenticationEpoch != slot.AuthenticationEpoch ||
            root.CreatedAt > now || slot.CreatedAt > now || slot.AbsoluteDeadline > root.AbsoluteDeadline)
            return Result(PortalBindingOutcome.Refused);
        return new PortalBindingResult { Outcome = PortalBindingOutcome.Success, Slot = Receipt(slot), AbsoluteDeadline = slot.AbsoluteDeadline,
            Root = new PortalRootReference(root.Id, issuer, subject, root.AuthenticationEpoch, root.AbsoluteDeadline) };
    }

    public Task<PortalBindingResult> InvalidateAsync(byte[] contextCookie, byte[] bindingCookie, PortalKind portal,
        string issuer, string subject, CancellationToken cancellationToken = default)
    {
        if (!ValidCookie(contextCookie) || !ValidCookie(bindingCookie) || !ValidPortal(portal) || !ValidText(issuer) || !ValidText(subject))
            return Task.FromResult(Result(PortalBindingOutcome.Invalid));
        var digest = SHA256.HashData(contextCookie); var binding = SHA256.HashData(bindingCookie);
        return ExecuteAsync(async (db, token) =>
        {
            // Never lock roots or operation markers: logout must progress while provider work/rotation is pending.
            var context = await ContextAsync(db, digest, token);
            var slot = await SlotAsync(db, digest, portal, token);
            var now = await NowAsync(db, token);
            if (!Live(context, now) || slot?.AbsoluteDeadline <= now) return Result(PortalBindingOutcome.Expired);
            if (slot is null || !Matches(slot, binding, issuer, subject)) return Result(PortalBindingOutcome.Stale);
            var deadline = context!.AbsoluteDeadline < slot.AbsoluteDeadline!.Value ? context.AbsoluteDeadline : slot.AbsoluteDeadline.Value;
            if (slot.Status == PortalSlotStatus.Revoked) return new PortalBindingResult
                { Outcome = PortalBindingOutcome.AlreadyInvalidated, AbsoluteDeadline = deadline };
            if (slot.Status != PortalSlotStatus.Active || slot.Generation == long.MaxValue) return Result(PortalBindingOutcome.Refused);
            var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
                WITH instant AS MATERIALIZED (SELECT clock_timestamp() AS now)
                UPDATE portal_auth.portal_slots SET status=3,generation=generation+1,updated_at=instant.now
                FROM instant WHERE context_digest={digest} AND portal={(int)portal} AND generation={slot.Generation}
                    AND instant.now < absolute_deadline AND instant.now < {context!.AbsoluteDeadline}
                """, token);
            if (changed == 1) await Handoffs.PortalHandoffInvalidation.SourceAsync(db, digest, portal, slot.Generation, token);
            return new PortalBindingResult { Outcome = changed == 1 ? PortalBindingOutcome.Success : PortalBindingOutcome.Expired, AbsoluteDeadline = deadline };
        }, cancellationToken);
    }

    private async Task<PortalBindingResult> ExecuteAsync(Func<PortalSessionDbContext, CancellationToken, Task<PortalBindingResult>> action,
        CancellationToken cancellationToken)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(30));
        PortalBindingResult? pending = null;
        try
        {
            {
                await using var db = new PortalSessionDbContext(_options);
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, budget.Token);
                if (!await PortalOperationSchema.CompatibleAsync(db, budget.Token)) return Result(PortalBindingOutcome.Unavailable);
                pending = await action(db, budget.Token);
                if (pending.Outcome is not (PortalBindingOutcome.Success or PortalBindingOutcome.AlreadyInvalidated))
                    return Result(pending.Outcome);
                if (pending.AbsoluteDeadline is { } deadline && await NowAsync(db, budget.Token) >= deadline)
                    return Result(PortalBindingOutcome.Expired);
                await transaction.CommitAsync(budget.Token);
            }
            if (budget.IsCancellationRequested) return Result(PortalBindingOutcome.Cancelled);
            var confirmed = pending; pending = null;
            return confirmed;
        }
        catch (OperationCanceledException) { return Result(PortalBindingOutcome.Cancelled); }
        catch (Exception) { return Result(PortalBindingOutcome.Unavailable); }
        finally { pending?.Dispose(); }
    }

    private static async Task<PortalBrowserContext?> ContextAsync(PortalSessionDbContext db, byte[] digest, CancellationToken token)
        => (await db.BrowserContexts.FromSqlInterpolated($"SELECT * FROM portal_auth.portal_browser_contexts WHERE digest={digest} FOR UPDATE")
            .AsNoTracking().ToListAsync(token)).SingleOrDefault();
    private static async Task<PortalSlot?> SlotAsync(PortalSessionDbContext db, byte[] digest, PortalKind portal, CancellationToken token)
        => (await db.Slots.FromSqlInterpolated($"SELECT * FROM portal_auth.portal_slots WHERE context_digest={digest} AND portal={(int)portal} FOR UPDATE")
            .AsNoTracking().ToListAsync(token)).SingleOrDefault();
    private static Task<DateTime> NowAsync(PortalSessionDbContext db, CancellationToken token)
        => db.Database.SqlQueryRaw<DateTime>("SELECT clock_timestamp() AS \"Value\"").SingleAsync(token);
    private static bool Live(PortalBrowserContext? context, DateTime now) => context is not null && context.CreatedAt <= now && now < context.AbsoluteDeadline;
    private static bool Matches(PortalSlot slot, byte[] binding, string issuer, string subject)
        => slot.BindingDigest is not null && CryptographicOperations.FixedTimeEquals(slot.BindingDigest, binding) && slot.Issuer == issuer && slot.Subject == subject;
    private static bool Same(PortalSlot? slot, PortalSlotReceipt receipt)
        => slot is not null && slot.ContextDigest.SequenceEqual(receipt.ContextDigest) && slot.Portal == receipt.Portal && slot.Generation == receipt.Generation &&
            (slot.BindingDigest is null ? receipt.BindingDigest is null : receipt.BindingDigest is { } digest && slot.BindingDigest.SequenceEqual(digest));
    private static PortalSlotReceipt Receipt(PortalSlot slot) => new(slot.ContextDigest, slot.Portal, slot.Generation, slot.BindingDigest);
    private static bool ValidCookie(byte[]? value) => value?.Length == 32;
    private static bool ValidPortal(PortalKind portal) => portal is PortalKind.Student or PortalKind.Teacher or PortalKind.Assistant;
    private static bool ValidText(string? value) { try { return value is not null && PortalStorageEncoding.Encode(value).Length > 0; } catch (Exception) { return false; } }
    private static PortalBindingResult Result(PortalBindingOutcome outcome) => new() { Outcome = outcome };
    private static PortalBindingOutcome AdmissionOutcome(PortalAdmissionOutcome outcome) => outcome switch
    {
        PortalAdmissionOutcome.Invalid => PortalBindingOutcome.Invalid, PortalAdmissionOutcome.Expired => PortalBindingOutcome.Expired,
        PortalAdmissionOutcome.Capacity => PortalBindingOutcome.Capacity, PortalAdmissionOutcome.Cancelled => PortalBindingOutcome.Cancelled,
        _ => PortalBindingOutcome.Unavailable
    };
    public override string ToString() => nameof(PortalBindings);
}
