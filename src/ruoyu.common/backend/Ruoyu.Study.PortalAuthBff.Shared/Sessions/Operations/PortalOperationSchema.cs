using Microsoft.EntityFrameworkCore;
using Ruoyu.Study.PortalAuthBff.Shared.Sessions.Persistence;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Operations;

/// <summary>PostgreSQL 15 catalog contract for the three supported migrations. Never stamps or repairs schema.</summary>
internal static class PortalOperationSchema
{
    private static readonly string[] Migrations = ["20261020000100_InitialPortalRoots", "20261020000200_PortalRootOperations", "20261020000300_PortalBrowserBindings"];
    private static readonly string[] Catalog =
    [
        "column|portal_auth.portal_browser_contexts|absolute_deadline|timestamp with time zone|true",
        "column|portal_auth.portal_browser_contexts|created_at|timestamp with time zone|true",
        "column|portal_auth.portal_browser_contexts|digest|bytea|true",
        "column|portal_auth.portal_browser_contexts|established|boolean|true",
        "column|portal_auth.portal_browser_contexts|updated_at|timestamp with time zone|true",
        "column|portal_auth.portal_root_operations|created_at|timestamp with time zone|true",
        "column|portal_auth.portal_root_operations|credential_version|bigint|true",
        "column|portal_auth.portal_root_operations|fence|bigint|true",
        "column|portal_auth.portal_root_operations|operation_id|bytea|true",
        "column|portal_auth.portal_root_operations|recovery_deadline|timestamp with time zone|true",
        "column|portal_auth.portal_root_operations|result_version|bigint|false",
        "column|portal_auth.portal_root_operations|root_id|bytea|true",
        "column|portal_auth.portal_root_operations|state|integer|true",
        "column|portal_auth.portal_root_operations|target_application|bytea|true",
        "column|portal_auth.portal_root_operations|updated_at|timestamp with time zone|true",
        "column|portal_auth.portal_roots|absolute_deadline|timestamp with time zone|true",
        "column|portal_auth.portal_roots|authentication_epoch|bytea|true",
        "column|portal_auth.portal_roots|browser_context_digest|bytea|true",
        "column|portal_auth.portal_roots|created_at|timestamp with time zone|true",
        "column|portal_auth.portal_roots|credential_version|bigint|true",
        "column|portal_auth.portal_roots|id|bytea|true",
        "column|portal_auth.portal_roots|issuer|bytea|true",
        "column|portal_auth.portal_roots|original_application|bytea|true",
        "column|portal_auth.portal_roots|refresh_envelope|bytea|false",
        "column|portal_auth.portal_roots|status|integer|true",
        "column|portal_auth.portal_roots|subject|bytea|true",
        "column|portal_auth.portal_roots|updated_at|timestamp with time zone|true",
        "column|portal_auth.portal_slots|absolute_deadline|timestamp with time zone|false",
        "column|portal_auth.portal_slots|authentication_epoch|bytea|false",
        "column|portal_auth.portal_slots|binding_digest|bytea|false",
        "column|portal_auth.portal_slots|context_digest|bytea|true",
        "column|portal_auth.portal_slots|created_at|timestamp with time zone|true",
        "column|portal_auth.portal_slots|generation|bigint|true",
        "column|portal_auth.portal_slots|issuer|bytea|false",
        "column|portal_auth.portal_slots|portal|integer|true",
        "column|portal_auth.portal_slots|root_id|bytea|false",
        "column|portal_auth.portal_slots|status|integer|true",
        "column|portal_auth.portal_slots|subject|bytea|false",
        "column|portal_auth.portal_slots|updated_at|timestamp with time zone|true",
        "constraint|portal_auth.portal_browser_contexts|ck_portal_browser_contexts_digest|CHECK ((octet_length(digest) = 32))|true|false",
        "constraint|portal_auth.portal_browser_contexts|ck_portal_browser_contexts_timestamps|CHECK ((isfinite(created_at) AND isfinite(updated_at) AND isfinite(absolute_deadline) AND (updated_at >= created_at) AND (absolute_deadline > created_at) AND (established OR (absolute_deadline = (created_at + '00:01:00'::interval)))))|true|false",
        "constraint|portal_auth.portal_browser_contexts|pk_portal_browser_contexts|PRIMARY KEY (digest)|true|false",
        "constraint|portal_auth.portal_root_operations|ck_portal_operations_credential_version|CHECK ((credential_version > 0))|true|false",
        "constraint|portal_auth.portal_root_operations|ck_portal_operations_fence|CHECK ((fence > 0))|true|false",
        "constraint|portal_auth.portal_root_operations|ck_portal_operations_operation_id|CHECK ((octet_length(operation_id) = 32))|true|false",
        "constraint|portal_auth.portal_root_operations|ck_portal_operations_result_version|CHECK ((((state = 4) AND (result_version IS NOT NULL) AND (result_version > 0) AND ((result_version = credential_version) OR ((result_version)::numeric = ((credential_version)::numeric + (1)::numeric)))) OR ((state <> 4) AND (result_version IS NULL))))|true|false",
        "constraint|portal_auth.portal_root_operations|ck_portal_operations_root_id|CHECK ((octet_length(root_id) = 32))|true|false",
        "constraint|portal_auth.portal_root_operations|ck_portal_operations_state|CHECK ((state = ANY (ARRAY[1, 2, 3, 4, 5, 6, 7])))|true|false",
        "constraint|portal_auth.portal_root_operations|ck_portal_operations_target_application|CHECK (((octet_length(target_application) >= 1) AND (octet_length(target_application) <= 2048)))|true|false",
        "constraint|portal_auth.portal_root_operations|ck_portal_operations_timestamps|CHECK ((isfinite(created_at) AND isfinite(updated_at) AND isfinite(recovery_deadline) AND (updated_at >= created_at) AND (recovery_deadline > created_at) AND (recovery_deadline <= (created_at + '00:01:00'::interval))))|true|false",
        "constraint|portal_auth.portal_root_operations|fk_portal_operations_root|FOREIGN KEY (root_id) REFERENCES portal_auth.portal_roots(id) ON DELETE RESTRICT|true|false",
        "constraint|portal_auth.portal_root_operations|pk_portal_root_operations|PRIMARY KEY (root_id)|true|false",
        "constraint|portal_auth.portal_roots|ck_portal_roots_active_envelope|CHECK (((status <> 1) OR (refresh_envelope IS NOT NULL)))|true|false",
        "constraint|portal_auth.portal_roots|ck_portal_roots_authentication_epoch|CHECK (((octet_length(authentication_epoch) >= 1) AND (octet_length(authentication_epoch) <= 2048)))|true|false",
        "constraint|portal_auth.portal_roots|ck_portal_roots_browser_context_digest|CHECK ((octet_length(browser_context_digest) = 32))|true|false",
        "constraint|portal_auth.portal_roots|ck_portal_roots_credential_version|CHECK ((credential_version > 0))|true|false",
        "constraint|portal_auth.portal_roots|ck_portal_roots_id|CHECK ((octet_length(id) = 32))|true|false",
        "constraint|portal_auth.portal_roots|ck_portal_roots_issuer|CHECK (((octet_length(issuer) >= 1) AND (octet_length(issuer) <= 2048)))|true|false",
        "constraint|portal_auth.portal_roots|ck_portal_roots_original_application|CHECK (((octet_length(original_application) >= 1) AND (octet_length(original_application) <= 2048)))|true|false",
        "constraint|portal_auth.portal_roots|ck_portal_roots_refresh_envelope|CHECK (((refresh_envelope IS NULL) OR (((octet_length(refresh_envelope) >= 2) AND (octet_length(refresh_envelope) <= 65536)) AND (get_byte(refresh_envelope, 0) = 1))))|true|false",
        "constraint|portal_auth.portal_roots|ck_portal_roots_status|CHECK ((status = ANY (ARRAY[1, 2, 3])))|true|false",
        "constraint|portal_auth.portal_roots|ck_portal_roots_subject|CHECK (((octet_length(subject) >= 1) AND (octet_length(subject) <= 2048)))|true|false",
        "constraint|portal_auth.portal_roots|ck_portal_roots_timestamps|CHECK ((isfinite(created_at) AND isfinite(absolute_deadline) AND isfinite(updated_at) AND (absolute_deadline > created_at) AND (updated_at >= created_at)))|true|false",
        "constraint|portal_auth.portal_roots|pk_portal_roots|PRIMARY KEY (id)|true|false",
        "constraint|portal_auth.portal_slots|ck_portal_slots_binding_digest|CHECK (((binding_digest IS NULL) OR (octet_length(binding_digest) = 32)))|true|false",
        "constraint|portal_auth.portal_slots|ck_portal_slots_binding|CHECK ((((status = 1) AND (binding_digest IS NULL) AND (root_id IS NULL) AND (issuer IS NULL) AND (subject IS NULL) AND (authentication_epoch IS NULL) AND (absolute_deadline IS NULL)) OR ((status = ANY (ARRAY[2, 3])) AND (binding_digest IS NOT NULL) AND (root_id IS NOT NULL) AND (issuer IS NOT NULL) AND (subject IS NOT NULL) AND (authentication_epoch IS NOT NULL) AND (absolute_deadline IS NOT NULL))))|true|false",
        "constraint|portal_auth.portal_slots|ck_portal_slots_context_digest|CHECK ((octet_length(context_digest) = 32))|true|false",
        "constraint|portal_auth.portal_slots|ck_portal_slots_epoch|CHECK (((authentication_epoch IS NULL) OR ((octet_length(authentication_epoch) >= 1) AND (octet_length(authentication_epoch) <= 2048))))|true|false",
        "constraint|portal_auth.portal_slots|ck_portal_slots_generation|CHECK ((generation > 0))|true|false",
        "constraint|portal_auth.portal_slots|ck_portal_slots_issuer|CHECK (((issuer IS NULL) OR ((octet_length(issuer) >= 1) AND (octet_length(issuer) <= 2048))))|true|false",
        "constraint|portal_auth.portal_slots|ck_portal_slots_portal|CHECK ((portal = ANY (ARRAY[1, 2, 3])))|true|false",
        "constraint|portal_auth.portal_slots|ck_portal_slots_root_id|CHECK (((root_id IS NULL) OR (octet_length(root_id) = 32)))|true|false",
        "constraint|portal_auth.portal_slots|ck_portal_slots_status|CHECK ((status = ANY (ARRAY[1, 2, 3])))|true|false",
        "constraint|portal_auth.portal_slots|ck_portal_slots_subject|CHECK (((subject IS NULL) OR ((octet_length(subject) >= 1) AND (octet_length(subject) <= 2048))))|true|false",
        "constraint|portal_auth.portal_slots|ck_portal_slots_timestamps|CHECK ((isfinite(created_at) AND isfinite(updated_at) AND (updated_at >= created_at) AND ((absolute_deadline IS NULL) OR (isfinite(absolute_deadline) AND (absolute_deadline > created_at)))))|true|false",
        "constraint|portal_auth.portal_slots|fk_portal_slots_context|FOREIGN KEY (context_digest) REFERENCES portal_auth.portal_browser_contexts(digest) ON DELETE RESTRICT|true|false",
        "constraint|portal_auth.portal_slots|fk_portal_slots_root|FOREIGN KEY (root_id) REFERENCES portal_auth.portal_roots(id) ON DELETE RESTRICT|true|false",
        "constraint|portal_auth.portal_slots|pk_portal_slots|PRIMARY KEY (context_digest, portal)|true|false",
        "index|ix_portal_operations_recovery|CREATE INDEX ix_portal_operations_recovery ON portal_auth.portal_root_operations USING btree (recovery_deadline, root_id) WHERE (state = ANY (ARRAY[1, 2]))",
        "index|ix_portal_roots_absolute_deadline|CREATE INDEX ix_portal_roots_absolute_deadline ON portal_auth.portal_roots USING btree (absolute_deadline)",
        "index|ix_portal_roots_browser_context_digest|CREATE INDEX ix_portal_roots_browser_context_digest ON portal_auth.portal_roots USING btree (browser_context_digest)",
        "index|ix_portal_slots_root_id|CREATE INDEX ix_portal_slots_root_id ON portal_auth.portal_slots USING btree (root_id)",
        "index|pk_portal_browser_contexts|CREATE UNIQUE INDEX pk_portal_browser_contexts ON portal_auth.portal_browser_contexts USING btree (digest)",
        "index|pk_portal_root_operations|CREATE UNIQUE INDEX pk_portal_root_operations ON portal_auth.portal_root_operations USING btree (root_id)",
        "index|pk_portal_roots|CREATE UNIQUE INDEX pk_portal_roots ON portal_auth.portal_roots USING btree (id)",
        "index|pk_portal_slots|CREATE UNIQUE INDEX pk_portal_slots ON portal_auth.portal_slots USING btree (context_digest, portal)",
    ];

    public static async Task<bool> CompatibleAsync(PortalSessionDbContext db, CancellationToken token)
    {
        // Schema locks remain compatible across workers but exclude DDL until this short transaction ends.
        await db.Database.ExecuteSqlRawAsync("LOCK TABLE portal_auth.portal_roots, portal_auth.portal_root_operations, portal_auth.portal_browser_contexts, portal_auth.portal_slots, portal_auth.\"__EFMigrationsHistory\" IN ACCESS SHARE MODE", token);
        if (!(await db.Database.GetAppliedMigrationsAsync(token)).SequenceEqual(Migrations)) return false;
        await db.Database.ExecuteSqlRawAsync("SET LOCAL search_path=pg_catalog", token);
        var actual = await db.Database.SqlQueryRaw<string>("""
            SELECT 'constraint|' || conrelid::regclass::text || '|' || conname || '|' || pg_get_constraintdef(oid) || '|' || convalidated::text || '|' || condeferrable::text AS "Value" FROM pg_constraint WHERE conrelid IN ('portal_auth.portal_roots'::regclass,'portal_auth.portal_root_operations'::regclass,'portal_auth.portal_browser_contexts'::regclass,'portal_auth.portal_slots'::regclass)
            UNION ALL
            SELECT 'column|' || attrelid::regclass::text || '|' || attname || '|' || format_type(atttypid,atttypmod) || '|' || attnotnull::text FROM pg_attribute WHERE attrelid IN ('portal_auth.portal_roots'::regclass,'portal_auth.portal_root_operations'::regclass,'portal_auth.portal_browser_contexts'::regclass,'portal_auth.portal_slots'::regclass) AND attnum>0 AND NOT attisdropped
            UNION ALL
            SELECT 'index|' || indexname || '|' || indexdef FROM pg_indexes WHERE schemaname='portal_auth' AND tablename IN ('portal_roots','portal_root_operations','portal_browser_contexts','portal_slots')
            """).ToListAsync(token);
        return actual.Order(StringComparer.Ordinal).SequenceEqual(Catalog, StringComparer.Ordinal);
    }
}
