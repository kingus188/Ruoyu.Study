using Microsoft.EntityFrameworkCore;
using System.Data.Common;

namespace Ruoyu.Study.Common.StorageReferences;

public static class StorageReferenceSchema
{
    public const string MistakeMigration = "20261003030001_AddStorageReferenceSnapshots";
    public static readonly string[] Columns = [
        "storage_reference_snapshot|snapshot_id|uuid|N", "storage_reference_snapshot|requester|text|N",
        "storage_reference_snapshot|provider|text|N", "storage_reference_snapshot|version|text|N",
        "storage_reference_snapshot|created_at|timestamp with time zone|N", "storage_reference_snapshot|expires_at|timestamp with time zone|N",
        "storage_reference_snapshot|coverage|text|N", "storage_reference_snapshot|keys|jsonb|N",
        "storage_reference_snapshot|entry_count|integer|N", "storage_reference_snapshot|sha256|text|N"];
    public static readonly string[] Indexes = ["PK_storage_reference_snapshot|storage_reference_snapshot|snapshot_id|U", "IX_storage_reference_snapshot_expiry|storage_reference_snapshot|expires_at|N"];
    public static readonly string[] Constraints = ["PK_storage_reference_snapshot|p|snapshot_id|-|-|-|V"];
    public static readonly string[] Triggers = [
        "storage_reference_snapshot|trg_reference_snapshot|27|guard_storage_reference_snapshot|False|False",
        "storage_reference_snapshot|trg_reference_snapshot_truncate|34|guard_storage_reference_snapshot|False|False"];
    public const string GuardBody = """
        BEGIN
          IF TG_OP='DELETE' AND OLD.expires_at <= clock_timestamp() THEN RETURN OLD; END IF;
          RAISE EXCEPTION 'reference_snapshot_immutable';
        END
        """;
    public static readonly string Sql = """
        CREATE TABLE IF NOT EXISTS storage_reference_snapshot (
          snapshot_id uuid NOT NULL,
          requester text NOT NULL,
          provider text NOT NULL,
          version text NOT NULL,
          created_at timestamp with time zone NOT NULL,
          expires_at timestamp with time zone NOT NULL,
          coverage text NOT NULL,
          keys jsonb NOT NULL,
          entry_count integer NOT NULL,
          sha256 text NOT NULL,
          CONSTRAINT "PK_storage_reference_snapshot" PRIMARY KEY(snapshot_id)
        );
        CREATE INDEX IF NOT EXISTS "IX_storage_reference_snapshot_expiry" ON storage_reference_snapshot(expires_at);
        """ + $"""
        CREATE OR REPLACE FUNCTION guard_storage_reference_snapshot() RETURNS trigger LANGUAGE plpgsql AS $body$
        {GuardBody}
        $body$;
        DROP TRIGGER IF EXISTS trg_reference_snapshot ON storage_reference_snapshot;
        CREATE TRIGGER trg_reference_snapshot BEFORE UPDATE OR DELETE ON storage_reference_snapshot
          FOR EACH ROW EXECUTE FUNCTION guard_storage_reference_snapshot();
        DROP TRIGGER IF EXISTS trg_reference_snapshot_truncate ON storage_reference_snapshot;
        CREATE TRIGGER trg_reference_snapshot_truncate BEFORE TRUNCATE ON storage_reference_snapshot
          FOR EACH STATEMENT EXECUTE FUNCTION guard_storage_reference_snapshot();
        """;

    public const string DownSql = """
        DO $body$ BEGIN
          IF EXISTS(SELECT 1 FROM storage_reference_snapshot) THEN RAISE EXCEPTION 'nonempty_reference_snapshot_downgrade'; END IF;
        END $body$;
        DROP TABLE storage_reference_snapshot;
        DROP FUNCTION guard_storage_reference_snapshot();
        """;

    public static void Configure(ModelBuilder model)
    {
        model.Entity<StorageReferenceSnapshot>(entity =>
        {
            entity.ToTable("storage_reference_snapshot");
            entity.HasKey(row => row.SnapshotId).HasName("PK_storage_reference_snapshot");
            entity.Property(row => row.SnapshotId).HasColumnName("snapshot_id").ValueGeneratedNever();
            entity.Property(row => row.Requester).HasColumnName("requester");
            entity.Property(row => row.Provider).HasColumnName("provider");
            entity.Property(row => row.Version).HasColumnName("version");
            entity.Property(row => row.CreatedAt).HasColumnName("created_at");
            entity.Property(row => row.ExpiresAt).HasColumnName("expires_at");
            entity.Property(row => row.Coverage).HasColumnName("coverage");
            entity.Property(row => row.Keys).HasColumnName("keys").HasColumnType("jsonb");
            entity.Property(row => row.EntryCount).HasColumnName("entry_count");
            entity.Property(row => row.Sha256).HasColumnName("sha256");
            entity.HasIndex(row => row.ExpiresAt).HasDatabaseName("IX_storage_reference_snapshot_expiry");
        });
    }

    public static async Task VerifyExistingAsync(DbConnection connection, CancellationToken token)
    {
        var close = connection.State != System.Data.ConnectionState.Open;
        if (close) await connection.OpenAsync(token);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT to_regclass('public.storage_reference_snapshot') IS NOT NULL";
            if (!(bool)(await command.ExecuteScalarAsync(token) ?? false)) return;
            command.CommandText = """
                SELECT relkind='r' AND relpersistence='p' AND NOT relrowsecurity AND NOT relforcerowsecurity
                FROM pg_class WHERE oid='public.storage_reference_snapshot'::regclass
                """;
            if (!(bool)(await command.ExecuteScalarAsync(token) ?? false)) throw new InvalidOperationException("Reference snapshot relation incompatible.");
            command.CommandText = """
                SELECT count(*) FROM pg_attribute a
                WHERE a.attrelid='public.storage_reference_snapshot'::regclass AND a.attnum>0 AND NOT a.attisdropped
                  AND (a.atthasdef OR a.attidentity<>'' OR a.attgenerated<>'' OR a.attinhcount<>0)
                """;
            if ((long)(await command.ExecuteScalarAsync(token) ?? -1L) != 0) throw new InvalidOperationException("Reference snapshot defaults incompatible.");
            command.CommandText = """
                SELECT c.relname||'|'||a.attname||'|'||format_type(a.atttypid,a.atttypmod)||'|'||CASE WHEN a.attnotnull THEN 'N' ELSE 'Y' END
                FROM pg_attribute a JOIN pg_class c ON c.oid=a.attrelid
                WHERE c.oid='public.storage_reference_snapshot'::regclass AND a.attnum>0 AND NOT a.attisdropped
                """;
            var found = new HashSet<string>(StringComparer.Ordinal);
            await using (var reader = await command.ExecuteReaderAsync(token))
                while (await reader.ReadAsync(token)) found.Add(reader.GetString(0));
            if (!found.SetEquals(Columns)) throw new InvalidOperationException("Reference snapshot schema incompatible.");
            command.CommandText = """
                SELECT ci.relname||'|'||ct.relname||'|'||
                    array_to_string(ARRAY(SELECT a.attname FROM unnest(i.indkey::smallint[]) WITH ORDINALITY k(n,pos)
                      JOIN pg_attribute a ON a.attrelid=i.indrelid AND a.attnum=k.n ORDER BY k.pos),',')||'|'||
                    CASE WHEN i.indisunique THEN 'U' ELSE 'N' END,
                    i.indisvalid AND i.indisready AND i.indislive AND i.indpred IS NULL AND i.indexprs IS NULL
                        AND i.indnkeyatts=i.indnatts AND am.amname='btree'
                FROM pg_index i JOIN pg_class ci ON ci.oid=i.indexrelid JOIN pg_class ct ON ct.oid=i.indrelid
                    JOIN pg_am am ON am.oid=ci.relam
                WHERE i.indrelid='public.storage_reference_snapshot'::regclass
                """;
            found.Clear();
            await using (var reader = await command.ExecuteReaderAsync(token))
                while (await reader.ReadAsync(token))
                {
                    if (!reader.GetBoolean(1)) throw new InvalidOperationException("Reference snapshot index incompatible.");
                    found.Add(reader.GetString(0));
                }
            if (!found.SetEquals(Indexes)) throw new InvalidOperationException("Reference snapshot indexes incompatible.");
            command.CommandText = """
                SELECT conname,contype,convalidated,condeferrable,condeferred,
                    array_to_string(ARRAY(SELECT a.attname FROM unnest(conkey) WITH ORDINALITY k(n,pos)
                      JOIN pg_attribute a ON a.attrelid=conrelid AND a.attnum=k.n ORDER BY k.pos),',')
                FROM pg_constraint WHERE conrelid='public.storage_reference_snapshot'::regclass
                """;
            await using (var reader = await command.ExecuteReaderAsync(token))
                if (!await reader.ReadAsync(token) || reader.GetString(0)!="PK_storage_reference_snapshot" || reader.GetChar(1)!='p' ||
                    !reader.GetBoolean(2) || reader.GetBoolean(3) || reader.GetBoolean(4) || reader.GetString(5)!="snapshot_id" ||
                    await reader.ReadAsync(token)) throw new InvalidOperationException("Reference snapshot primary key incompatible.");
            command.CommandText = """
                SELECT p.prosrc,l.lanname,p.prorettype::regtype::text,p.pronargs,p.prosecdef,p.provolatile,p.proconfig IS NULL
                FROM pg_proc p JOIN pg_language l ON l.oid=p.prolang
                WHERE p.pronamespace='public'::regnamespace AND p.proname='guard_storage_reference_snapshot'
                """;
            await using (var reader = await command.ExecuteReaderAsync(token))
            {
                if (!await reader.ReadAsync(token) || reader.GetString(0).Trim()!=GuardBody.Trim() || reader.GetString(1)!="plpgsql" ||
                    reader.GetString(2)!="trigger" || reader.GetInt16(3)!=0 || reader.GetBoolean(4) || reader.GetChar(5)!='v' || !reader.GetBoolean(6) ||
                    await reader.ReadAsync(token)) throw new InvalidOperationException("Reference snapshot guard incompatible.");
            }
            command.CommandText = """
                SELECT c.relname||'|'||t.tgname||'|'||t.tgtype||'|'||p.proname||'|'||t.tgdeferrable||'|'||t.tginitdeferred,
                       t.tgnargs,t.tgenabled,t.tgqual IS NULL AND p.pronamespace='public'::regnamespace
                FROM pg_trigger t JOIN pg_class c ON c.oid=t.tgrelid JOIN pg_proc p ON p.oid=t.tgfoid
                WHERE c.oid='public.storage_reference_snapshot'::regclass AND NOT t.tgisinternal
                """;
            found.Clear();
            await using (var reader = await command.ExecuteReaderAsync(token))
                while (await reader.ReadAsync(token))
                {
                    if (reader.GetInt16(1)!=0 || reader.GetChar(2)!='O' || !reader.GetBoolean(3)) throw new InvalidOperationException("Reference snapshot trigger incompatible.");
                    found.Add(reader.GetString(0).Replace("|false", "|False", StringComparison.Ordinal).Replace("|true", "|True", StringComparison.Ordinal));
                }
            if (!found.SetEquals(Triggers)) throw new InvalidOperationException("Reference snapshot trigger incompatible.");
        }
        finally { if (close) await connection.CloseAsync(); }
    }
}
