using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Bindings;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Handoffs;

internal static class PortalHandoffInvalidation
{
    // Caller holds context and slot. No root/operation locks, including for unrelated roots.
    internal static async Task SourceAsync(PortalSessionDbContext db, byte[] context, PortalKind portal, long generation, CancellationToken token)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            WITH locked AS MATERIALIZED (
                SELECT handle_digest FROM portal_auth.portal_handoffs
                WHERE context_digest={context} AND source_portal={(int)portal} AND source_generation={generation}
                    AND state IN (1,2) ORDER BY handle_digest FOR UPDATE)
            UPDATE portal_auth.portal_handoffs h SET state=5,updated_at=clock_timestamp()
            FROM locked WHERE h.handle_digest=locked.handle_digest
            """, token);
    }
}
