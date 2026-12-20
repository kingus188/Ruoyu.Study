using Ruoyu.Study.PortalAuthBff.Shared.OpenAgent;
using Microsoft.AspNetCore.Http;
using Microsoft.IdentityModel.JsonWebTokens;
using Npgsql;
using Ruoyu.Study.PortalAuthBff.Shared.Models;
using Ruoyu.Study.PortalAuthBff.Shared.Services;
using static Ruoyu.Study.PortalAuthBff.Shared.Sessions.PortalSessionStore;

namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions;

public sealed class PortalSessionManager(PortalSessionStore store, IIdentityTokenExchange exchange)
{
    internal const string Header = "X-Portal-Session";
    internal const string Cookie = "__Host-ruoyu-session";
    private static readonly CookieOptions Options = new()
        { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Lax, Path = "/" };
    internal bool SameOrigin(HttpRequest req) => req.Headers.Origin == new Uri(store.Issuer).GetLeftPart(UriPartial.Authority)
        && req.Headers["Sec-Fetch-Site"] == "same-origin" && req.Headers[Header].Count == 1;
    internal static string Browser(HttpRequest req) => req.Cookies[Cookie] is { Length: 64 } value ? Digest(value) : "";
    internal static Guid Session(HttpRequest req) =>
        Guid.TryParseExact(req.Headers[Header], "N", out var id) ? id : Guid.Empty;

    private sealed record Tokens(byte[] Access, byte[] Refresh, DateTime Expires, DateTime RenewAt, string Hash);

    private Tokens Seal(Guid id, IdentityTokenResponse result, string account)
    {
        // Only accept credentials returned directly from our configured confidential token endpoint.
        if (!result.Success || string.IsNullOrWhiteSpace(result.AccessToken)
            || string.IsNullOrWhiteSpace(result.RefreshToken) || result.UserInfo?.UserId != account)
            throw new InvalidDataException("Incomplete portal credentials.");
        var jwt = new JsonWebToken(result.AccessToken);
        if (jwt.Subject != account || jwt.Issuer.TrimEnd('/') != store.Issuer
            || !jwt.TryGetPayloadValue<string>("client_id", out var client) || client != store.Client
            || jwt.ValidTo <= DateTime.UtcNow) throw new InvalidDataException("Unexpected portal identity.");
        var advance = Math.Min(60, (jwt.ValidTo - DateTime.UtcNow).TotalSeconds / 5);
        return new(store.Protect(id, "access", result.AccessToken),store.Protect(id, "refresh", result.RefreshToken),
            jwt.ValidTo,jwt.ValidTo.AddSeconds(-advance),Digest(result.AccessToken));
    }

    private static Task RememberAsync(NpgsqlConnection db, Guid id, Tokens pair, CancellationToken ct) =>
        ExecuteAsync(db, "INSERT INTO portal_auth.issued VALUES ($1,$2,$3)", ct,pair.Hash,id,pair.Expires);

    internal async Task<bool> SaveAsync(HttpContext ctx, IdentityTokenResponse result, bool handoff, CancellationToken ct)
    {
        var req = ctx.Request;
        if (!SameOrigin(req) || (handoff ? Session(req) == Guid.Empty || Browser(req) == "" : req.Headers[Header] != "managed"))
            throw new InvalidDataException("Invalid portal session request.");
        var account = result.UserInfo!.UserId;
        var id = Guid.NewGuid();
        var tokens = Seal(id,result,account);
        var previous = Browser(req);
        var cookie = handoff ? req.Cookies[Cookie]! : RandomId();
        string browser = Digest(cookie);
        await using var db = await store.ConnectAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        if (previous != "")
        {
            await FenceAsync(db, previous,ct);
            if (handoff)
            {
                await using var verify = Command(db, """
                    SELECT 1 FROM portal_auth.sessions WHERE id=$1 AND browser=$2 AND account=$3
                    AND NOT revoked AND absolute_until>now() AND issuer=$4 AND client<>$5 FOR UPDATE
                    """,Session(req),previous,account,store.Issuer,store.Client);
                if (await verify.ExecuteScalarAsync(ct) == null)
                    throw new InvalidDataException("Source session ended.");
            }
            await RevokeAsync(db,store.Issuer,previous,account,store.Client,ct);
            if (!handoff)
                await ExecuteAsync(db, """
                    UPDATE portal_auth.sessions SET browser=$1,context_key=NULL
                    WHERE issuer=$2 AND browser=$3 AND account=$4 AND NOT revoked
                    """,ct,browser,store.Issuer,previous,account);
        }
        await ExecuteAsync(db, """
            INSERT INTO portal_auth.sessions
            (id,issuer,client,account,browser,revision,access_cipher,refresh_cipher,expires,renew_at,absolute_until)
            VALUES($1,$2,$3,$4,$5,$6,$7,$8,$9,$10,now()+interval '7 days')
            """,ct,id,store.Issuer,store.Client,account,browser,RandomId(),tokens.Access,tokens.Refresh,tokens.Expires,tokens.RenewAt);
        await RememberAsync(db,id,tokens,ct);
        await tx.CommitAsync(ct);
        if (!handoff) ctx.Response.Cookies.Append(Cookie,cookie,Options);
        ctx.Response.Headers[Header] = id.ToString("N");
        ctx.Response.Headers.CacheControl = "no-store";
        return true;
    }

    internal async Task LogoutAsync(HttpContext ctx, CancellationToken ct)
    {
        string browser = Browser(ctx.Request);
        await using var db = await store.ConnectAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        await FenceAsync(db,browser,ct);
        await using var check = Command(db, "SELECT 1 FROM portal_auth.sessions WHERE browser=$1 AND id=$2 AND issuer=$3",
            browser,Session(ctx.Request),store.Issuer);
        if (await check.ExecuteScalarAsync(ct) == null) return;
        await RevokeAsync(db,store.Issuer,browser,"","",ct);
        await tx.CommitAsync(ct);
        ctx.Response.Cookies.Delete(Cookie,Options);
    }

    internal async Task<IdentityTokenResponse?> SwitchAsync(HttpContext ctx, string account, string role, CancellationToken ct)
    {
        if (!SameOrigin(ctx.Request) || Session(ctx.Request) == Guid.Empty) return null;
        var browser = Browser(ctx.Request);
        var id = Session(ctx.Request);
        if (ctx.Items[typeof(PortalSessionManager)] is not Guid issued || id != issued) return null;
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
        wait.CancelAfter(TimeSpan.FromSeconds(9));
        while (true)
        {
            await using var db = await store.ConnectAsync(wait.Token);
            await using var tx = await db.BeginTransactionAsync(wait.Token);
            await using var cmd = Command(db, """
                SELECT client,refresh_cipher,refreshing_at FROM portal_auth.sessions
                WHERE id=$1 AND browser=$2 AND account=$3 AND issuer=$4 AND client<>$5 AND NOT revoked
                  AND absolute_until>now() FOR UPDATE
                """, id,browser,account,store.Issuer,store.Client);
            string refresh;
            await using (var reader = await cmd.ExecuteReaderAsync(ct))
            {
                if (!await reader.ReadAsync(wait.Token)) return null;
                if (!reader.IsDBNull(2))
                {
                    await reader.DisposeAsync();
                    await tx.RollbackAsync(wait.Token);
                    await Task.Delay(80,wait.Token);
                    continue;
                }
                refresh = store.Open(id,reader.GetString(0),"refresh",reader.GetFieldValue<byte[]>(1));
            }
            var target = await PortalSwitchGrant.ExchangeAsync(exchange,ctx.User,refresh,role,ct);
            await tx.CommitAsync(ct);
            return target;
        }
    }

    internal async Task<Row?> GetAsync(Guid id, string browser, string context, CancellationToken ct)
    {
        using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
        wait.CancelAfter(TimeSpan.FromSeconds(9));
        while (true)
        {
            var row = await store.FindAsync(id,browser,context,wait.Token);
            if (row == null || row.Client != store.Client) return null;
            if (row.RefreshingAt.HasValue)
            {
                if (row.RefreshingAt.Value < DateTime.UtcNow.AddSeconds(-30))
                    throw new HttpRequestException("Previous refresh outcome unknown.");
                await Task.Delay(80,wait.Token);
                continue;
            }
            if (row.RenewAt > DateTime.UtcNow) return row;
            if (!await ClaimAsync(row,wait.Token)) continue;
            // A committed claim survives process failure. Never replay an ambiguous rotation.
            using var renewal = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var renewed = await RotateAsync(row,renewal.Token);
            return context.Length > 0 && renewed?.ContextKey != context ? null : renewed;
        }
    }

    private async Task<bool> ClaimAsync(Row row, CancellationToken ct)
    {
        await using var db = await store.ConnectAsync(ct);
        return await ExecuteAsync(db, """
            UPDATE portal_auth.sessions SET refreshing_at=now()
            WHERE id=$1 AND version=$2 AND browser=$3 AND NOT revoked
              AND absolute_until>now() AND refreshing_at IS NULL
            """,ct,row.Id,row.Version,row.Browser) == 1;
    }

    private async Task<Row?> RotateAsync(Row row, CancellationToken ct)
    {
        var refresh = store.Open(row.Id,store.Client,"refresh",row.Refresh);
        IdentityTokenResponse result;
        try
        {
            result = await exchange.ExchangeAsync(IdentityTokenRequest.ForRefreshToken(refresh,""),ct);
        }
        catch (HttpRequestException ex) when (ex.HttpRequestError is HttpRequestError.NameResolutionError or HttpRequestError.SecureConnectionError)
        {
            await using var db = await store.ConnectAsync(ct);
            await ExecuteAsync(db, """
                UPDATE portal_auth.sessions SET refreshing_at=NULL,renew_at=least(expires,now()+interval '5 seconds')
                WHERE id=$1 AND version=$2 AND NOT revoked
                """,ct,row.Id,row.Version);
            if (row.Expires > DateTime.UtcNow) return row;
            throw;
        }
        if (!result.Success)
        {
            await store.CloseAsync(row.Id,ct);
            return null;
        }
        var pair = Seal(row.Id,result,row.Account);
        await using var connection = await store.ConnectAsync(ct);
        await using var tx = await connection.BeginTransactionAsync(ct);
        int changed = await ExecuteAsync(connection, """
            UPDATE portal_auth.sessions SET access_cipher=$1,refresh_cipher=$2,expires=$3,renew_at=$4,
                version=version+1,refreshing_at=NULL,last_active=now()
            WHERE id=$5 AND version=$6 AND NOT revoked AND absolute_until>now()
            """,ct,pair.Access,pair.Refresh,pair.Expires,pair.RenewAt,row.Id,row.Version);
        if (changed == 0)
        {
            await tx.RollbackAsync(ct);
            await store.EnqueueAsync(row.Id,pair.Refresh,ct);
            return null;
        }
        await RememberAsync(connection,row.Id,pair,ct);
        await tx.CommitAsync(ct);
        return await store.FindAsync(row.Id,row.Browser,"",ct);
    }

    internal static AgentContextStore.Grant Context(Row row) => new(row.Account,"",row.Expires,
        row.Revision,row.Preferred,row.SelectedAt,0);

    internal async Task<AgentContextStore.Grant?> PublishAsync(HttpRequest request, string account, string key,
        string? scope, long at, CancellationToken ct)
    {
        var id = Session(request);
        var browser = Browser(request);
        if (!SameOrigin(request) || id == Guid.Empty || browser == "") return null;
        var row = await store.FindAsync(id,browser,"",ct);
        if (row == null || row.Account != account || row.Client != store.Client) return null;
        var grant = Context(row);
        string preferred = scope == null ? "" : AgentContextStore.Id(grant,scope);
        await using var db = await store.ConnectAsync(ct);
        await using var tx = await db.BeginTransactionAsync(ct);
        await FenceAsync(db,browser,ct);
        if (await ExecuteAsync(db, """
            UPDATE portal_auth.sessions SET context_key=$1,
              preferred=CASE WHEN $2<>'' AND selected_at<$3 THEN $2 ELSE preferred END,
              selected_at=CASE WHEN $2<>'' THEN greatest(selected_at,$3) ELSE selected_at END
            WHERE id=$4 AND browser=$5 AND NOT revoked AND absolute_until>now()
            """,ct,key,preferred,at,id,browser)!=1) return null;
        await tx.CommitAsync(ct);
        return grant;
    }

    internal async Task<bool> ActivateAsync(Row row, string id, long at, CancellationToken ct)
    {
        await using var db = await store.ConnectAsync(ct);
        return await ExecuteAsync(db, """
            UPDATE portal_auth.sessions SET preferred=$1,selected_at=$2 WHERE id=$3 AND revision=$4
            AND selected_at<=$2 AND context_key=$5 AND NOT revoked AND absolute_until>now()
            """,ct,id,at,row.Id,row.Revision,row.ContextKey!)==1;
    }

    internal async Task ForgetAsync(HttpRequest request, string account, CancellationToken ct)
    {
        if (!SameOrigin(request)) return;
        await using var db = await store.ConnectAsync(ct);
        await ExecuteAsync(db, """
            UPDATE portal_auth.sessions SET context_key=NULL,revision=$1,preferred=NULL,selected_at=0
            WHERE id=$2 AND account=$3 AND browser=$4 AND issuer=$5 AND client=$6 AND NOT revoked
            """,ct,RandomId(),Session(request),account,Browser(request),store.Issuer,store.Client);
    }

    internal string Access(Row row) => store.Open(row.Id,row.Client,"access",row.Access);
}
