using System.Data;
using System.Text.Json;
using Npgsql;
using NpgsqlTypes;

namespace Ruoyu.Study.Common.StorageReferences;

public sealed class StorageReferenceStore(string connectionString, StorageReferenceSource source)
{
    public async Task<StorageReferenceMetadata> CaptureAsync(string requester, CancellationToken cancellationToken)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(30));
        var token = budget.Token;
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(token);
        await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
        await using var command = new NpgsqlCommand("SELECT clock_timestamp()", connection, transaction);
        var created = (DateTime)(await command.ExecuteScalarAsync(token) ?? throw new InvalidOperationException("Capture time unavailable."));
        var keys = new HashSet<string>(StringComparer.Ordinal);
        long bytes = 0;
        command.CommandText = source.Query;
        await using (var reader = await command.ExecuteReaderAsync(token))
        {
            while (await reader.ReadAsync(token))
            {
                if (reader.IsDBNull(1)) throw new InvalidOperationException("Null persisted reference.");
                var value = reader.GetString(1);
                foreach (var key in StorageReferenceSource.Parse(reader.GetString(0), value))
                {
                    token.ThrowIfCancellationRequested();
                    if (!keys.Add(key)) continue;
                    bytes += 4L + StorageReferenceContract.Utf8.GetByteCount(key);
                    if (keys.Count > StorageReferenceContract.MaximumEntries || bytes > StorageReferenceContract.MaximumBytes)
                        throw new InvalidOperationException("Reference snapshot limit exceeded.");
                }
            }
        }
        var canonical = StorageReferenceContract.CanonicalKeys(keys);
        var id = Guid.NewGuid();
        var expires = created.AddMinutes(10);
        var digest = StorageReferenceContract.Digest(source.Provider, canonical);
        command.CommandText = """
            INSERT INTO storage_reference_snapshot
              (snapshot_id,requester,provider,version,created_at,expires_at,coverage,keys,entry_count,sha256)
            VALUES(@id,@requester,@provider,@version,@created,@expires,@coverage,@keys,@count,@digest)
            """;
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("requester", requester);
        command.Parameters.AddWithValue("provider", source.Provider);
        command.Parameters.AddWithValue("version", StorageReferenceContract.Version);
        command.Parameters.AddWithValue("created", created);
        command.Parameters.AddWithValue("expires", expires);
        command.Parameters.AddWithValue("coverage", source.Coverage);
        command.Parameters.AddWithValue("keys", NpgsqlDbType.Jsonb, JsonSerializer.Serialize(canonical));
        command.Parameters.AddWithValue("count", canonical.Length);
        command.Parameters.AddWithValue("digest", digest);
        await command.ExecuteNonQueryAsync(token);
        await transaction.CommitAsync(token);
        return Metadata(id, created, expires, canonical.Length, digest);
    }

    public async Task<StorageReferencePage> GetPageAsync(Guid id, int index, string requester, CancellationToken cancellationToken)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(30));
        var token = budget.Token;
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(token);
        await using var command = new NpgsqlCommand("""
            SELECT requester,provider,version,created_at,expires_at,coverage,keys::text,entry_count,sha256,
                   expires_at <= clock_timestamp()
            FROM storage_reference_snapshot WHERE snapshot_id=@id
            """, connection);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync(token);
        if (!await reader.ReadAsync(token)) throw new StorageReferenceException("snapshot_not_found", 404);
        if (reader.GetString(0) != requester) throw new StorageReferenceException("snapshot_owner_mismatch", 403);
        if (reader.GetBoolean(9)) throw new StorageReferenceException("snapshot_expired", 410);
        var persisted = reader.GetString(6);
        if (StorageReferenceContract.Utf8.GetByteCount(persisted) > StorageReferenceContract.MaximumBytes * 6L)
            throw new InvalidOperationException("Persisted reference snapshot limit exceeded.");
        var keys = StorageReferenceSource.Parse("paths", persisted).ToArray();
        var canonical = StorageReferenceContract.CanonicalKeys(keys);
        var created = reader.GetDateTime(3);
        var expires = reader.GetDateTime(4);
        if (reader.GetString(1) != source.Provider || reader.GetString(2) != StorageReferenceContract.Version ||
            reader.GetString(5) != source.Coverage || expires != created.AddMinutes(10) ||
            reader.GetInt32(7) != keys.Length || !keys.SequenceEqual(canonical, StringComparer.Ordinal) ||
            reader.GetString(8) != StorageReferenceContract.Digest(source.Provider, keys))
            throw new InvalidOperationException("Persisted reference snapshot is invalid.");
        var metadata = Metadata(id, created, expires, keys.Length, reader.GetString(8));
        if (index < 0 || index >= metadata.PageCount) throw new StorageReferenceException("invalid_page", 400);
        return new(StorageReferenceContract.Version, source.Provider, id, index,
            keys.Skip(index * StorageReferenceContract.PageSize).Take(StorageReferenceContract.PageSize).ToArray(),
            index == metadata.PageCount - 1);
    }

    private StorageReferenceMetadata Metadata(Guid id, DateTime created, DateTime expires, int count, string digest) =>
        new(StorageReferenceContract.Version, source.Provider, id, new DateTimeOffset(created),
            new DateTimeOffset(expires), source.Coverage, count, StorageReferenceContract.PageSize,
            Math.Max(1, (count + StorageReferenceContract.PageSize - 1) / StorageReferenceContract.PageSize), digest, false);
}
