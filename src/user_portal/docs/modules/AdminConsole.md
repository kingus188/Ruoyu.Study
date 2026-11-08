# Administration console

User Portal hosts the administration console for the student side of the platform ([ADR-0030](../../../../docs/adr/0030-portal-hosted-administration.md)). Sign-in, the session, CSRF and the API boundary are the shared [AdminConsole.Shared](../../../ruoyu.common/docs/bff-shared/AdminConsole.md) library; this page records only what is specific to User Portal.

## Current scope

The console has three areas: **学生** (students) and **上传记录** (Upload Records), which replace the retired Ruoyu.Admin screens, and **激励语** (the sign-in page's rotation pool).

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

### Upload Records

Student owns the records (Learner context); Mistake Learning owns the mistake items created from them.

| Console route | What it does |
|---|---|
| `GET /api/console/uploads?status&studentId&page&pageSize` | One page from Student's `/api/uploads`, newest first, with each student's name (read at most 6 at a time; an unreadable name shows the id). |
| `GET /api/console/uploads/{studentId}/{recordId}` | The record with its images (path, type, rotation), comments, return reason and content revision. Images load through the Portal's existing `/api/image?path=` redirect: Student's `size=medium` thumbnail in the grid, `size=full` for the original. Only images of type `mistake` can be selected for assignment. |
| `POST …/reset-status` | Sets Student's status to 待处理 (1), 处理中 (2) or 已退回 (5). 待处理 and 处理中 both hand the record to Mistake's automatic processing again. |
| `POST …/rotate` | Rotates one image by 90, 180 or 270 degrees; the body carries the image path the page showed (`expectedPath`). Student writes a rotated copy, so the record's content changes. |
| `DELETE …/images/{index}?path=` | Removes one image, named by position and the path the page showed; removing the last one deletes the record. |
| `POST …/assign` | Creates mistake items from groups of images (1–10 groups, up to 100 positions each; each has a request key, subject, grade, image positions and optional comments). |

Rotate and remove read the record first and answer `409 record_changed` when the image at that position is no longer the one the page showed.

**Assignment.** The page sends the content revision its groups were built against; whenever a reload shows a different revision, it drops every unsent group and selection. The console reads the record again, refuses with `409 record_changed` if the revision differs or a position is out of range, and with `400` if a position is not a `mistake` image, all before the first group is sent. It then calls Mistake's administrator-only `POST /api/mistakes/upload` once per group. The Bearer is the administrator's own SignaCore access token from the console session (`AdminConsoleAccessToken`), so Mistake records who created the items.

- **Managed form** (`expectedContentRevision`, `requestKey`, `imagePaths`), used while Mistake's source intake is on (`Mistake:SourceIntake:Enabled=true` with its prerequisites, see Mistake's deployment page). A resubmission with the same request keys cannot create a group twice.
- **Legacy form** (paths only), used for the rest of the request after Mistake answers `503 intake_disabled`, as Ruoyu.Admin did without managed mode. It is not idempotent: if an answer is lost, resubmitting can create a group twice. The answer's `mode` says which form was used.

Groups after a failed one are not attempted. Each group answers `created`, `not_authorized`, `rejected` (with Mistake's `errorKind`, shown as a specific message), `unavailable` or `not_attempted`; the page keeps the request keys for a resubmission.

Mistake must accept the token: its audience is the console's own SignaCore application, so Mistake's `IdentityService:AdminAudience` has to list the console application id (see [Deployment](#deployment)). Otherwise every group answers `not_authorized`; `errorKind=authentication_required` means Mistake has no identity trust configured at all.

A record Student has frozen for Mistake's processing answers `409 source_frozen`; rotating an image while the record is 处理中 is refused.

### Login quotes

The student sign-in page shows one random enabled line from Student's pool ([Login Quotes](../../../services/ruoyu.student/docs/modules/LoginQuotes.md)); the anonymous `GET /api/auth/login-quote` answers `{ text }`, null (the page shows its default line) when the pool is empty or Student does not answer within 2 seconds, with `no-store`. The page asks only while signed out.

| Console route | What it does |
|---|---|
| `GET /api/console/login-quotes` | The pool, newest first, whether an AI provider is configured, and the 40-character limit. |
| `POST /api/console/login-quotes/generate` | 1–20 AI candidates with an optional theme (up to 60 characters); nothing is stored. Waits up to 60 s (Student's AI attempt is at most about 25 s). `503 ai_not_configured` without a provider; any other Student 503 is `502 upstream_unavailable`. |
| `POST /api/console/login-quotes` | Adds picked candidates (`source: "ai"`) or a line typed by hand (`manual`); 1–50 lines of 2–40 characters; lines already in the pool are skipped and counted. |
| `PUT /api/console/login-quotes/{id}` / `DELETE …` | Switches a line on or off, or deletes it. |

## Where it lives

- Page: `/console/` on User Web, a separate Vite entry (`frontend/console/index.html` → `src/console/`), so student bundles never load console code. User Web's nginx serves it with `no-store`, `X-Frame-Options: DENY` and `Referrer-Policy: no-referrer`.
- API: `/api/console/*` on User Portal API, through User Web's `/api/` proxy. nginx forwards `X-Forwarded-Proto` as `https` when the request reached it over HTTPS or an outer TLS terminator said so, and console routes use that scheme for cookies: the console's cookies are Secure, and antiforgery does not run on what it believes is plain HTTP. `/api/console/auth/*` has its own nginx location that logs the path without the query string, because the callback carries a one-time code and state. Both the image's `frontend/nginx.conf` and the deployed `conf/nginx.conf` carry the console locations (`python3 tests/deployment/test-console-nginx.py`).
- Cookies: `UserPortal.ConsoleSession` (session) and `UserPortal.ConsoleCsrf` (antiforgery). The student sign-in keeps its own Bearer tokens in browser storage; the two never authenticate each other's routes.

## Deployment

The console also requires explicit Web and API client networks; configure `USER_CONSOLE_ALLOWED_NETWORKS` and the nginx allowlists as described in [Deployment](../development/Deployment.md#console-client-networks-iktpsm). With no allowed networks, the page is denied and every login/API endpoint is unavailable, including existing sessions.

The console needs its own SignaCore application, separate from the User Portal application students sign in with:

1. Register it with `docs/deploy-test/scripts/register-apps.sh`: set `USER_CONSOLE_REDIRECT_URIS` to the exact callback(s) under User Web's public origin, ending in `/api/console/auth/callback`, and optionally `USER_CONSOLE_POST_LOGOUT_URIS` ending in `/api/console/auth/logout/return`. The script registers `User Portal Console` as a Confidential, per-application-audience client, as it does for Lexarbor, and writes `IDENTITY_APP_ID_USER_CONSOLE` / `IDENTITY_APP_SECRET_USER_CONSOLE` to the credential hand-off file. Without `USER_CONSOLE_REDIRECT_URIS` the app is skipped.
2. `rebuild-and-test.sh` passes those credentials to `src/user_portal/start-api.sh` with the first registered URIs (or `USER_CONSOLE_REDIRECT_URI` / `USER_CONSOLE_POST_LOGOUT_URI` when set). Without a callback it passes no console client at all, so exported credentials alone can never stop the API from starting; `register-apps.sh` likewise hands off empty console credentials when it skipped the app.
3. `start-api.sh` sets `AdminConsole__ClientId`, `AdminConsole__ClientSecret`, `AdminConsole__RedirectUri` and `AdminConsole__PostLogoutRedirectUri`, and `AdminConsole__Authority` from `USER_CONSOLE_AUTHORITY` when SignaCore's browser-facing issuer differs from `IdentityService:Authority`. Run on its own, a client id without its secret or redirect URI stops the script before the container changes.
4. Give the administrators the `admin` role in SignaCore.
5. For upload assignment, start Mistake with the console application in its administrator audiences: `rebuild-and-test.sh` exports `MISTAKE_ADMIN_AUDIENCES` from `IDENTITY_APP_ID_USER_CONSOLE` and `IDENTITY_APP_ID_TEACHER_CONSOLE`, and `src/services/ruoyu.mistake/start.sh` passes it as `IdentityService__AdminAudience`.

Once a client network is admitted, a missing SignaCore application leaves the Portal running normally and the console reports that sign-in is not configured.

## Verification

- `dotnet test src/user_portal/backend/Tests/WebApi.Tests.csproj --filter "AdminConsoleWiringTests|ConsoleStudentsTests|ConsoleUploadsTests"`: the Portal's wiring (anonymous session, unconfigured sign-in, end-user Bearer rejected on console routes), the student routes against a faked Student service and Identity gateway, and the upload routes against faked Student and Mistake services, including assignment with the session's access token.
- `python3 tests/deployment/test-user-console-input.py`: the start script and the deployment caller.
- `python3 tests/deployment/test-mistake-admin-audience.py`: Mistake's start script passes the administrator audiences.
- The shared library's own tests are listed on its page.
