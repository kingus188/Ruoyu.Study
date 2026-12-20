using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using static Ruoyu.Study.PortalAuthBff.Shared.Sessions.PortalSessionStore;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions;

internal sealed class PortalRevocationWorker(PortalSessionStore store, IHttpClientFactory clients,
    ILogger<PortalRevocationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        do
        {
            try
            {
                await DrainAsync(stoppingToken);
            }
            catch (Exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning("Portal session cleanup or revocation unavailable. Will retry.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task DrainAsync(CancellationToken ct)
    {
        await using var db = await store.ConnectAsync(ct);
        await PortalSessionStore.ExecuteAsync(db, """
            WITH expired AS (
              UPDATE portal_auth.sessions SET revoked=true,context_key=NULL,version=version+1
              WHERE NOT revoked AND (absolute_until<=now() OR refreshing_at < now()-interval '30 seconds') RETURNING issuer,client,id,refresh_cipher
            ) INSERT INTO portal_auth.revocations(id,issuer,client,session_id,refresh_cipher)
              SELECT gen_random_uuid(),issuer,client,id,refresh_cipher FROM expired;
            DELETE FROM portal_auth.issued WHERE expires < now()-interval '10 minutes';
            DELETE FROM portal_auth.sessions s WHERE revoked AND NOT EXISTS
              (SELECT FROM portal_auth.issued WHERE session_id=s.id);
            """,ct);
        for (int i=0; i<20; i++)
        {
            await using var cmd = Command(db, """
                UPDATE portal_auth.revocations SET retry_at=now()+interval '30 seconds' WHERE id=(
                  SELECT id FROM portal_auth.revocations WHERE issuer=$1 AND client=$2 AND retry_at<=now()
                  ORDER BY retry_at LIMIT 1 FOR UPDATE SKIP LOCKED)
                RETURNING id,session_id,refresh_cipher
                """,store.Issuer,store.Client);
            Guid id;
            string refreshToken;
            await using (var reader = await cmd.ExecuteReaderAsync(ct))
            {
                if (!await reader.ReadAsync(ct)) return;
                id = reader.GetGuid(0);
                refreshToken = store.Open(reader.GetGuid(1),store.Client,"refresh",reader.GetFieldValue<byte[]>(2));
            }
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
            using var client = clients.CreateClient(IdentitySmsActionsServiceCollectionExtensions.HttpClientName);
            using var response = await client.PostAsJsonAsync(store.Issuer+"/api/auth/revoke",new { refreshToken },timeout.Token);
            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<JsonElement>(timeout.Token);
            // Already consumed and already revoked credentials also have no remaining use.
            if (result.GetProperty("success").ValueKind is JsonValueKind.True or JsonValueKind.False)
                await PortalSessionStore.ExecuteAsync(db,"DELETE FROM portal_auth.revocations WHERE id=$1",ct,id);
        }
    }
}
