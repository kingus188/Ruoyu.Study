using System.Data;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Operations;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Protection;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Admission;

/// <summary>
/// Opt-in storage boundary for an already validated direct grant. Invoke at most once per grant;
/// an unavailable/cancelled result can conceal a committed root and must never trigger replay.
/// Caller owns refresh memory and must keep it stable while pending, then clear it.
/// </summary>
public sealed class PortalRootAdmission
{
    // Separate namespace from all row operation locks. Held only by short admission transactions.
    internal const long AdmissionLock = 0x506F7274616C5231;
    private readonly DbContextOptions<PortalSessionDbContext> _options;
    private readonly PortalPayloadProtector _protector;
    private readonly PortalRootLimits _limits;

    public PortalRootAdmission(DbContextOptions<PortalSessionDbContext> options, PortalPayloadProtector protector,
        PortalRootLimits? limits = null)
    {
        _limits = limits ?? new PortalRootLimits();
        if (!_limits.Valid) throw new ArgumentException("Invalid Portal root limits.");
        _protector = protector;
        _options = PortalSessionOptions.Sanitize(options);
    }

    public async Task<PortalAdmissionResult> AdmitAsync(string issuer, string subject, string originalApplication,
        byte[] browserContextDigest, IdentityTokenGrant grant, ReadOnlyMemory<byte> refresh, DateTime absoluteDeadline,
        CancellationToken cancellationToken = default)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            PortalAdmissionResult pending;
            {
                await using var db = new PortalSessionDbContext(_options);
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, budget.Token);
                pending = await AdmitInTransactionAsync(db, issuer, subject, originalApplication, browserContextDigest,
                    grant, refresh, absoluteDeadline, budget.Token);
                if (pending.Outcome != PortalAdmissionOutcome.Success) return pending;
                await transaction.CommitAsync(budget.Token);
            }
            // Dispose/commit failures and lost acknowledgements never release a reference. No retries/readback.
            return budget.IsCancellationRequested ? Result(PortalAdmissionOutcome.Cancelled) : pending;
        }
        catch (OperationCanceledException) { return Result(PortalAdmissionOutcome.Cancelled); }
        catch (Exception) { return Result(PortalAdmissionOutcome.Unavailable); }
    }

    /// <summary>
    /// Single creation path for future in-library login composition. Use a sanitized context and an explicit
    /// ReadCommitted transaction; acquire admission before any root/binding locks. Success is UNCOMMITTED:
    /// discard on rollback/failure and expose nothing until the enclosing transaction confirms commit.
    /// Caller rolls back on every failure and never performs provider I/O while this transaction is open.
    /// </summary>
    internal async Task<PortalAdmissionResult> AdmitInTransactionAsync(PortalSessionDbContext db, string issuer,
        string subject, string originalApplication, byte[] browserContextDigest, IdentityTokenGrant grant,
        ReadOnlyMemory<byte> refresh, DateTime absoluteDeadline, CancellationToken cancellationToken)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(30));
        var token = budget.Token;
        try
        {
            token.ThrowIfCancellationRequested();
            if (db.Database.CurrentTransaction?.GetDbTransaction().IsolationLevel != IsolationLevel.ReadCommitted)
                return Result(PortalAdmissionOutcome.Invalid);
            if (grant is not (IdentityTokenGrant.Password or IdentityTokenGrant.Sms) || browserContextDigest?.Length != 32 ||
                refresh.Length is < 1 or > PortalPayloadProtector.MaxPlaintextBytes)
                return Result(PortalAdmissionOutcome.Invalid);
            byte[] issuerBytes, subjectBytes;
            DateTime deadline;
            try
            {
                issuerBytes = PortalStorageEncoding.Encode(issuer);
                subjectBytes = PortalStorageEncoding.Encode(subject);
                PortalStorageEncoding.Encode(originalApplication);
                deadline = PortalStorageEncoding.Timestamp(absoluteDeadline);
            }
            catch (Exception) { return Result(PortalAdmissionOutcome.Invalid); }
            var browser = browserContextDigest.ToArray();
            if (!await PortalOperationSchema.CompatibleAsync(db, token)) return Result(PortalAdmissionOutcome.Unavailable);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({AdmissionLock})", token);
            // READ COMMITTED sees every prior holder's committed insertion, including unknown acknowledgements.
            var now = await db.Database.SqlQueryRaw<DateTime>("SELECT clock_timestamp() AS \"Value\"").SingleAsync(token);
            if (deadline <= now) return Result(PortalAdmissionOutcome.Expired);
            var global = await db.Roots.LongCountAsync(token);
            var accounts = await db.Database.SqlQuery<long>($"SELECT count(*) AS \"Value\" FROM portal_auth.portal_roots WHERE issuer={issuerBytes} AND subject={subjectBytes}").SingleAsync(token);
            var browsers = await db.Database.SqlQuery<long>($"SELECT count(*) AS \"Value\" FROM portal_auth.portal_roots WHERE browser_context_digest={browser}").SingleAsync(token);
            if (global >= _limits.Global || accounts >= _limits.PerAccount || browsers >= _limits.PerBrowser)
                return Result(PortalAdmissionOutcome.Capacity);
            var id = RandomNumberGenerator.GetBytes(32);
            var epoch = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
            var context = new PortalPayloadContext
            {
                Purpose = PortalPayloadPurpose.RootRefresh, RootId = Convert.ToHexString(id).ToLowerInvariant(),
                Issuer = issuer, Subject = subject, OriginalApplication = originalApplication,
                AuthenticationEpoch = epoch, CredentialVersion = 1
            };
            // The protector alone owns and clears a transient plaintext copy; admission makes no copy.
            if (!_protector.TryProtect(context, refresh.Span, out var envelope)) return Result(PortalAdmissionOutcome.Unavailable);
            token.ThrowIfCancellationRequested();
            var appBytes = PortalStorageEncoding.Encode(originalApplication);
            var epochBytes = PortalStorageEncoding.Encode(epoch);
            // Recheck at the actual write boundary, after coordination/counting/protection. One DB instant
            // supplies both timestamps; microsecond deadline truncation can only shorten the bound.
            var inserted = await db.Database.ExecuteSqlInterpolatedAsync($"""
                WITH instant AS MATERIALIZED (SELECT clock_timestamp() AS now)
                INSERT INTO portal_auth.portal_roots
                    (id,browser_context_digest,issuer,subject,original_application,authentication_epoch,
                     credential_version,refresh_envelope,status,created_at,absolute_deadline,updated_at)
                SELECT {id},{browser},{issuerBytes},{subjectBytes},{appBytes},{epochBytes},1,{envelope},1,now,{deadline},now
                FROM instant WHERE now < {deadline}
                """, token);
            if (inserted != 1) return Result(PortalAdmissionOutcome.Expired);
            token.ThrowIfCancellationRequested();
            return new PortalAdmissionResult { Outcome = PortalAdmissionOutcome.Success,
                Root = new PortalRootReference(id, issuer, subject, epoch, deadline) };
        }
        catch (OperationCanceledException) { return Result(PortalAdmissionOutcome.Cancelled); }
        catch (Exception) { return Result(PortalAdmissionOutcome.Unavailable); }
    }

    private static PortalAdmissionResult Result(PortalAdmissionOutcome outcome) => new() { Outcome = outcome };
    public override string ToString() => nameof(PortalRootAdmission);
}
