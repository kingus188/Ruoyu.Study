# Administration console

Teacher Portal hosts the administration console for teaching staff and mistake items ([ADR-0030](../../../../docs/adr/0030-portal-hosted-administration.md)). Sign-in, the session, CSRF and the API boundary are the shared [AdminConsole.Shared](../../../ruoyu.common/docs/bff-shared/AdminConsole.md) library; this page records only what is specific to Teacher Portal.

## Where it lives

Teacher Web is published under `/teacher/` (through User Web and the public entry), so the whole console lives under that prefix:

- Page: `/teacher/console/`, a separate Vite entry (`frontend/console/index.html` → `src/console/`), so teacher bundles never load console code. nginx serves it with `no-store`, `X-Frame-Options: DENY` and `Referrer-Policy: no-referrer`.
- API: `/teacher/api/console/*` on Teacher Portal API itself (`AdminConsolePortal.PathBase = "/teacher"`). The package requires the mapped callback path to equal the registered redirect URI's path, so Teacher Web's nginx forwards `/teacher/api/console/` **without** stripping the prefix, unlike the rest of `/teacher/api/`. `/teacher/api/console/auth/*` is logged by path only.
- Cookies: `TeacherPortal.ConsoleSession` and `TeacherPortal.ConsoleCsrf`, separate from the teacher sign-in and from the other consoles on the same origin.
- HTTPS: nginx passes `X-Forwarded-Proto: https` on when the request reached it over HTTPS or a proxy in front said so. User Web's `/teacher/` location and the public entry must therefore forward `X-Forwarded-Proto` as well.

## Teachers

Teaching Staff owns the teacher records in `ruoyu_teacher`.

| Console route | What it does |
|---|---|
| `GET /teacher/api/console/teachers?keyword&subject&page&pageSize` | One page of teachers (username or phone keyword, subject filter). |
| `GET /teacher/api/console/identity-accounts?keyword=` | SignaCore account search (2–64 characters; phone when all digits), each marked `isTeacher`. |
| `POST /teacher/api/console/teachers` | Makes an account a teacher with at least one subject; phone and name come from SignaCore when it answers. An existing teacher answers `409 already_teacher`. |
| `PUT /teacher/api/console/teachers/{userId}/subjects` | Replaces the subjects (at least one). |
| `DELETE /teacher/api/console/teachers/{userId}` | Revokes the teacher role. `DELETE …/teachers/by-phone/{phone}` removes an old teacher added by phone with no account id. |
| `GET /teacher/api/console/subjects` | The nine subjects. |

## Mistake items

Mistake Learning owns the items. Every call carries the administrator's own SignaCore access token from the console session, so Mistake's `IdentityService:AdminAudience` must list the Teacher Portal Console application (see Deployment); otherwise the console answers `502 mistake_not_authorized`.

| Console route | What it does |
|---|---|
| `GET /teacher/api/console/students?name=` | Student name search for the filter (Student `/api/students`). |
| `GET /teacher/api/console/mistakes?studentId&subject&grade&reviewStatus&page&pageSize` | One page from Mistake `GET /api/mistakes`, with student names (read at most 6 at a time) and source image paths. |
| `GET /teacher/api/console/mistakes/{id}` | One item. |
| `PUT /teacher/api/console/mistakes/{id}` | Corrects the subject and grade only, through Mistake's administrator-only `PUT /api/mistakes/{id}`; the student and source regions are left as they are. |

Images load through Teacher Portal's existing `/teacher/api/image?path=` redirect (`size=medium` in the grid, `size=full` for the original).

## Deployment

1. Register the console with `docs/deploy-test/scripts/register-apps.sh`: set `TEACHER_CONSOLE_REDIRECT_URIS` to the exact public callback ending in `/teacher/api/console/auth/callback`, and optionally `TEACHER_CONSOLE_POST_LOGOUT_URIS` ending in `/teacher/api/console/auth/logout/return`. The script registers `Teacher Portal Console` as a Confidential, per-application-audience client and hands off `IDENTITY_APP_ID_TEACHER_CONSOLE` / `IDENTITY_APP_SECRET_TEACHER_CONSOLE`; without the URIs it skips the app.
2. `rebuild-and-test.sh` passes `TEACHER_CONSOLE_*` only to `src/teacher_portal/start-api.sh`, with the first registered URIs, and adds the console application id to Mistake's `MISTAKE_ADMIN_AUDIENCES`.
3. `start-api.sh` sets `AdminConsole__*`; a client id without its secret or redirect URI stops the script before the container changes.
4. Give the administrators the `admin` role in SignaCore.

Without the application the Portal runs normally and the console says sign-in is not configured.

## Verification

- `dotnet test src/teacher_portal/backend/Tests/TeacherWebApi.Tests.csproj --filter ConsoleTeacherTests`: sign-in under `/teacher`, anonymous and end-user Bearer rejection, teacher grant/list/subjects/revoke against an in-memory database, account search, and mistake list/update against faked Mistake, Student and Identity services with the session's token.
- `python3 tests/deployment/test-teacher-console-input.py` and `test-user-console-input.py`: the start script and the deployment caller.
