using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions;

public sealed class PortalSessionStore : IAsyncDisposable
{
    private readonly NpgsqlDataSource db;
    private readonly byte[] key;
    public string Client { get; }
    public string Issuer { get; }

    public PortalSessionStore(IConfiguration config)
    {
        Client = config["IdentityService:AppId"] ?? "";
        Issuer = (config["IdentityService:Issuer"] ?? config["IdentityService:Authority"] ?? "").TrimEnd('/');
        key = Convert.FromBase64String(config["PortalSession:Key"] ?? "");
        if (Client.Length == 0 || key.Length != 32 || !Uri.TryCreate(Issuer, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo + uri.Query + uri.Fragment != "")
            throw new InvalidOperationException("Invalid portal session configuration.");
        db = NpgsqlDataSource.Create(config.GetConnectionString("PortalSession")
            ?? throw new InvalidOperationException("Missing portal session connection."));
    }

    public ValueTask DisposeAsync() => db.DisposeAsync();
    internal static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    internal static string RandomId() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    private byte[] Purpose(Guid id, string client, string kind) =>
        Encoding.UTF8.GetBytes($"{Issuer}\0{client}\0{id:N}\0{kind}");

    internal byte[] Protect(Guid id, string kind, string token)
    {
        byte[] text = Encoding.UTF8.GetBytes(token);
        byte[] result = new byte[28 + text.Length];
        RandomNumberGenerator.Fill(result.AsSpan(0, 12));
        using var aes = new AesGcm(key, 16);
        aes.Encrypt(result.AsSpan(0, 12), text, result.AsSpan(28), result.AsSpan(12, 16), Purpose(id, Client, kind));
        CryptographicOperations.ZeroMemory(text);
        return result;
    }

    internal string Open(Guid id, string client, string kind, byte[] cipher)
    {
        using var aes = new AesGcm(key, 16);
        byte[] result = new byte[cipher.Length - 28];
        aes.Decrypt(cipher.AsSpan(0, 12), cipher.AsSpan(28), cipher.AsSpan(12, 16), result, Purpose(id, client, kind));
        string token = Encoding.UTF8.GetString(result);
        CryptographicOperations.ZeroMemory(result);
        return token;
    }

    internal sealed record Row(Guid Id, string Client, string Account, string Browser, string Revision,
        string? Preferred, long SelectedAt, byte[] Access, byte[] Refresh, DateTime Expires,
        DateTime RenewAt, long Version, DateTime? RefreshingAt, string? ContextKey);

    internal async Task<NpgsqlConnection> ConnectAsync(CancellationToken ct) => await db.OpenConnectionAsync(ct);

    internal static NpgsqlCommand Command(NpgsqlConnection connection, string sql, params object[] args)
    {
        var cmd = new NpgsqlCommand(sql, connection) { CommandTimeout = 5 };
        foreach (var arg in args) cmd.Parameters.Add(new NpgsqlParameter { Value = arg });
        return cmd;
    }

    internal static async Task<int> ExecuteAsync(NpgsqlConnection db, string sql, CancellationToken ct, params object[] args)
    {
        await using var command = Command(db, sql, args);
        return await command.ExecuteNonQueryAsync(ct);
    }

    internal async Task<Row?> FindAsync(Guid id, string browser, string context, CancellationToken ct)
    {
        await using var connection = await ConnectAsync(ct);
        await using var cmd = Command(connection, """
            SELECT id,client,account,browser,revision,preferred,selected_at,access_cipher,refresh_cipher,
                   expires,renew_at,version,refreshing_at,context_key
            FROM portal_auth.sessions WHERE issuer=$1 AND NOT revoked AND absolute_until>now()
              AND ((id=$2 AND browser=$3) OR (context_key=$4 AND client=$5))
            """, Issuer, id, browser, context, Client);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        return !await r.ReadAsync(ct) ? null : new Row(r.GetGuid(0),r.GetString(1),r.GetString(2),r.GetString(3),
            r.GetString(4), r.IsDBNull(5) ? null : r.GetString(5),r.GetInt64(6),r.GetFieldValue<byte[]>(7),
            r.GetFieldValue<byte[]>(8),r.GetDateTime(9),r.GetDateTime(10),r.GetInt64(11),
            r.IsDBNull(12) ? null : r.GetDateTime(12),r.IsDBNull(13) ? null : r.GetString(13));
    }

    internal async Task<Guid?> IdentifyAsync(string token, CancellationToken ct)
    {
        await using var connection = await ConnectAsync(ct);
        await using var cmd = Command(connection, """
            SELECT CASE WHEN NOT s.revoked AND s.absolute_until>now() AND i.expires>now()
                        THEN s.id ELSE '00000000-0000-0000-0000-000000000000'::uuid END
            FROM portal_auth.issued i JOIN portal_auth.sessions s ON s.id=i.session_id
            WHERE i.digest=$1
            """, Digest(token));
        // Legacy access tokens are still validated by the normal JWT handler.
        return (Guid?)await cmd.ExecuteScalarAsync(ct);
    }

    internal async Task<bool> ValidAsync(Guid id, string revision, string context, CancellationToken ct)
    {
        await using var connection = await ConnectAsync(ct);
        await using var cmd = Command(connection, """
            SELECT 1 FROM portal_auth.sessions WHERE id=$1 AND revision=$2 AND NOT revoked
              AND absolute_until>now() AND context_key=$3
            """, id, revision, context);
        return await cmd.ExecuteScalarAsync(ct) != null;
    }

    internal static async Task FenceAsync(NpgsqlConnection connection, string browser, CancellationToken ct)
    {
        await ExecuteAsync(connection, "SELECT pg_advisory_xact_lock(hashtextextended($1, 0))", ct, browser);
    }

    internal static Task RevokeAsync(NpgsqlConnection connection, string issuer, string browser,
        string keepAccount, string replaceClient, CancellationToken ct) => ExecuteAsync(connection, """
            WITH closed AS (
              UPDATE portal_auth.sessions SET revoked=true,context_key=NULL,version=version+1
              WHERE issuer=$1 AND browser=$2 AND NOT revoked AND (account<>$3 OR client=$4)
              RETURNING issuer,client,id,refresh_cipher
            ) INSERT INTO portal_auth.revocations(id,issuer,client,session_id,refresh_cipher)
              SELECT gen_random_uuid(),issuer,client,id,refresh_cipher FROM closed
            """, ct, issuer,browser,keepAccount,replaceClient);

    internal async Task CloseAsync(Guid id, CancellationToken ct)
    {
        await using var connection = await ConnectAsync(ct);
        await ExecuteAsync(connection, """
            WITH closed AS (
              UPDATE portal_auth.sessions SET revoked=true,context_key=NULL,version=version+1
              WHERE id=$1 AND NOT revoked RETURNING issuer,client,id,refresh_cipher
            ) INSERT INTO portal_auth.revocations(id,issuer,client,session_id,refresh_cipher)
              SELECT gen_random_uuid(),issuer,client,id,refresh_cipher FROM closed
            """, ct,id);
    }

    internal async Task EnqueueAsync(Guid id, byte[] refresh, CancellationToken ct)
    {
        await using var connection = await ConnectAsync(ct);
        await ExecuteAsync(connection, """
            INSERT INTO portal_auth.revocations VALUES(gen_random_uuid(),$1,$2,$3,$4,now(),now())
            """, ct,Issuer,Client,id,refresh);
    }
}
