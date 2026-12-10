# AdminConsole.Shared — Portal administration console

`Ruoyu.Study.AdminConsole.Shared` (`src/ruoyu.common/backend/Ruoyu.Study.AdminConsole.Shared/`) gives a Portal an administration console signed in with the SignaCore administrator role ([ADR-0030](../../../../docs/adr/0030-portal-hosted-administration.md)). The frontend half lives in `frontend/shared/` (see [Frontend](#frontend)). Consumers: User Portal ([its console](../../../user_portal/docs/modules/AdminConsole.md)), Teacher Portal ([its console](../../../teacher_portal/docs/modules/AdminConsole.md)).

## Sign-in

The ASP.NET Core OpenID Connect handler uses SignaCore discovery, authorization code + PKCE S256, a query callback, server-side code redemption and standard RP-initiated logout. The shared library provides the server-side ticket store and enforces the console boundary.

- **Administrators only.** Before writing a ticket, the console validates the SignaCore RS256 access token and matches its issuer and subject to the verified ID token. The access token must carry `role=admin` (exact match; the `role` claim or the mapped role URI; `AdminConsole:RequiredRole` can rename it). Anyone else returns to the console page with `authError=denied` and gets no session or cookie. A session cannot outlive the access token, so a role removed in SignaCore takes effect at the next sign-in at the latest. There is no account allowlist; the separate network allowlist below is required.
- **Lands on the console page.** A `returnUrl` other than the Portal's landing path answers `authError=sign_in_failed`. A start without any `returnUrl` lands on the default `/`; the console page always sends its own path.
- **Separate from end-user sign-in.** The Portal's default scheme (its end-user Bearer JWT) is unchanged. Console routes authenticate only from the console session, and a console request that carries an `Authorization` header is anonymous. End-user routes never read the console session.
- **Closed until configured.** With the `AdminConsole` section blank the Portal starts, but every console API and hosted-login endpoint answers `503 sign_in_unavailable`. Once a client network is allowed, a missing or invalid local OIDC configuration makes sign-in land on `authError=unavailable`.

## Network boundary

Following [IKTPSM](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKTPSM), the fully closed default applies to both Portals. `AdminConsole:AllowedNetworks` is an explicit array of IPv4/IPv6 CIDRs. An absent or empty list, any malformed entry, or a missing peer address denies access. Private networks and loopback are not allowed implicitly. A malformed list disables only the console, logs a configuration warning without its values, and does not stop the end-user Portal.

`UseAdminConsole` checks the entire `{PathBase}/api/console` prefix before authentication and CSRF. `MapAdminConsoleAuth` also wraps each mapped auth endpoint independently. The OIDC handler enforces the same network gate on callbacks before endpoint routing. Rejection returns `503 { success: false, errorCode: "sign_in_unavailable", message: "管理端暂不可用" }` with `Cache-Control: no-store`, no redirect and no new cookies. An existing administrator session does not bypass the gate. Admitted clients still need the administrator role, session and CSRF checks. End-user routes retain their existing behavior.

Client address resolution does not modify `Connection.RemoteIpAddress` or the host:

1. A direct peer outside loopback, RFC1918 IPv4 and IPv6 ULA uses its actual connection address, ignoring `X-Forwarded-For`.
2. A peer in those private proxy ranges may forward the original address in the leftmost `X-Forwarded-For` entry. Every later entry must be a valid address in the same trusted proxy ranges. Missing headers use the actual peer; empty or malformed supplied headers and public intermediate hops deny access without falling back to an allowed proxy address.
3. IPv4-mapped IPv6 clients and mapped CIDRs of prefix length at least 96 are normalized to IPv4 before matching.

This trust model requires the **outer ingress to replace incoming `X-Forwarded-For` with `$remote_addr`**; internal nginx hops then append with `$proxy_add_x_forwarded_for`. Keep direct API ports and internal Web hops behind the trusted network boundary. A proxy's private address grants forwarding trust, not client access. The API rejects a forged allowed prefix followed by a public origin, but cannot distinguish an invented all-private chain supplied by a compromised trusted hop. A topology with public intermediary proxies needs a separate explicit trust design.

The backend cannot protect static HTML served by nginx. Both `frontend/nginx.conf` and deployed `conf/nginx.conf` in each Portal therefore independently deny `/console` and `/api/console` (including staff prefixes, aliases and normalized paths) by default with `403` and `no-store`. Configure permitted client CIDRs with value `1` in `geo $console_client_allowed` at **every Web hop**:

```nginx
# Inside the existing geo block; replace with the deployment's actual client networks.
192.168.50.0/24 1;
fd12:3456::/48 1;
```

The existing `proxy` entries are only trusted hop ranges. nginx's [`geo` proxy recursion](https://nginx.org/en/docs/http/ngx_http_geo_module.html) evaluates the originating client through the private chain. User Web also protects the Teacher console paths it forwards. Server-level denials log paths without callback query arguments. Preserve actual upstream addresses when updating mounted configs; validate with `nginx -t` and recreate Web containers to rebind replaced files. Existing deployments remain closed until both Web and API client allowlists are configured; an API setting alone does not open the page.

## Endpoints

Mapped by `app.MapAdminConsoleAuth()` under `/api/console/auth` in an anonymous group. The following answers apply only after the network gate admits the request; each endpoint enforces its own session, correlation or antiforgery checks as applicable.

| Endpoint | Answer |
|---|---|
| `GET start?returnUrl=<landing path>` | 302 to the SignaCore hosted login page; failures 302 to `<landing>?authError=…` |
| `GET callback` | 302 to the landing path with the session cookie, or to `<landing>?authError=…` |
| `GET session` | `{ success: true, data: { authenticated, displayName, requiresReauthentication } }`; `requiresReauthentication` only while an expired session's cookie is still present; 401 when an `Authorization` header is present |
| `GET csrf` | `{ token }` and the antiforgery cookie |
| `POST logout` (CSRF) | Revokes the local session first, then returns `{ success: true, data: { logoutUrl } }`. The URL is the same-origin continuation, or `null` if only the local session ended. Missing or stale CSRF returns `400 { outcome: "csrf_rejected" }` and leaves the session live. The client fetches a new token and retries once |
| `GET logout/continue` | Uses a short-lived, single-use browser cookie to redirect to SignaCore’s discovered `end_session_endpoint` with the standard `id_token_hint`. The hint is sent only on this browser navigation and is absent from the JSON response |
| `GET logout/return` | 302 to the landing path; an unconfirmed return lands on `authError=logout_failed` |
| `GET signin-failed` | 302 to the landing path with `authError=sign_in_failed` |

`authError` values: `denied`, `canceled`, `identity_unavailable`, `unavailable`, `logout_failed`, `sign_in_failed`. Session and logout JSON carry no tokens, authorization codes or protocol state.

The sign-in callback and logout return carry protocol parameters in the query string. The logout continuation carries an ID token hint in the Location header. Keep those values out of logs.

- The library filters hosting diagnostics and OIDC handler logging for Microsoft.Extensions.Logging. Both Portal Serilog configurations suppress those categories below `Fatal`. Keep sensitive IdentityModel logging disabled.
- A reverse proxy in front must not log the query string of `/api/console/auth/*`. User Web's nginx logs these routes by path only.

## Console API boundary

Console controllers use `[Authorize(Policy = AdminConsoleDefaults.PolicyName)]` under `/api/console/*` and answer through `AdminConsoleResults`: `Ok(data)` → `{ success: true, data }`, and `Fail` / `Invalid` (400 `invalid_request`) / `NotFound` (404 `not_found`) / `Unavailable` (502 `upstream_unavailable`) → `{ success: false, errorCode, message }` with a message an administrator can act on. `app.UseAdminConsole()` (before `UseAuthentication`) adds:

- `Cache-Control: no-store` on every `/api/console/*` response, failures included;
- the network boundary above before any console authentication or write;
- for writes (anything but GET, HEAD, OPTIONS, TRACE) that carry the console session cookie, a check of the `X-SignaCore-CSRF` token from `GET {PathBase}/api/console/auth/csrf`; a missing or wrong token answers `403 { success: false, errorCode: "csrf_invalid" }` before the controller runs.
- a request whose last `X-Forwarded-Proto` value is `https` is treated as HTTPS. The Portal API runs behind its Web nginx over plain HTTP; with a Secure profile the antiforgery system otherwise refuses to issue or check tokens. This changes only the scheme; network evaluation reads the peer and forwarding header separately without rewriting the connection address or host.

`AdminConsoleIdentityDirectory` searches SignaCore accounts (by phone when all digits, otherwise by username; 20 results) and reads given accounts, through the Portal's `IdentityService` HTTP client with its own `IdentityService:AppId` / `AppSecret` in `X-Admin-AppId` / `X-Admin-AppSecret` (PD-004). It answers null when Identity is unavailable.

The console session authorizes the administrator at the Portal. Requests to Emenda use the Portal credential configured in `MistakeService:ApiKey`.

A console request body that cannot be bound answers `400 invalid_request` in the envelope instead of the framework's ProblemDetails.

Failures use the Portals' envelope: `503 errorCode=sign_in_unavailable` at the network boundary, then `401 errorCode=unauthorized`, `403 errorCode=forbidden` or `csrf_invalid` for admitted networks.

## Configuration

Each Portal passes an `AdminConsolePortal` (session cookie name, antiforgery cookie name, landing path, and an optional `PathBase`). A Portal published under a prefix, as Teacher Portal under `/teacher`, sets `PathBase`: its console API, hosted-login endpoints included, then lives at `{PathBase}/api/console` on the Portal API itself, because the OIDC handler uses the exact registered callback path. Its reverse proxy forwards those routes without stripping the prefix, and the page passes the same prefix as `ConsoleShell`'s `apiBase`. `AddAdminConsole` refuses a `PathBase` that does not start with `/` or ends with `/`. Portals can share a browser origin, so the names are per Portal. Session and OIDC cookies use SameSite=Lax for top-level navigation. The antiforgery cookie uses SameSite=Strict. An HTTPS callback uses Secure cookies. An intentionally HTTP callback uses non-Secure cookies. The `AdminConsole` section holds the console's own SignaCore application:

| Key | Meaning |
|---|---|
| `Authority` | SignaCore base address; blank falls back to `IdentityService:Authority` |
| `ClientId` / `ClientSecret` | The console's Confidential code-flow application (per-application audience) |
| `RedirectUri` | Exact registered callback, path `/api/console/auth/callback` |
| `PostLogoutRedirectUri` | Optional registered post-logout URI, path `/api/console/auth/logout/return` |
| `RequiredRole` | Defaults to `admin` |
| `AllowedNetworks` | Required client CIDR array; empty or any invalid entry disables console access. Loaded once per API process; restart after changing it. |

For a directly configured container, use indexed .NET settings such as `AdminConsole__AllowedNetworks__0=192.168.50.0/24` and `AdminConsole__AllowedNetworks__1=fd12:3456::/48`. The Portal start scripts accept comma-separated `USER_CONSOLE_ALLOWED_NETWORKS`, `TEACHER_CONSOLE_ALLOWED_NETWORKS` and emit those indexed keys. `rebuild-and-test.sh` passes the matching Portal input; it supplies no default network. Empty comma-separated elements are preserved so malformed input cannot silently widen or partially enable access. These settings do not render the Web nginx allowlists.

Sessions use the ASP.NET Core cookie handler with a bounded in-memory ticket store. The browser session cookie holds a protected reference, and the tokens are held in the server-side ticket. Sessions expire by the access token expiry, without sliding renewal. Deploying this change or restarting a Portal requires administrators to sign in again. A multi-instance Portal needs a shared ticket store, shared Data Protection keys and a shared logout continuation store or request affinity.

Upgrade SignaCore before the Portal backends. Use `v0.1.24-rc.2` or a later compatible release with standard RP-initiated logout and the PostgreSQL state/nonce widening from [SignaCore #639](https://github.com/philfanzhou/SignaCore/pull/639). Reuse the existing Confidential clients, `openid profile` scope, per-application audience and exact callback registrations. When a post-logout URI is registered, use the same scheme and origin as the sign-in callback so the browser returns the logout cookie.

## Frontend

- `utils/consoleSession.ts`: framework-free client — session status, the sign-in URL, the one-time `authError` read, a same-origin `fetch` that attaches the CSRF token to writes (refetched once when stale) and the logout.
- `composables/useConsoleSession.ts`: page state (`loading`, `anonymous`, `expired`, `authenticated`, `error`) over that client.
- `components/layout/ConsoleShell.vue`: the console frame. From 1024px it is a dark side navigation (brand, the Portal, the areas passed as `sections`, and the administrator with 退出登录); narrower screens get a top bar with a scrolling row of the same areas. The active area is kept in the URL hash, so a reload or a shared link opens it again. Signed out, expired and unreachable states show one sign-in card that lists each area's `hint` on wide screens. Signed-in content goes in its default slot, which receives `fetch`, `expire` and the active `section`.
- `utils/consoleApi.ts`: `createConsoleApi(fetch, expire)` for the signed-in pages' JSON calls. It returns the envelope's `data`, throws `ConsoleApiError` with the server's `message` and `errorCode`, and calls `expire` on 401.
- `components/console/AccountSearch.vue` and `utils/consoleAccounts.ts`: the SignaCore account search box (2+ characters, debounced, disabled accounts not offered) over the console's `/api/console/identity-accounts` route.
- `components/layout/ConsoleDialog.vue` and `styles/console.css`: the dialog (a backdrop click closes it only with `closeOnOverlay`; Esc closes it unless `locked`; Tab stays inside and focus returns to the opener; a bottom sheet below 640px) and the `cx-` building blocks the console pages share: page head, card toolbar with a result count, search box, filter chips, table with avatar rows, status pills, switches, skeleton and empty states, alerts and pager. Below 640px each table row becomes a card that labels its cells from `data-label` and keeps the row actions visible.
- `composables/useConsoleCopy.ts`: copy a value (the Students page copies a full student id for the Upload Records filter) and pick a stable avatar colour.

## Verification

- `dotnet test src/ruoyu.common/test/Ruoyu.Study.AdminConsole.Shared.Tests`: the ASP.NET Core OIDC flow against an in-process authority. Covers both Portal prefixes, administrator admission, Bearer isolation, CSRF, single-use logout and callback correlation, CIDR boundaries, and default-closed routes.
- `python3 tests/deployment/test-console-nginx-runtime.py`: actual nginx HTTP checks for all six shipped configs, default denials, explicit allowlists, spoofed chains, IPv4/IPv6, callback log redaction and ordinary page/API compatibility, using temporary fixtures and a synthetic local upstream.
- `python3 tests/deployment/test-user-console-input.py`, `test-teacher-console-input.py`: indexed settings, malformed-list preservation and Portal-specific deployment inputs using a fake Docker command.
- `node --test tests/frontend/admin-console-session.test.cjs`: the frontend client.
- `node --test tests/frontend/admin-console-api.test.cjs`: the JSON call helper.

A Portal's console controller tests compile `src/ruoyu.common/test/AdminConsoleTesting/*.cs`: `ConsoleTestSession` explicitly configures an allowed test network and peer, then authenticates a request carrying the `X-Test-Console-Admin` header through a test scheme while every other request keeps the real console scheme; the network gate still runs. `RecordingHandler` fakes an upstream service at the HTTP boundary.

For deployment acceptance, use a real SignaCore instance and an administrator browser session to sign in to and out of each Portal. Confirm ordinary accounts cannot start an administrator session, logout returns to the correct Portal, and a fresh sign-in requires SignaCore credentials.
