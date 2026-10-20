using System.Data;
using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Operations;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Cleanup;

/// <summary>Opt-in bounded expiry reclamation. No key, provider call, recovery or scheduler.</summary>
public sealed class PortalSessionCleanup
{
    private readonly DbContextOptions<PortalSessionDbContext> _options;
    public PortalSessionCleanup(DbContextOptions<PortalSessionDbContext> options) => _options = PortalSessionOptions.Sanitize(options);

    public async Task<PortalCleanupResult> CleanupAsync(int batchSize = 100, CancellationToken cancellationToken = default)
    {
        var result = new PortalCleanupResult();
        if (batchSize is < 1 or > 1000) { result.Outcome = PortalCleanupOutcome.Invalid; return result; }
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            // A cursor belongs only to this invocation and phase. Skipped hints cannot hide later work.
            // At most one hint/three slot roots are materialized; only eligible work uses the batch allowance.
            for (var phase = 0; phase < 3; phase++)
            {
                byte[] after = [];
                var candidates = 0;
                var exhausted = false;
                while (candidates < batchSize && !exhausted)
                {
                    budget.Token.ThrowIfCancellationRequested();
                    PortalCleanupResult? pending = null;
                    {
                        await using var db = new PortalSessionDbContext(_options);
                        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, budget.Token);
                        if (!await PortalOperationSchema.CompatibleAsync(db, budget.Token))
                        { result.Outcome = PortalCleanupOutcome.Unavailable; return result; }
                        // Share the schema check/locks across a bounded run of busy hints, not row locks.
                        // A failed hint rolls back to this savepoint before the next root is acquired.
                        await transaction.CreateSavepointAsync("cleanup_hint", budget.Token);
                        for (var scanned = 0; scanned < 128; scanned++)
                        {
                            budget.Token.ThrowIfCancellationRequested();
                            var hint = await HintAsync(db, phase, after, budget.Token);
                            if (hint is null) { exhausted = true; break; }
                            pending = phase switch
                            {
                                0 => await HandoffAsync(db, hint, budget.Token),
                                1 => await ContextAsync(db, hint, budget.Token),
                                _ => await RootAsync(db, hint, budget.Token)
                            };
                            after = hint;
                            if (pending is not null) break;
                            await transaction.RollbackToSavepointAsync("cleanup_hint", budget.Token);
                            result.Skipped++;
                        }
                        if (pending is not null) await transaction.CommitAsync(budget.Token);
                    }
                    // Disposal is part of confirmation. Never count an unknown commit or compensate it.
                    if (pending is not null) { result.Add(pending); candidates++; }
                }
            }
            budget.Token.ThrowIfCancellationRequested();
        }
        catch (OperationCanceledException) { result.Outcome = PortalCleanupOutcome.Cancelled; }
        catch (Exception) { result.Outcome = PortalCleanupOutcome.Unavailable; }
        return result;
    }

    private static async Task<byte[]?> HintAsync(PortalSessionDbContext db, int phase, byte[] after, CancellationToken token)
    {
        // These are nonlocking hints, not authorization. Every predicate is checked again under locks.
        var query = phase switch
        {
            0 => db.Database.SqlQuery<byte[]>($"""
                SELECT h.handle_digest AS "Value" FROM portal_auth.portal_handoffs h
                WHERE h.handle_digest>{after} AND (
                    (h.completion_deadline<=clock_timestamp() AND NOT h.consumed) OR
                    (h.handle_deadline<=clock_timestamp() AND (h.completion_deadline IS NULL OR h.completion_deadline<=clock_timestamp())
                        AND NOT EXISTS (SELECT 1 FROM portal_auth.portal_root_operations o WHERE o.root_id=h.root_id AND o.state IN (1,2))))
                ORDER BY h.handle_digest LIMIT 1
                """),
            1 => db.Database.SqlQuery<byte[]>($"""
                SELECT c.digest AS "Value" FROM portal_auth.portal_browser_contexts c
                WHERE c.digest>{after} AND c.absolute_deadline<=clock_timestamp()
                    AND NOT EXISTS (SELECT 1 FROM portal_auth.portal_handoffs h WHERE h.context_digest=c.digest)
                    AND NOT EXISTS (SELECT 1 FROM portal_auth.portal_slots s JOIN portal_auth.portal_roots r ON r.id=s.root_id
                        WHERE s.context_digest=c.digest AND (r.absolute_deadline>clock_timestamp() OR EXISTS
                            (SELECT 1 FROM portal_auth.portal_root_operations o WHERE o.root_id=r.id AND o.state IN (1,2))))
                ORDER BY c.digest LIMIT 1
                """),
            _ => db.Database.SqlQuery<byte[]>($"""
                SELECT r.id AS "Value" FROM portal_auth.portal_roots r
                WHERE r.id>{after} AND r.absolute_deadline<=clock_timestamp()
                    AND NOT EXISTS (SELECT 1 FROM portal_auth.portal_root_operations o WHERE o.root_id=r.id AND o.state IN (1,2))
                    AND (r.refresh_envelope IS NOT NULL OR (NOT EXISTS (SELECT 1 FROM portal_auth.portal_slots s WHERE s.root_id=r.id)
                        AND NOT EXISTS (SELECT 1 FROM portal_auth.portal_handoffs h WHERE h.root_id=r.id)))
                ORDER BY r.id LIMIT 1
                """)
        };
        return (await query.ToListAsync(token)).SingleOrDefault();
    }

    // Null means a busy/missing root or marker. Root lock also fences marker insertion/replacement.
    private static async Task<RootMetadata?> LockRootAsync(PortalSessionDbContext db, byte[] id, CancellationToken token)
    {
        var root = (await db.Database.SqlQuery<RootMetadata>($"""
            SELECT absolute_deadline AS "Deadline" FROM portal_auth.portal_roots WHERE id={id} FOR UPDATE SKIP LOCKED
            """).ToListAsync(token)).SingleOrDefault();
        if (root is null) return null;
        var markers = await db.Database.SqlQuery<int>($"""
            SELECT state AS "Value" FROM portal_auth.portal_root_operations WHERE root_id={id} FOR UPDATE SKIP LOCKED
            """).ToListAsync(token);
        if (markers.Count == 0 && await db.Operations.AnyAsync(o => o.RootId == id, token)) return null;
        root.Unresolved = markers.Count != 0 && markers[0] is 1 or 2;
        return root;
    }

    private static async Task<PortalCleanupResult?> HandoffAsync(PortalSessionDbContext db, byte[] id, CancellationToken token)
    {
        var rootId = await db.Handoffs.Where(h => h.HandleDigest == id).Select(h => h.RootId).SingleOrDefaultAsync(token);
        if (rootId is null) return null;
        var root = await LockRootAsync(db, rootId, token);
        if (root is null) return null;
        var locked = await db.Database.SqlQuery<byte[]>($"""
            SELECT handle_digest AS "Value" FROM portal_auth.portal_handoffs WHERE handle_digest={id} AND root_id={rootId} FOR UPDATE SKIP LOCKED
            """).ToListAsync(token);
        if (locked.Count == 0) return null;
        // clock_timestamp is evaluated after locks and at the destructive statement, never from the hint.
        if (!root.Unresolved)
        {
            var deleted = await db.Database.ExecuteSqlInterpolatedAsync($"""
                DELETE FROM portal_auth.portal_handoffs WHERE handle_digest={id} AND root_id={rootId}
                    AND handle_deadline<=clock_timestamp() AND (completion_deadline IS NULL OR completion_deadline<=clock_timestamp())
                """, token);
            if (deleted == 1) return new() { Candidates = 1, HandoffsDeleted = 1 };
        }
        var cleared = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE portal_auth.portal_handoffs SET consumed=true,completion_envelope=NULL,updated_at=clock_timestamp()
            WHERE handle_digest={id} AND root_id={rootId} AND completion_deadline<=clock_timestamp() AND NOT consumed
            """, token);
        return cleared == 1 ? new() { Candidates = 1, CompletionsCleared = 1 } : null;
    }

    private static async Task<PortalCleanupResult?> ContextAsync(PortalSessionDbContext db, byte[] id, CancellationToken token)
    {
        var captured = await SlotRootsAsync(db, id, token);
        var roots = captured.Where(s => s.RootId is not null).Select(s => s.RootId!).Distinct(ByteComparer.Instance).Order(ByteComparer.Instance).ToArray();
        foreach (var rootId in roots)
        {
            var root = await LockRootAsync(db, rootId, token);
            if (root is null || root.Unresolved || root.Deadline > await NowAsync(db, token)) return null;
        }
        var contexts = await db.Database.SqlQuery<byte[]>($"""
            SELECT digest AS "Value" FROM portal_auth.portal_browser_contexts
            WHERE digest={id} AND absolute_deadline<=clock_timestamp() FOR UPDATE SKIP LOCKED
            """).ToListAsync(token);
        if (contexts.Count == 0) return null;
        var slots = await db.Database.SqlQuery<SlotMetadata>($"""
            SELECT portal AS "Portal",root_id AS "RootId" FROM portal_auth.portal_slots
            WHERE context_digest={id} ORDER BY portal FOR UPDATE SKIP LOCKED
            """).ToListAsync(token);
        // Captures can change while acquiring roots. Never acquire another root below context/slot locks.
        if (slots.Count != 3 || captured.Count != 3 || slots.Where((s, i) => s.Portal != captured[i].Portal || !ByteComparer.Instance.Equals(s.RootId, captured[i].RootId)).Any()) return null;
        if (await db.Handoffs.AnyAsync(h => h.ContextDigest == id, token)) return null;
        // Context lock and restrictive FKs close concurrent insert/reference races. No admission lock is needed.
        var removed = await db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM portal_auth.portal_slots WHERE context_digest={id}
                AND EXISTS (SELECT 1 FROM portal_auth.portal_browser_contexts c WHERE c.digest={id} AND c.absolute_deadline<=clock_timestamp())
            """, token);
        if (removed != 3) throw new InvalidOperationException("Portal cleanup context changed.");
        var contextsRemoved = await db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM portal_auth.portal_browser_contexts WHERE digest={id} AND absolute_deadline<=clock_timestamp()
            """, token);
        if (contextsRemoved != 1) throw new InvalidOperationException("Portal cleanup context changed.");
        return new() { Candidates = 1, ContextsDeleted = 1, SlotsDeleted = 3 };
    }

    private static async Task<PortalCleanupResult?> RootAsync(PortalSessionDbContext db, byte[] id, CancellationToken token)
    {
        var root = await LockRootAsync(db, id, token);
        if (root is null || root.Unresolved || root.Deadline > await NowAsync(db, token)) return null;
        if (!await db.Slots.AnyAsync(s => s.RootId == id, token) && !await db.Handoffs.AnyAsync(h => h.RootId == id, token))
        {
            var markers = await db.Database.ExecuteSqlInterpolatedAsync($"""
                DELETE FROM portal_auth.portal_root_operations WHERE root_id={id} AND state NOT IN (1,2)
                """, token);
            var removed = await db.Database.ExecuteSqlInterpolatedAsync($"""
                DELETE FROM portal_auth.portal_roots WHERE id={id} AND absolute_deadline<=clock_timestamp()
                    AND NOT EXISTS (SELECT 1 FROM portal_auth.portal_slots s WHERE s.root_id={id})
                    AND NOT EXISTS (SELECT 1 FROM portal_auth.portal_handoffs h WHERE h.root_id={id})
                """, token);
            if (removed != 1) throw new InvalidOperationException("Portal cleanup root changed.");
            return new() { Candidates = 1, RootsDeleted = 1, MarkersDeleted = markers };
        }
        var cleared = await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE portal_auth.portal_roots SET refresh_envelope=NULL,status=CASE WHEN status=1 THEN 2 ELSE status END,updated_at=clock_timestamp()
            WHERE id={id} AND absolute_deadline<=clock_timestamp() AND refresh_envelope IS NOT NULL
            """, token);
        return cleared == 1 ? new() { Candidates = 1, RefreshesCleared = 1 } : null;
    }

    private static Task<List<SlotMetadata>> SlotRootsAsync(PortalSessionDbContext db, byte[] id, CancellationToken token)
        => db.Database.SqlQuery<SlotMetadata>($"""
            SELECT portal AS "Portal",root_id AS "RootId" FROM portal_auth.portal_slots WHERE context_digest={id} ORDER BY portal
            """).ToListAsync(token);
    private static Task<DateTime> NowAsync(PortalSessionDbContext db, CancellationToken token)
        => db.Database.SqlQueryRaw<DateTime>("SELECT clock_timestamp() AS \"Value\"").SingleAsync(token);
    private sealed class RootMetadata
    {
        public DateTime Deadline { get; set; }
        [System.ComponentModel.DataAnnotations.Schema.NotMapped] public bool Unresolved { get; set; }
    }
    private sealed class SlotMetadata { public int Portal { get; set; } public byte[]? RootId { get; set; } }
    private sealed class ByteComparer : IEqualityComparer<byte[]?>, IComparer<byte[]>
    {
        internal static readonly ByteComparer Instance = new();
        public bool Equals(byte[]? x, byte[]? y) => x is null ? y is null : y is not null && x.AsSpan().SequenceEqual(y);
        public int GetHashCode(byte[]? obj) => obj is null ? 0 : BitConverter.ToInt32(obj);
        public int Compare(byte[]? x, byte[]? y) => x.AsSpan().SequenceCompareTo(y);
    }
    public override string ToString() => nameof(PortalSessionCleanup);
}
