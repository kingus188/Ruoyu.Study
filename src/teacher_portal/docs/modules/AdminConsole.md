# Administration console

Teacher Portal hosts the administration console for teaching staff and mistake items ([ADR-0030](../../../../docs/adr/0030-portal-hosted-administration.md)). Sign-in, the session, CSRF and the API boundary are the shared [AdminConsole.Shared](../../../ruoyu.common/docs/bff-shared/AdminConsole.md) library; this page records only what is specific to Teacher Portal.

The side navigation lists three areas, **教师**, **错题** and **激励语**; the URL hash (`#teachers`, `#mistakes`, `#quotes`) keeps the open one. A mistake row opens its details on click.

## Where it lives

Teacher Web is published under `/teacher/` (through User Web and the public entry), so the whole console lives under that prefix:

- Page: `/teacher/console/`, a separate Vite entry (`frontend/console/index.html` → `src/console/`), so teacher bundles never load console code. nginx serves it with `no-store`, `X-Frame-Options: DENY` and `Referrer-Policy: no-referrer`.
- API: `/teacher/api/console/*` on Teacher Portal API itself (`AdminConsolePortal.PathBase = "/teacher"`). The package requires the mapped callback path to equal the registered redirect URI's path, so Teacher Web's nginx forwards `/teacher/api/console/` **without** stripping the prefix, unlike the rest of `/teacher/api/`. Both Teacher Web configs carry these locations: the image's `frontend/nginx.conf` and the deployed `conf/nginx.conf` that `start-web.sh` mounts over it. `/teacher/api/console/auth/*` is logged by path only at both hops: Teacher Web, and User Web's `conf/nginx.conf`, which has its own `/teacher/api/console/auth/` location.
- Cookies: `TeacherPortal.ConsoleSession` and `TeacherPortal.ConsoleCsrf`, separate from the teacher sign-in and from the other consoles on the same origin.
- HTTPS: each nginx hop passes `X-Forwarded-Proto: https` on when the request reached it over HTTPS or the hop in front said so (`$console_forwarded_proto`). The public entry must set `X-Forwarded-Proto`.

## Teachers

Teaching Staff owns the teacher records in `ruoyu_teacher`.

On the Teachers page the username or phone search runs as the administrator types (Enter searches at once, `/` focuses it, Esc clears it), and a row of subject chips filters by subject at once. Each row shows all nine subjects in a fixed position, so assignments compare across rows; clicking them opens the subject editor, which lists what saving adds or removes and keeps 保存 disabled until something changes. Student access is a switch that opens a confirmation first. A legacy record without a linked account is marked 未关联账户 and can only be removed. Pages are numbered, and confirmations appear briefly at the bottom of the page. Between 641px and 1180px the date column is hidden and the subject action shows as an icon; on phones each teacher is a card.

| Console route | What it does |
|---|---|
| `GET /teacher/api/console/teachers?keyword&subject&page&pageSize` | One page of teachers (username or phone keyword, subject 1–9). A name or phone the record lacks is filled from SignaCore. |
| `GET /teacher/api/console/identity-accounts?keyword=` | SignaCore account search (2–64 characters; phone when all digits), each marked `isTeacher`. |
| `POST /teacher/api/console/teachers` | Makes an account a teacher with at least one subject. SignaCore must know the account (`502 identity_unavailable` when it cannot answer), the account must be active and have a phone, because teacher records are unique by phone. The stored id, phone and name are SignaCore's. A legacy teacher added by that phone without an account is linked and gets the chosen subjects; a phone already bound to another account answers `409 phone_in_use`, an existing teacher `409 already_teacher`. |
| `PUT /teacher/api/console/teachers/{userId}/subjects` | Replaces the subjects (at least one). The id is used as the record stores it. |
| `DELETE /teacher/api/console/teachers/{userId}` | Revokes the teacher role. `DELETE …/teachers/by-phone/{phone}` removes only a legacy teacher with no account linked (`409 linked_teacher` otherwise). |
| `PUT /teacher/api/console/teachers/{userId}/student-access` | Accepts `{"enabled":true}` or `{"enabled":false}`. In Teacher Management, the student access switch grants or revokes learner-mode access for every profile linked to that account after a confirmation. New and existing teachers start with access off. |
| `GET /teacher/api/console/subjects` | The nine subjects. |

## Mistake items

Emenda owns the items and authenticates the Portal through `MistakeService:ApiKey`. The console returns `502 mistake_not_authorized` when Emenda rejects the Portal credential with 401 or 403.

The page is for checking items against their photos:

- Each row shows the first photo, the subject, the grade and the cause. The number beside the title counts every item; the filters show their own result count.
- Filters for review status, grade, subject and student apply as soon as they change. `/` moves to the student search, and a row's button narrows the list to its student.
- Clicking a row opens **核对错题**: the photos on one side and the subject, grade and student on the other (stacked at 860px and below). Photos can be enlarged, dragged and turned; turning one changes only the view. The original opens in a new tab.
- **上一道** / **下一道** (`K` / `J`) go through everything the filters match, across list pages. **保存并看下一道** (`Ctrl`/`⌘` + `Enter`) saves and goes on; when a correction moves the item out of the filters, the item that takes its place opens.
- The footer lists what a save would change. Closing or stepping with unsaved changes asks first, and a failed save keeps them.

| Console route | What it does |
|---|---|
| `GET /teacher/api/console/students?name=` | Student name search for the filter (Student `/api/students`). |
| `GET /teacher/api/console/mistakes?studentId&subject&grade&reviewStatus&page&pageSize` | One page from Mistake `GET /api/mistakes`, with student names (read at most 6 at a time) and source image paths. |
| `GET /teacher/api/console/mistakes/{id}` | One item. |
| `PUT /teacher/api/console/mistakes/{id}` | Corrects the subject and grade, and moves the item to another student when `studentId` is given, through Emenda's `PUT /api/mistakes/{id}`; source regions are left as they are. |

Images load through Teacher Portal's existing `/teacher/api/image?path=` redirect (`size=medium` in the grid, `size=full` for the original).

## Login quotes

The teacher sign-in page shows one random enabled line from this Portal's own pool (`login_quote` in `ruoyu_teacher`), and its default line when the pool is empty or does not answer within 2 seconds. The console's **激励语** tab lists the pool, asks the optional AI provider for candidates written for teachers, adds the ones the administrator picks or lines typed by hand, switches lines on or off or deletes them, and previews any line on a scaled-down copy of the sign-in page ([page behaviour](../../../ruoyu.common/docs/bff-shared/LoginQuotes.md#frontend)). Routes, rules and limits are the shared [LoginQuotes.Shared](../../../ruoyu.common/docs/bff-shared/LoginQuotes.md): the anonymous `GET /teacher/api/auth/login-quote` (the API sees `/api/auth/login-quote`) and `/teacher/api/console/login-quotes*`. The AI provider is `LoginQuoteAi`; `start-api.sh` passes `LOGIN_QUOTE_AI_*`, defaulting to the analysis provider's `VL_*`.

## Deployment

The console also requires explicit Web and API client networks; configure `TEACHER_CONSOLE_ALLOWED_NETWORKS` and the nginx allowlists as described in [Deployment](../development/Deployment.md#console-client-networks-iktpsm). With no allowed networks, the page is denied and every login/API endpoint is unavailable, including existing sessions.

1. Register the console with `docs/deploy-test/scripts/register-apps.sh`: set `TEACHER_CONSOLE_REDIRECT_URIS` to the exact public callback ending in `/teacher/api/console/auth/callback`, and optionally `TEACHER_CONSOLE_POST_LOGOUT_URIS` ending in `/teacher/api/console/auth/logout/return`. The script registers `Teacher Portal Console` as a Confidential, per-application-audience client and hands off `IDENTITY_APP_ID_TEACHER_CONSOLE` / `IDENTITY_APP_SECRET_TEACHER_CONSOLE`; without the URIs it skips the app.
2. `rebuild-and-test.sh` passes `TEACHER_CONSOLE_*` only to `src/teacher_portal/start-api.sh`, with the first registered URIs.
3. `start-api.sh` sets `AdminConsole__*`; a client id without its secret or redirect URI stops the script before the container changes.
4. Give the administrators the `admin` role in SignaCore.

Once a client network is admitted, a missing SignaCore application leaves the Portal running normally and the console reports that sign-in is not configured.

## Verification

- `dotnet test src/teacher_portal/backend/Tests/TeacherWebApi.Tests.csproj --filter ConsoleTeacherTests`: sign-in under `/teacher`, anonymous and end-user Bearer rejection, teacher grant/list/subjects/revoke against an in-memory database, account search, and mistake list/update against faked Mistake, Student and Identity services with the Portal API key.
- `node --test tests/frontend/admin-console-mistakes.test.cjs`: the change summary, the grade grid, filters, the unsaved-changes question, the save request and the save-and-next flow of the Mistakes page.
- `dotnet test src/teacher_portal/backend/Tests/TeacherWebApi.Tests.csproj --filter LoginQuoteTests`: the pool routes over an in-memory database and a fake AI provider.
- `python3 tests/deployment/test-teacher-console-input.py` and `test-user-console-input.py`: the start script and the deployment caller.
