---

The Assistant Portal portion of this decision was superseded by [ADR-0034](0034-retire-assistant-portal.md).
status: accepted
date: 2026-11-06
---

# ADR-0030: Portals host their own administration; retire Ruoyu.Admin and Storage Audit

> [ADR-0031](./0031-retire-mistake-to-emenda.md) supersedes the Mistake-specific authentication and assignment steps below. The Portals authorize administrators through their console sessions and call Emenda with a Portal API key. Emenda Standalone accepts the path-based upload form.

- Status: Accepted (maintainer decision of 2026-11-06; the target design, implemented step by step as described in "Migration order"). Steps 1–4 are implemented in this repository (2026-11-07). Still open outside it: disabling or deleting the existing SignaCore `ADMIN` registration on deployed hosts, and archiving the Ruoyu.Admin repository.
- Scope: User Portal, Teacher Portal, Assistant Portal, Learner, Mistake Learning, Homework, Storage Audit, the external Ruoyu.Admin and SignaCore
- Partially supersedes: [ADR-0010](./0010-extract-ruoyu-admin.md) — the decision that the platform's administration console is Ruoyu.Admin. ADR-0010's record of how the code was moved out stays valid history.

## Context

[ADR-0010](./0010-extract-ruoyu-admin.md) moved the Admin Portal into the separate repository Ruoyu.Admin. It is still deployed as an extra container with its own `ruoyu_admin` database and its own SignaCore application. Every administrative screen for this repository's services goes through it:

- Student profiles, Account Mapping, Open Subjects and Upload Record handling, through calls to Student;
- Mistake Item query, edit, submit and re-analysis, through calls to Mistake;
- teacher and assistant administration, by proxying the Teacher Portal and Assistant Portal `/api/admin/*` endpoints with an administrator token issued for its own AppId (the `RuoyuAdminApiAuthorization` policy);
- Identity account search, by proxying the Identity gateway with `X-Admin-AppId` / `X-Admin-AppSecret`;
- Storage Audit, the only context it owns, which reads StorageReferences v1 snapshots (the contract document was removed in step 4; see git history) from Student, Mistake and Homework and lists objects it did not see referenced. It never deletes anything.

This has three costs:

- One more service, database and SignaCore application to deploy and operate.
- Its service clients are hand-written copies of this repository's DTOs. ADR-0010 already notes that an upstream field change produces no compile error there, only runtime deserialization drift.
- Administrative features for a Portal's own business live in a different repository from that business. A new feature, such as configuring the rotating motivational lines on a Portal's login page, would need paired changes in two repositories.

Lexarbor (external) already shows a self-contained alternative: its own host serves its management UI behind SignaCore hosted login and admits only principals with the SignaCore administrator role.

## Decision

### 1. Each Portal hosts the administration of its own business

User Portal, Teacher Portal and Assistant Portal each provide an administration console in their existing deployment unit. No new service is added.

Domain services keep their data ownership. A console reaches Student, Mistake and Homework over the existing service HTTP contracts. Where a domain service must see the administrator themself (Mistake's administrator-only writes), the console forwards the administrator's own SignaCore access token from its server-side session. That token's audience is the console's own application, so the service lists the console application ids in its administrator audiences (`IdentityService:AdminAudience`, which accepts several ids), next to Ruoyu.Admin's `ADMIN` application while that still runs. Student is **not** merged into User Portal: Teacher Portal, Mistake and other callers depend on Student, and a domain service must not become a dependency of, or be folded into, a browser-facing BFF.

### 2. Administrators sign in with SignaCore hosted login, as Lexarbor does

- Each console uses the ASP.NET Core OpenID Connect handler with SignaCore for authorization code + PKCE S256, server-side code redemption and RP-initiated logout. The shared library keeps tickets server-side, enforces antiforgery on management writes, and gates admission on the validated SignaCore access token. See the [shared console contract](../../src/ruoyu.common/docs/bff-shared/AdminConsole.md) for the required SignaCore capabilities and rollout order.
- A principal is admitted only when its SignaCore access token carries the administrator role (`role=admin`). The check runs before sign-in, after both tokens are validated, so a non-administrator never gets a session. The session cannot outlive that access token, so a role removed in SignaCore takes effect at the next sign-in at the latest. Like Lexarbor and unlike Ruoyu.Admin, there is no separate administrator allowlist.
- All three consoles admit the same SignaCore administrators. Each console has its own session, so an administrator signs in to each one separately.
- Each console gets its own SignaCore application: a Confidential, code-flow client with a per-application audience and exact redirect URIs, registered by `docs/deploy-test/scripts/register-apps.sh` in the same way as Lexarbor. The existing User, Teacher and Assistant Portal applications keep their shared audience for end-user sign-in and are not repurposed.
- The console's session cookie and API routes are separate from the Portal's existing end-user bearer-token session ([ADR-0020](./0020-portal-browser-session-renewal.md)). Console APIs accept only the console session and reject an inbound `Authorization` header. The route prefix must not collide with existing end-user routes; for example, Teacher Portal's teacher-facing `/api/admin/vocabulary/*` routes are not administrator routes.
- The shared authentication wiring and console layout are implemented once in `ruoyu.common` (backend library and `frontend/shared/`) and reused by the three Portals.
- Each console is a separate frontend entry in its Portal, so end-user bundles do not ship console code.

### 3. Where Ruoyu.Admin's capabilities go

| Ruoyu.Admin capability | New home | Data owner (unchanged) |
|---|---|---|
| Student profiles, grades, Account Mapping, Open Subjects, Identity account search for linking | User Portal console | Learner (Student service); accounts in SignaCore |
| Upload Record handling: list, preview, reset status, assign, rotate, remove image | User Portal console | Learner (Student service); assignment by Mistake Learning |
| Mistake Item query and edit (subject, grade, student); creating items from an Upload Record is the User Portal console's assignment above | Teacher Portal console | Mistake Learning |
| Teacher administration and Identity account search | Teacher Portal console | Teaching Staff |
| Assistant administration and Identity account search | Assistant Portal console | Teaching Staff |

All three consoles admit the same administrators, so this placement decides only where a capability appears, not who may use it.

### 4. Capabilities retired, not moved

- **Storage Audit**: the context, its scheduled and on-demand runs, its records and resolutions, and the `ruoyu_admin` database. Any future replacement needs a new decision.
- **"待办与概况" dashboard**: no per-Portal replacement.
- **Legacy upload cleanup** (`legacy-check` / `legacy-clean`).
- **`migrate-images`**: already a no-op, because the Mistake polling worker moves images itself.
- **Manual upload analysis** (Ruoyu.Admin's `analyze`): already answered 501, because analysis moved to Mistake's polling worker. Setting a record back to 待处理 in the console hands it to that worker again.

Upload assignment uses Mistake's managed (source-intake) form when Mistake's intake is on, and otherwise the legacy form, as Ruoyu.Admin did without its managed mode; only the managed form makes a resubmission idempotent.
- **Ruoyu.Admin's own database-hosted settings** (`AppSettings`), which configure only Ruoyu.Admin.

### 5. StorageReferences v1 is retired in two steps

The only consumer of StorageReferences v1 is Storage Audit.

1. When Ruoyu.Admin is stopped, Student, Mistake and Homework turn the references endpoints off with the existing switch (`503 references_disabled`).
2. A later change removes the endpoints, the `StorageReferences` code in `ruoyu.common`, the dedicated RS256 trust configuration and the contract documents. A migration drops the snapshot tables. Snapshots already expire and are not business data, so nothing is lost; git history keeps the implementation if a future decision needs it.

### 6. Migration order

1. Build the shared console authentication and layout, then the three consoles with the capabilities in section 3. Ruoyu.Admin keeps running meanwhile, and the Teacher and Assistant Portal `/api/admin/*` endpoints keep accepting its administrator token.
2. Move end-to-end coverage to the consoles: `tests/e2e/cases/04-admin-bind-student.py` binds a student through the User Portal console, and the administrator session helper `tests/e2e/lib/admin_session.py` (covered by `tests/e2e/test_admin_session.py`) signs in to a console instead of Ruoyu.Admin.
3. Stop Ruoyu.Admin. Remove it from deployment scripts, the deployment order and the `ruoyu_admin` database provisioning. Remove the `ADMIN` SignaCore application and its id from every `AdminAudience` list, and remove the Teacher and Assistant Portal endpoints that only Ruoyu.Admin called together with their use of the `RuoyuAdminApiAuthorization` policy. The admin-audience JWT scheme itself stays wherever a console forwards its administrator token (Mistake). Turn StorageReferences off (section 5, step 1).
4. Remove StorageReferences (section 5, step 2) and archive the Ruoyu.Admin repository.

`PROJECT.md`, `CONTEXT-MAP.md` and the deployment documentation describe current facts. Each step updates them when it lands, not before.

### 7. Console networks fail closed (2026-11-08 amendment, IKTPSM)

Portal-hosted administration must not become an unrestricted public surface merely because the Portal is public. [Issue IKTPSM](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKTPSM) adds two independent controls: each Portal Web denies console HTML and API paths by default, and `AdminConsole.Shared` restricts both the API middleware and every hosted-login endpoint to `AdminConsole:AllowedNetworks` CIDRs. The accepted default is **fully closed**: no implicit loopback or RFC1918 client access, and an empty or malformed backend allowlist disables the console without stopping the end-user Portal.

Private/loopback proxy hops may supply the original client address, but their own network is not permission to use the console. The ingress must replace untrusted forwarded-address headers and internal hops must be private; the shared [network boundary contract](../../src/ruoyu.common/docs/bff-shared/AdminConsole.md#network-boundary) defines resolution and failure behavior. Role, session, CSRF and end-user authentication remain unchanged. Existing deployments need both Web and API client networks configured before administrators can sign in. No SignaCore package change or domain migration is required.

## Consequences

- One fewer container, database and SignaCore application once step 3 lands, and three new console applications in SignaCore.
- Administrative features are built in the same repository as the services they call, so a contract change fails at compile time instead of drifting at runtime.
- Administrators sign in to up to three consoles instead of one.
- Each Portal hosts a network-restricted administrator surface: hosted login, session, CSRF and the role check. Implementing the API boundary once in `ruoyu.common` keeps this from being written three times, but each Portal's deployment must configure its own HTTPS callback, secret and client networks in both Web and API.
- The platform no longer observes unreferenced objects in object storage. Orphaned objects can accumulate unnoticed until a new decision restores some form of audit.
- [PD-004](../pending-decisions.md) loses Ruoyu.Admin as a consumer of the Identity gateway headers, and User Portal becomes one if its console searches Identity accounts the same way. [PD-007](../pending-decisions.md) loses the Ruoyu.Admin Mistake list as an affected caller.
- The rotating login-page lines are the first feature built on these consoles. Each Portal's pool is owned by that Portal's side (User Portal's by Student, Teacher Portal's and Assistant Portal's by their own databases). Its behavior is specified in a separate capability document, not in this ADR: [Login Quotes](https://github.com/philfanzhou/Studia/blob/main/docs/modules/LoginQuotes.md) for the student side.

## Alternatives considered

- **Keep Ruoyu.Admin as the single console and add new features there.** One sign-in for administrators, but it keeps the extra deployment and the hand-copied DTOs, and every Portal feature needs paired cross-repository changes. Rejected.
- **Give Student its own management UI, as Lexarbor has.** Student is an internal service with no frontend. It would have to be exposed publicly with its own HTTPS callback, session and CSRF boundary, duplicating what the Portals already front. Rejected.
- **Merge Student into the User Portal API.** It would make a BFF the owner of learner data that Teacher Portal and Mistake depend on, and reverse the dependency direction. Rejected.
- **Move Storage Audit into one Portal.** It belongs to no Portal's business and would bring its own database and worker along. Deferred: it is retired now, and any replacement needs a new decision.
