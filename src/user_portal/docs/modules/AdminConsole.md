# Administration console

User Portal hosts the administration console for the student side of the platform ([ADR-0030](../../../../docs/adr/0030-portal-hosted-administration.md)). Sign-in, the session, CSRF and the API boundary are the shared [AdminConsole.Shared](../../../ruoyu.common/docs/bff-shared/AdminConsole.md) library; this page records only what is specific to User Portal.

## Current scope

The console has one area so far, **学生** (students). Upload Record handling moves here from Ruoyu.Admin in a later change.

### Students

The Student service owns the data and every rule (Learner context). The console checks input first so an administrator gets a clear message, then relays over Student's existing HTTP contract (`/api/students*`, `/api/subjects/available`).

| Console route | What it does |
|---|---|
| `GET /api/console/students?name&grade&page&pageSize` | One page (size 1–100, default 20), filtered by name and grade. Each row carries the subjects open today, read from Student at most 6 rows at a time; a row whose subjects Student cannot report shows `openSubjects: null` (读取失败) instead of failing the page. |
| `GET /api/console/students/options` | The 12 grades (小学一年级 … 高中三年级) and Student's subject list. |
| `POST /api/console/students` | Name (1–100 characters), grade and at least one linked account, sent to Student in SignaCore's canonical lowercase id form; optional open subjects starting today (UTC, as above). Student creates the profile and the subjects in two calls: when only the second fails the answer is still a success with `subjectsSaved: false`, and the page says so. |
| `PUT /api/console/students/{id}` | Name and grade. |
| `DELETE /api/console/students/{id}` | Deletes the profile after a confirmation in the page. |
| `GET /api/console/students/{id}/accounts` | Linked accounts with their SignaCore username and phone. When Identity is unavailable the ids are still listed and `identityUnavailable` is true. |
| `POST /api/console/students/{id}/accounts` / `DELETE …/accounts/{accountId}` | Link (canonical lowercase id) or unlink an account. Unlinking passes the id exactly as Student listed it, because Student matches the stored form. Student keeps at least one linked account; the page disables unlinking the last one and explains a refusal. |
| `PUT /api/console/students/{id}/subjects` | The full list of subjects to keep open; an omitted list is rejected, and an explicit `[]` clears them. Subjects open today keep their start and end dates. Every other ticked subject, including one scheduled to start later, starts today with no end date; today is the UTC date, because Student decides whether a subject is open by the UTC date (as Ruoyu.Admin did). Records not in the list, including ended or future ones, are removed. |
| `GET /api/console/identity-accounts?keyword=` | SignaCore account search for linking: 2–64 characters, by phone when all digits, otherwise by username; 20 results. Disabled accounts are shown as 已停用 and cannot be added. |

Failures use the console envelope: `400 invalid_request` (the console's own check, a body that cannot be read, or Student refused the change), `404 not_found`, `502 upstream_unavailable` (Student unreachable or failing; logged as a warning with the status only) and `502 identity_unavailable` (account search). Student's own messages and exception text are not shown. A student id that is not a GUID matches no route and answers an empty 404.

The account lookups call the Identity gateway (`/api/gateway/users/search`, `/api/gateway/users/batch`) with User Portal's own `IdentityService` AppId and AppSecret in `X-Admin-AppId` / `X-Admin-AppSecret`, as Teacher Portal's account search does ([PD-004](../../../../docs/pending-decisions.md) covers that protocol). SignaCore's gateway admits any registered application with a valid AppId and AppSecret, so no extra grant is needed; it also means a leak of User Portal's AppSecret now exposes account search, as it already did for Teacher Portal's.

## Where it lives

- Page: `/console/` on User Web, a separate Vite entry (`frontend/console/index.html` → `src/console/`), so student bundles never load console code. User Web's nginx serves it with `no-store`, `X-Frame-Options: DENY` and `Referrer-Policy: no-referrer`.
- API: `/api/console/*` on User Portal API, through User Web's `/api/` proxy. nginx forwards `X-Forwarded-Proto` as `https` when the request reached it over HTTPS or an outer TLS terminator said so, and console routes take only that scheme from it: the console's cookies are Secure, and antiforgery does not run on what it believes is plain HTTP. `/api/console/auth/*` has its own nginx location that logs the path without the query string, because the callback carries a one-time code and state.
- Cookies: `UserPortal.ConsoleSession` (session) and `UserPortal.ConsoleCsrf` (antiforgery). The student sign-in keeps its own Bearer tokens in browser storage; the two never authenticate each other's routes.

## Deployment

The console needs its own SignaCore application, separate from the User Portal application students sign in with:

1. Register it with `docs/deploy-test/scripts/register-apps.sh`: set `USER_CONSOLE_REDIRECT_URIS` to the exact callback(s) under User Web's public origin, ending in `/api/console/auth/callback`, and optionally `USER_CONSOLE_POST_LOGOUT_URIS` ending in `/api/console/auth/logout/return`. The script registers `User Portal Console` as a Confidential, per-application-audience client, as it does for Lexarbor, and writes `IDENTITY_APP_ID_USER_CONSOLE` / `IDENTITY_APP_SECRET_USER_CONSOLE` to the credential hand-off file. Without `USER_CONSOLE_REDIRECT_URIS` the app is skipped.
2. `rebuild-and-test.sh` passes those credentials to `src/user_portal/start-api.sh` with the first registered URIs (or `USER_CONSOLE_REDIRECT_URI` / `USER_CONSOLE_POST_LOGOUT_URI` when set). Without a callback it passes no console client at all, so exported credentials alone can never stop the API from starting; `register-apps.sh` likewise hands off empty console credentials when it skipped the app.
3. `start-api.sh` sets `AdminConsole__ClientId`, `AdminConsole__ClientSecret`, `AdminConsole__RedirectUri` and `AdminConsole__PostLogoutRedirectUri`, and `AdminConsole__Authority` from `USER_CONSOLE_AUTHORITY` when SignaCore's browser-facing issuer differs from `IdentityService:Authority`. Run on its own, a client id without its secret or redirect URI stops the script before the container changes.
4. Give the administrators the `admin` role in SignaCore.

Without the application the Portal runs normally and the console says sign-in is not configured.

## Verification

- `dotnet test src/user_portal/backend/Tests/WebApi.Tests.csproj --filter "AdminConsoleWiringTests|ConsoleStudentsTests"`: the Portal's wiring (anonymous session, unconfigured sign-in, end-user Bearer rejected on console routes) and the student routes against a faked Student service and Identity gateway.
- `python3 tests/deployment/test-user-console-input.py`: the start script and the deployment caller.
- The shared library's own tests are listed on its page.
