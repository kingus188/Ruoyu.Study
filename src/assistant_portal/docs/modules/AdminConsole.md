# Administration console

Assistant Portal hosts the administration console for assistants ([ADR-0030](../../../../docs/adr/0030-portal-hosted-administration.md)). Sign-in, the session, CSRF and the API boundary are the shared [AdminConsole.Shared](../../../ruoyu.common/docs/bff-shared/AdminConsole.md) library; this page records only what is specific to Assistant Portal.

## Where it lives

Assistant Web is published under `/assistant/` (through User Web and the public entry), so the whole console lives under that prefix:

- Page: `/assistant/console/`, a separate Vite entry (`frontend/console/index.html` → `src/console/`), so assistant bundles never load console code. nginx serves it with `no-store`, `X-Frame-Options: DENY` and `Referrer-Policy: no-referrer`.
- API: `/assistant/api/console/*` on Assistant Portal API itself (`AdminConsolePortal.PathBase = "/assistant"`). The package requires the mapped callback path to equal the registered redirect URI's path, so Assistant Web's nginx forwards `/assistant/api/console/` **without** stripping the prefix, unlike the rest of `/assistant/api/`. Both Assistant Web configs carry these locations: the image's `frontend/nginx.conf` and the deployed `conf/nginx.conf` that `start-web.sh` mounts over it. `/assistant/api/console/auth/*` is logged by path only at both hops: Assistant Web, and User Web's `conf/nginx.conf`, which has its own `/assistant/api/console/auth/` location.
- Cookies: `AssistantPortal.ConsoleSession` and `AssistantPortal.ConsoleCsrf`, separate from the assistant sign-in and from the other consoles on the same origin.
- HTTPS: each nginx hop passes `X-Forwarded-Proto: https` on when the request reached it over HTTPS or the hop in front said so (`$console_forwarded_proto`). The public entry must set `X-Forwarded-Proto`.

## Assistants

Teaching Staff owns the assistant records in `ruoyu_assistant`.

| Console route | What it does |
|---|---|
| `GET /assistant/api/console/assistants?keyword&subject&page&pageSize` | One page of assistants (username, phone or account id keyword, subject 1–9). A name or phone the record lacks is filled from SignaCore. Each row carries the record's `isActive`, shown as 已停用 when false; sign-in does not read that column today (the [table page](../database/tables/assistant_accounts.md) describes it as a disable switch, which the code does not implement). |
| `GET /assistant/api/console/identity-accounts?keyword=` | SignaCore account search (2–64 characters; phone when all digits), each marked `isAssistant`. |
| `POST /assistant/api/console/assistants` | Makes an account an assistant with at least one subject. SignaCore must know the account (`502 identity_unavailable` when it cannot answer), the account must be active and have a phone, because assistant records are unique by phone. The stored id, phone and name are SignaCore's. A legacy assistant added by that phone without an account is linked and gets the chosen subjects; a phone already bound to another account answers `409 phone_in_use`, an existing assistant `409 already_assistant`. |
| `PUT /assistant/api/console/assistants/{userId}/subjects` | Replaces the subjects (at least one). The id is used as the record stores it. |
| `DELETE /assistant/api/console/assistants/{userId}` | Revokes the assistant role. `DELETE …/assistants/by-phone/{phone}` removes only a legacy assistant with no account linked (`409 linked_assistant` otherwise). |
| `GET /assistant/api/console/subjects` | The nine subjects. |

Teacher and assistant roles are meant to be exclusive ([assistant_accounts](../database/tables/assistant_accounts.md)); that cross-Portal check is not implemented yet, here or in Ruoyu.Admin, so the console does not enforce it either.

## Login quotes

The assistant sign-in page shows one random enabled line from this Portal's own pool (`login_quote` in `ruoyu_assistant`), and its default line when the pool is empty or does not answer within 2 seconds. The console's **激励语** tab lists the pool, asks the optional AI provider for candidates written for assistants, adds the ones the administrator picks or a line typed by hand, and switches lines on or off or deletes them. Routes, rules and limits are the shared [LoginQuotes.Shared](../../../ruoyu.common/docs/bff-shared/LoginQuotes.md): the anonymous `GET /assistant/api/auth/login-quote` (the API sees `/api/auth/login-quote`) and `/assistant/api/console/login-quotes*`. The AI provider is `LoginQuoteAi`; `start-api.sh` passes `LOGIN_QUOTE_AI_*`, defaulting to the analysis provider's `VL_*`.

## Deployment

The console also requires explicit Web and API client networks; configure `ASSISTANT_CONSOLE_ALLOWED_NETWORKS` and the nginx allowlists as described in [Deployment](../development/Deployment.md#console-client-networks-iktpsm). With no allowed networks, the page is denied and every login/API endpoint is unavailable, including existing sessions.

1. Register the console with `docs/deploy-test/scripts/register-apps.sh`: set `ASSISTANT_CONSOLE_REDIRECT_URIS` to the exact public callback ending in `/assistant/api/console/auth/callback`, and optionally `ASSISTANT_CONSOLE_POST_LOGOUT_URIS` ending in `/assistant/api/console/auth/logout/return`. The script registers `Assistant Portal Console` as a Confidential, per-application-audience client and hands off `IDENTITY_APP_ID_ASSISTANT_CONSOLE` / `IDENTITY_APP_SECRET_ASSISTANT_CONSOLE`; without the URIs it skips the app.
2. `rebuild-and-test.sh` passes `ASSISTANT_CONSOLE_*` only to `src/assistant_portal/start-api.sh`, with the first registered URIs. The Assistant console does not call Mistake, so it is not an administrator audience there.
3. `start-api.sh` sets `AdminConsole__*`; a client id without its secret or redirect URI stops the script before the container changes.
4. Give the administrators the `admin` role in SignaCore.

Once a client network is admitted, a missing SignaCore application leaves the Portal running normally and the console reports that sign-in is not configured.

## Verification

- `dotnet test src/assistant_portal/backend/Tests/AssistantWebApi.Tests.csproj --filter ConsoleAssistantTests`: sign-in under `/assistant`, anonymous and end-user Bearer rejection, assistant grant, link, phone conflict and account checks, revoke by account and by phone, the stored id spelling, name fill, and account search, against an in-memory database and a faked Identity gateway.
- `dotnet test src/assistant_portal/backend/Tests/AssistantWebApi.Tests.csproj --filter LoginQuoteTests`: the pool routes over an in-memory database and a fake AI provider.
- `python3 tests/deployment/test-assistant-console-input.py` and `test-user-console-input.py`: the start script and the deployment caller.
