using System.Text.Json;
using Npgsql;
using Grant = WebApi.Mcp.McpGrants.Grant;

namespace WebApi.Mcp;

internal sealed class PostgresMcpGrants(string connectionString)
{
    private const string Fields = "id, account_id, student_id, phone, tools, device_suffix";
    private const string Insert = $"""
        INSERT INTO portal_mcp.grants (digest, {Fields})
        VALUES (@digest, @id, @owner, @student, @phone, @tools, @suffix)
        """;

    internal async Task InitializeAsync(string path, CancellationToken ct)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        await using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT pg_advisory_xact_lock(628501977505)";
        await cmd.ExecuteNonQueryAsync(ct);
        cmd.CommandText = "SELECT to_regnamespace('portal_mcp') IS NOT NULL";
        var existing = await cmd.ExecuteScalarAsync(ct) is true;
        if (existing)
        {
            cmd.CommandText = $"SELECT digest, {Fields} FROM portal_mcp.grants LIMIT 0";
            await cmd.ExecuteNonQueryAsync(ct);
            cmd.CommandText = "SELECT version FROM portal_mcp.store";
            if (await cmd.ExecuteScalarAsync(ct) is not 1)
                throw new InvalidDataException("Unknown MCP store version.");
        }
        else
        {
            if (File.Exists(path + ".migrated"))
                throw new InvalidDataException("Missing portal_mcp schema for migrated grants.");
            cmd.CommandText = """
                CREATE SCHEMA portal_mcp;
                CREATE TABLE portal_mcp.store(version integer PRIMARY KEY CHECK (version = 1));
                CREATE TABLE portal_mcp.grants (
                    digest text PRIMARY KEY CHECK (digest ~ '^[A-F0-9]{64}$'),
                    id uuid UNIQUE NOT NULL, account_id text NOT NULL, student_id text NOT NULL,
                    phone text, tools text[] NOT NULL CHECK (cardinality(tools) > 0), device_suffix text NOT NULL
                );
                CREATE INDEX ON portal_mcp.grants(account_id);
                INSERT INTO portal_mcp.store VALUES (1)
                """;
            await cmd.ExecuteNonQueryAsync(ct);
            foreach (var (digest, grant) in await ReadLegacyAsync(path, ct))
            {
                await using var insert = CreateWrite(db, digest, grant, false);
                await insert.ExecuteNonQueryAsync(ct);
            }
        }
        await tx.CommitAsync(ct);
        // Fence the legacy volume against accidental reuse without the database setting.
        if (File.Exists(path) && !File.Exists(path + ".migrated"))
            await File.WriteAllTextAsync(path + ".migrated", "PostgreSQL", ct);
    }

    private static async Task<Dictionary<string, Grant>> ReadLegacyAsync(string path, CancellationToken ct)
    {
        byte[] bytes;
        try { bytes = await File.ReadAllBytesAsync(path, ct); }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException) { return []; }
        using var json = JsonDocument.Parse(bytes);
        var result = new Dictionary<string, Grant>();
        foreach (var item in json.RootElement.EnumerateObject())
        {
            var grant = item.Value.Deserialize<Grant>();
            if (grant == null || grant.Id == Guid.Empty || string.IsNullOrWhiteSpace(grant.Owner)
                || (grant.AllStudents ? grant.StudentId != "" : string.IsNullOrWhiteSpace(grant.StudentId))
                || grant.DeviceSuffix is not { Length: 4 }
                || grant.Tools is not { Length: > 0 } || grant.Tools.Any(tool =>
                    !McpToolCatalog.Known(tool) && ExamOperations.Find(tool) == null)
                || grant.Tools.Distinct().Count() != grant.Tools.Length || !result.TryAdd(item.Name, grant)
                || result.Count > 4096)
                throw new InvalidDataException("Invalid legacy MCP grant.");
        }
        return result;
    }

    private static NpgsqlCommand CreateWrite(NpgsqlConnection db, string digest, Grant grant, bool replace)
    {
        var cmd = db.CreateCommand();
        cmd.CommandText = replace ? """
            UPDATE portal_mcp.grants SET digest=@digest, device_suffix=@suffix, phone=@phone
            WHERE id=@id AND account_id=@owner AND student_id=@student AND tools=@tools
            """ : Insert;
        cmd.Parameters.AddWithValue("digest", digest);
        cmd.Parameters.AddWithValue("id", grant.Id);
        cmd.Parameters.AddWithValue("owner", grant.Owner);
        cmd.Parameters.AddWithValue("student", grant.StudentId);
        cmd.Parameters.AddWithValue("phone", NpgsqlTypes.NpgsqlDbType.Text, (object?)grant.Phone ?? DBNull.Value);
        cmd.Parameters.AddWithValue("tools", grant.IssuedTools);
        cmd.Parameters.AddWithValue("suffix", grant.DeviceSuffix);
        return cmd;
    }

    internal async Task<bool> SaveAsync(string digest, Grant grant, bool replace, CancellationToken ct)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        if (!replace)
        {
            await using var limit = db.CreateCommand();
            limit.CommandText = "LOCK TABLE portal_mcp.grants IN SHARE ROW EXCLUSIVE MODE";
            await limit.ExecuteNonQueryAsync(ct);
            limit.CommandText = "SELECT count(*) FROM portal_mcp.grants";
            if (await limit.ExecuteScalarAsync(ct) is long count && count >= 4096) return false;
        }
        await using var cmd = CreateWrite(db, digest, grant, replace);
        if (await cmd.ExecuteNonQueryAsync(ct) != 1) return false;
        await tx.CommitAsync(ct);
        return true;
    }

    internal async Task<Grant[]> ReadAsync(string? owner, string? digest, CancellationToken ct)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(ct);
        await using var cmd = db.CreateCommand();
        var field = digest == null ? "account_id" : "digest";
        cmd.CommandText = $"SELECT {Fields} FROM portal_mcp.grants WHERE {field} = @value";
        cmd.Parameters.AddWithValue("value", digest ?? owner ?? throw new ArgumentNullException(nameof(owner)));
        await using var rows = await cmd.ExecuteReaderAsync(ct);
        var grants = new List<Grant>();
        while (await rows.ReadAsync(ct))
        {
            // v1 stores the directory permission alongside the approved tools. Require both
            // signals so an empty or malformed legacy student ID never expands access.
            var student = rows.GetString(2);
            var tools = rows.GetFieldValue<string[]>(4);
            var allStudents = student.Length == 0 && tools.Length > 1 && tools[^1] == McpStudentScope.ListName;
            if (!allStudents && string.IsNullOrWhiteSpace(student))
                throw new InvalidDataException("Missing MCP student scope.");
            grants.Add(new Grant(rows.GetGuid(0), rows.GetString(1), student,
                rows.IsDBNull(3) ? null : rows.GetString(3), allStudents ? tools[..^1] : tools,
                rows.GetString(5), allStudents));
        }
        return grants.ToArray();
    }

    internal async Task<bool> RevokeAsync(string owner, Guid id, CancellationToken ct)
    {
        await using var db = new NpgsqlConnection(connectionString);
        await db.OpenAsync(ct);
        await using var cmd = db.CreateCommand();
        cmd.CommandText = "DELETE FROM portal_mcp.grants WHERE id=@id AND account_id=@owner";
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("owner", owner);
        return await cmd.ExecuteNonQueryAsync(ct) == 1;
    }
}
