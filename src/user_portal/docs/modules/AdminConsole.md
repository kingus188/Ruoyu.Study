# Administration console

User Portal hosts the administration console for the student side of the platform ([ADR-0030](../../../../docs/adr/0030-portal-hosted-administration.md)). Sign-in, the session, CSRF and the API boundary are the shared [AdminConsole.Shared](../../../ruoyu.common/docs/bff-shared/AdminConsole.md) library; this page records only what is specific to User Portal.

## Current scope

The console is a sign-in shell. A SignaCore administrator can sign in, see their name and sign out; there are no management features yet. ADR-0030 moves student profiles, Account Mapping, Open Subjects and Upload Record handling here from Ruoyu.Admin in later changes.

## Where it lives

- Page: `/console/` on User Web, a separate Vite entry (`frontend/console/index.html` → `src/console/`), so student bundles never load console code. User Web's nginx serves it with `no-store`, `X-Frame-Options: DENY` and `Referrer-Policy: no-referrer`.
- API: `/api/console/*` on User Portal API, through User Web's `/api/` proxy. `/api/console/auth/*` has its own nginx location that logs the path without the query string, because the callback carries a one-time code and state.
- Cookies: `UserPortal.ConsoleSession` (session) and `UserPortal.ConsoleCsrf` (antiforgery). The student sign-in keeps its own Bearer tokens in browser storage; the two never authenticate each other's routes.

## Deployment

The console needs its own SignaCore application, separate from the User Portal application students sign in with:

1. Register it with `docs/deploy-test/scripts/register-apps.sh`: set `USER_CONSOLE_REDIRECT_URIS` to the exact callback(s) under User Web's public origin, ending in `/api/console/auth/callback`, and optionally `USER_CONSOLE_POST_LOGOUT_URIS` ending in `/api/console/auth/logout/return`. The script registers `User Portal Console` as a Confidential, per-application-audience client, as it does for Lexarbor, and writes `IDENTITY_APP_ID_USER_CONSOLE` / `IDENTITY_APP_SECRET_USER_CONSOLE` to the credential hand-off file. Without `USER_CONSOLE_REDIRECT_URIS` the app is skipped.
2. `rebuild-and-test.sh` passes those credentials to `src/user_portal/start-api.sh` with the first registered URIs (or `USER_CONSOLE_REDIRECT_URI` / `USER_CONSOLE_POST_LOGOUT_URI` when set). Without a callback it passes no console client at all, so exported credentials alone can never stop the API from starting; `register-apps.sh` likewise hands off empty console credentials when it skipped the app.
3. `start-api.sh` sets `AdminConsole__ClientId`, `AdminConsole__ClientSecret`, `AdminConsole__RedirectUri` and `AdminConsole__PostLogoutRedirectUri`, and `AdminConsole__Authority` from `USER_CONSOLE_AUTHORITY` when SignaCore's browser-facing issuer differs from `IdentityService:Authority`. Run on its own, a client id without its secret or redirect URI stops the script before the container changes.
4. Give the administrators the `admin` role in SignaCore.

Without the application the Portal runs normally and the console says sign-in is not configured.

## Verification

- `dotnet test src/user_portal/backend/Tests/WebApi.Tests.csproj --filter AdminConsoleWiringTests`: the Portal's wiring (anonymous session, unconfigured sign-in, end-user Bearer rejected on console routes).
- `python3 tests/deployment/test-user-console-input.py`: the start script and the deployment caller.
- The shared library's own tests are listed on its page.
