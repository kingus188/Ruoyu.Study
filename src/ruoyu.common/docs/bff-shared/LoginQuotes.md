# LoginQuotes.Shared — sign-in page rotation pools

`Ruoyu.Study.LoginQuotes.Shared` (`src/ruoyu.common/backend/Ruoyu.Study.LoginQuotes.Shared/`) holds what every Portal's sign-in line pool shares (ADR-0030 consequences): each sign-in page shows one random enabled line from its own pool and keeps its default line when the pool is empty or unreachable; an administrator fills the pool from that Portal's administration console with AI candidates or lines typed by hand.

Consumers:

- Student owns the student pool (`login_quote` in its database, raw SQL; [Login Quotes](../../../services/ruoyu.student/docs/modules/LoginQuotes.md)) and uses the line rules and the generator; User Portal relays it.
- Teacher Portal and Assistant Portal own their pools in their own databases and use the whole library: entity, store and routes ([Teacher](../../../teacher_portal/docs/modules/AdminConsole.md#login-quotes), [Assistant](../../../assistant_portal/docs/modules/AdminConsole.md#login-quotes)).

## Contents

| Part | Purpose |
|---|---|
| `LoginQuoteText` | A line is 2–40 characters after removing invisible format and control characters, trimming and collapsing whitespace; sources `ai` and `manual`. |
| `LoginQuoteAiOptions`, `LoginQuoteGenerator`, `LoginQuoteAudience` | Optional OpenAI-compatible provider (section `LoginQuoteAi`: `ApiKey`, absolute http(s) `BaseUrl`, `Model`; one 25 s attempt, `max_tokens` 1500). The prompt names the readers (students, teachers or assistants), what they do on the site and topics to avoid. Candidates skip lines already in the pool and are never stored. A key without a usable base address or model counts as not configured. |
| `LoginQuoteEntity`, `ModelBuilder.AddLoginQuotes()`, `LoginQuoteStore<TContext>` | The `login_quote` table (unique `text`) in a Portal's own EF Core model, and the pool over it. A batch is added in one `SaveChanges`; a concurrent add of the same line answers `409`. The random pick happens in memory because a pool is small. |
| `AddLoginQuotes<TContext>(configuration, audience)`, `MapLoginQuotes(publicPath, consolePrefix, consolePolicy)` | Registration and routes. |

## Routes (Teacher and Assistant Portal)

| Route | Answer |
|---|---|
| `GET /api/auth/login-quote` (anonymous) | `{ success, data: { text } }`, `no-store`; `text` is null without an enabled line or when the database does not answer within 2 s |
| `GET {consolePrefix}/login-quotes` | `{ items, aiConfigured, maxLength }` |
| `POST {consolePrefix}/login-quotes` `{ texts, source }` | 1–50 lines; `{ added, skipped }`; `409 conflict` on a concurrent add |
| `PUT {consolePrefix}/login-quotes/{id}` `{ enabled }`, `DELETE …` | Switch on or off, delete; `404 not_found` |
| `POST {consolePrefix}/login-quotes/generate` `{ count, theme }` | 1–20 candidates; `503 ai_not_configured`, `502 ai_unavailable` |

Console routes require the console policy and use the console envelope; User Portal exposes the same console routes over Student's pool.

## Frontend

`utils/loginQuote.ts` reads the line (2 s client budget, default kept on any failure) and breaks a one-line quote after its first full-width comma. `components/console/LoginQuotesPanel.vue` is the 激励语 tab of all three consoles (`readers` names whose sign-in page it serves).

## Verification

- `dotnet test src/teacher_portal/backend/Tests/TeacherWebApi.Tests.csproj --filter LoginQuoteTests` and the same in Assistant Portal: the routes over an in-memory database with a fake AI provider.
- Student's tests cover the line rules, the parser and its own routes against PostgreSQL.
- `python3 tests/deployment/test-login-quote-ai.py`: the three start scripts pass `LoginQuoteAi__*`.
