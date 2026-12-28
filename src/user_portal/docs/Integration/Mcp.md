# Ruoyu MCP

This page describes current access. See the [target provider and Skills over MCP design](../../../../docs/integrations/exam-analysis.md) for proposed capabilities and migration boundaries.

Send a trusted agent the public HTTPS URL at /mcp/setup.html and ask it to install Ruoyu MCP. The HTML contains the complete pairing protocol without JavaScript or sign-in. Send the code and the absolute /mcp/authorize URL to the user, who signs in and approves there. Never put codes in URLs.

For WorkBuddy, verify /mcp/install.py against the SHA-256 on the setup page, then run it with Python 3.9+ using the trusted HTTPS origin. Update the published hash whenever the script changes. The script stores a permanent plaintext bearer in the private user profile ~/.workbuddy/mcp.json, preserves other servers, checks for concurrent edits and verifies tool discovery. Reload WorkBuddy and confirm the tools are visible in a fresh session. Other clients use their native credential stores.

Git checks out `public/mcp/install.py` with LF endings. The User Portal Vite build also normalizes CRLF in the output copy and fails if the resulting bytes do not match the SHA-256 published in `mcp/setup.html`. Review intentional script changes before updating the published hash. Run `node --test tests/frontend/mcp-installer-build.test.cjs` from the repository root and `npm run build` from the User Portal frontend. Verify the downloaded script against the served page without an installer override before promotion.

Filter Portal API logs by Ruoyu MCP for device, approve, token, initialize, tools/list and transport events. Only the allowlisted stage, HTTP status and presence of Origin are recorded. A transport status indicates HTTP delivery. The installer also checks JSON-RPC results.

Configure one native Streamable HTTP server named **ruoyu** at `https://<user-portal-host>/mcp`. Sign in to the student portal, open **我的 → 智能助手授权 · MCP** and open the setup link and send its prompt to a trusted agent. Enter only a code from a pairing you initiated. Review the linked students and choose the tools to allow. One approval covers all students linked to this account, including future links. Removing a link blocks that student on the next request. To extend an older single-student grant, revoke it and pair again. Revoke an approval from the same panel, including before redemption.

Teachers can open `/mcp/authorize` and manage read-only grants for students linked to their own account even when student portal access is disabled. In that case the page loads only `id` and `name` through authenticated `GET /api/mcp/students`. An empty list still allows revocation. A failed mapping lookup returns 503. Approval and tool calls independently verify the account link. Removing the link blocks the next call. Changing the student portal switch alone does not revoke an MCP grant.

## Private provider contract v1

The [descriptor schema](../../../../docs/integrations/mcp-provider-v1.schema.json) and [Emenda v1 fixture](../../backend/WebApi/Mcp/Contracts/emenda.v1.json) define the contract for private discovery. The fixture contains only reviewed operation metadata. Copy it unchanged into the provider contract tests and compare parsed JSON on both sides before releasing a change. The [second provider fixture](../../backend/Tests/Fixtures/sample.v1.json) exercises namespace isolation. This admission library does not enable new routes by itself.

1. Register a lower-case provider key, an operator-approved absolute private Streamable HTTP endpoint, a dedicated credential configuration reference and a reviewed policy. Emenda uses the existing `EmendaService:BaseUrl` with `/api/mcp` and `EmendaService:ApiKey`. Never accept connection settings from a request or a descriptor. Disable redirects and cookies in the transport. Keep `ruoyu` reserved.
2. Validate the whole registry before use. Each new operation has one exact grant and public name formed from the key, an underscore and the local name. Only Emenda retains the four unprefixed read names below. Reserve them even while Emenda is offline. Duplicate keys, grants or credential references invalidate registration.
3. Use authenticated MCP `tools/list` discovery. Return the descriptor under `result._meta["ruoyu.study/provider"]` on the private transport. Match the advertised names and input schemas with the standard tools across all pages before admission. Use closed object inputs. Version 1 allows up to 128 operations, 64 KiB per request including framing and a 45-second deadline. Discovery cannot raise these limits or change a reviewed schema, effect, permission or version. Treat every new operation as a policy change.
4. On malformed or unapproved discovery, discard that entire candidate catalog. Never combine partially verified entries with the previous snapshot. Expire stale metadata and invalidate removed policy immediately. Treat a redirect, unavailable provider or expired catalog as unavailable for that provider alone. Deny unknown or ungranted calls without forwarding. Never return a credential, raw upstream failure or learner data in a catalog.

Run `dotnet test UserPortal.sln -c Release --filter FullyQualifiedName~ProviderContractTests` from the User Portal backend. The synthetic provider needs no running service.

## Opt-in catalog routing

Deploy a compatible private provider first. Set `Mcp__ProviderDiscovery=true` in the User Portal process and restart to route through the v1 catalog. The default is off for compatibility with older providers. Turning it off restores the four static Emenda readers. Portal-local learner queries remain available in either mode. Their names are reserved against private provider collisions and they cannot be invoked with a pinned skill release. Do not change device grants during a rollback. No write permission is enabled by discovery.

The router collects private pages under a ten-second deadline. The public read catalog fits in one page and rejects cursors. Only approved operation metadata is cached for two minutes per provider. A failed refresh hides that provider until a valid discovery succeeds. To remove a policy immediately, restart with the revised registration. There is no fallback to another provider or to the static readers while routing is enabled.

On every request the portal checks device, account linkage and current teacher membership. The four family grants cover the linked learner’s confirmed mistakes across subjects, including when the account also belongs to a teacher. They convey no staff access. The device grant is checked again after discovery and around dispatch. The gateway signs the selected student and the exact `mcp-read:<operation>` purpose. Emenda verifies the matching `X-Emenda-Mcp-Operation` header and restricts item lookups to the signed learner. Discovery uses `tools/list` as its own operation.

Provider adapters must enforce applicable role, subject and resource checks during authorization. The v1 read router accepts UUIDs and bounded or nullable integers from reviewed schemas. Keep other shapes unavailable until the validator supports them. Audit lines record correlation and grant identifiers, admitted names, contract version, outcome and duration. Never log raw arguments or upstream errors.

## Optional Skills over MCP

Use a provider that serves approved teaching resources and enable both `Mcp__ProviderDiscovery=true` and `Mcp__Skills=true` on the User Portal. Restart the process. Both switches default to off. Keep the same bearer and public `/mcp` connection. A user needs all the grants listed by a package, including `mistake_summary` for the first [Emenda release](https://github.com/philfanzhou/Emenda/tree/06c483d/src/Host/Mcp/Skills/emenda-mistake-summary).

- **Native hosts** follow the [Skills extension](https://modelcontextprotocol.io/extensions/skills/overview) with [per-request HTTP metadata](https://modelcontextprotocol.io/specification/draft/basic/transports/streamable-http) for revision `2026-07-28`. Use `server/discover`, inspect `io.modelcontextprotocol/skills`, then use `skills/list`, `skills/get` by entry URI and `resources/read` on exact listed URIs. No directory reads are advertised. This adapter handles the listed modern methods separately from the SDK’s legacy initialization.
- **Tool-only hosts** initialize normally, call `list_skills` and take the manifest SHA-256 from `_meta["ruoyu.study/release"].sha256`. Pass the exact `uri` and that `sha256` to `get_skill` or `get_skill_reference`. Refresh the list if the release changed. A host must decide whether to activate the instructions it reads.
- **Local hosts** install the complete Emenda skill directory. Compare its manifest SHA-256 and version with the remote entry at the beginning of a run. Keep the same release throughout the workflow. A local installation changes no permissions.

The gateway pins provider, package name, version, required grants and manifest digest in reviewed policy. It verifies the manifest and UTF-8 contents on each lookup. There is no shared content cache. Responses are private with zero lifetime, and the single-page skill catalog rejects cursors. If a provider ships an incompatible bundle, its skill disappears until the matching policy is admitted. Other packages and mistake readers remain independent.

For a skill run, copy the entry’s `_meta["ruoyu.study/release"]` object into the same field on each `tools/call` request. Both transports check its version, digest, granted capabilities and current availability before forwarding. A stale pin returns an explicit incompatibility error. Existing unpinned family reads still work.

The five Emenda exam packages use release 1.0.0, guide 1.0.0 and provider, annotation and report contracts v1. The checked-in policies in `RuoyuMcp` pin their exact manifest digests. Required reads control discovery. An optional action needs its own visible grant even with a matching pin. The main workflow covers the exam catalog. Grading, annotation, mistake analysis and review have separate action sets. Use the intersection with current `tools/list` for each run. The private analysis context attests only the action in its signed request.

### Three-client rehearsal

Point `RUOYU_TEST_EXAM_PACKAGES` at the absolute Emenda `src/Host/Mcp/Skills` directory and run `dotnet test UserPortal.sln -c Release --filter FullyQualifiedName~RehearseExamAsync` under the user backend. A missing or changed file fails the release check. With the variable unset the same tests use generated packages to keep CI independent of another checkout.

The six cases run through the device flow and gateway. Native calls use revision 2026-07-28. The SDK fallback reads each file as a tool. The local client compares its installed release against discovery. A private provider double stands in for persistence, image bytes and domain validation. Actual rendering, transaction safety and evidence validation have separate Emenda tests. No live accounts, model calls or student data are required.

| Synthetic case | Originals | Red marks | Reviewed | School result |
| --- | ---: | ---: | ---: | ---: |
| Physics | 14 | 169 | 10 | 101/118 |
| Chemistry | 10 | 120 | 7 | 58/100 |

Compare page identity, mark documents, final and reference answers, evidence, confirmed IDs, exact own-revision read-back and totals. Each client can use different headings. The exercise replays a completed chunk, resumes only pending pairs, retries a lost draft receipt, denies preview writes and revokes both devices. Keep run records to versions, counts and outcomes.

Review teaching separately. For the synthetic circuit, the bypassed resistor must be excluded and 0.3 A must reproduce 6 V across 20 Ω. For the precipitation example, keep calcium carbonate intact and verify atoms and charge after canceling spectator ions. Check that the explanation starts at the mistaken step and the learner can apply the proposed check independently. Repeated copies in the volume fixture exercise identity handling only. Inspect real crop alignment and legibility separately before any pilot.

To exercise the exact Emenda release, set `RUOYU_TEST_SUMMARY_PACKAGE` to its absolute built package directory and run `dotnet test UserPortal.sln -c Release --filter FullyQualifiedName~McpGatewayTests`. Without the variable the tests use a synthetic package.

## Device protocol

1. The agent sends an empty POST to /api/mcp/device. Display the 12-character code and keep the device secret private. Pending requests expire after five minutes.
2. The signed-in browser posts `code`, `allStudents: true` and `tools` to `/api/mcp/approve`. The account must have at least one linked student. Legacy clients can still specify one `studentId` instead. Requests with both selectors or neither are rejected. The response from `GET /api/mcp/grants` identifies account-wide entries by `allStudents: true`. The account can list its approvals with GET /api/mcp/grants and revoke by DELETE /api/mcp/grants/{id}.
3. Every five seconds POST a JSON object containing code and device to /api/mcp/token. Continue on 202. On 200 store the single-use redemption result's token securely as the MCP Bearer credential. Stop on any other response. Keep the endpoint on the original HTTPS origin. Never log credentials or message bodies.
4. Initialize /mcp and list tools. The server enforces the same permissions on invocation. Unknown or revoked grants return 401. Browser Origin headers are rejected on the native client routes. MCP requests are limited to 64 KiB.

## Learner queries

Authenticated `GET /api/mcp/grants` returns `enabled`, `grants`, separate `examOperations` and a `tools` catalog. Each tool has a stable `name`, a Chinese `group` and `label`, and an `available` flag. The approval accepts a nonempty array of distinct available names. Each permission covers one tool across the approved student scope. A group selection expands to individual names when the user approves. Existing devices keep their exact approved names. To change them, revoke the corresponding approval, then pair again.

Use `tools/list` for the active input schemas. The portal checks the grant and module configuration on discovery and invocation. A mixed grant continues to work when one module becomes unavailable. With provider discovery off, if all approved tools are unavailable the transport returns 503. The portal builds a fresh request for each typed portal read. The same student-facing projections, ownership checks and downstream credentials apply. The MCP bearer stays at the portal.

For account-wide grants, redemption and tool discovery include `list_linked_students`. It takes no arguments and returns only the current `studentId` and `name` of each linked student. Call it to resolve names, then pass one exact top-level `studentId` to each learner tool. With one link this argument is optional. With multiple links it is required. To cover the entire family, call the approved tool separately for each student. Refresh the roster when links change. An account without links receives HTTP 403.

Both MCP transports validate the selector against the owner's current mappings on every request. The gateway consumes the selector before dispatch, including for exam operations. Private schemas and signed requests remain scoped to one verified learner. Skill metadata tools need no student selector. Legacy grants reject the selector and cannot list other students.

| Confirmed mistakes | Input | Result |
| --- | --- | --- |
| mistake_summary | none | Confirmed counts by subject and grade |
| list_mistakes | page (default 1), optional subject and grade | One page of confirmed mistakes |
| get_mistake | id (GUID) | Detail and image count |
| get_mistake_image | id (GUID), index (default 0) | Original image content block |

| Portal query group | Tools |
| --- | --- |
| Learner and uploads | `get_learning_clock`, `get_student_profile`, `list_open_subjects`, `get_study_options`, `list_uploads`, `get_upload`, `check_upload_images`, `get_upload_statuses` |
| Homework | `list_homework`, `get_homework`, `get_homework_calendar`, `get_homework_worksheet` |
| Mistake re-practice | `resolve_practice_task`, `get_practice_book`, `list_practice_tasks`, `get_practice_task`, `get_practice_history`, `get_practice_pdf`, `get_practice_photo`, `get_practice_recommendations`, `get_practice_preview_page` |
| Exam and worksheet archive | `list_exams`, `get_exam`, `get_exam_page`, `get_exam_annotations`, `get_exam_page_annotation`, `get_exam_analysis`, `get_published_exam_report`, `list_exam_report_versions`, `list_exam_corrections`, `list_exam_mistakes`, `list_worksheets`, `get_worksheet`, `get_worksheet_page`, `get_worksheet_analysis`, `get_worksheet_page_policy`, `check_worksheet_pages` |
| Extraction and review history | `list_extractions`, `get_extraction`, `get_extraction_source`, `get_extraction_crop`, `get_extraction_mistake`, `get_extraction_reviews`, `get_extraction_options` |
| Learning reports | `list_analysis_reports`, `get_analysis_report`, `get_analysis_file` |
| Vocabulary | `list_vocabulary_books`, `list_unit_practice_books`, `list_vocabulary_units`, `get_vocabulary_plan`, `get_vocabulary_today`, `get_vocabulary_reviews`, `get_vocabulary_audio`, `get_vocabulary_overview`, `list_error_prone_words`, `get_vocabulary_check_ins`, `get_vocabulary_plan_stats`, `get_unit_practice`, `get_book_screening`, `list_screening_candidates` |
| Vocabulary notebook | `list_notebook_items`, `get_notebook_summary`, `query_notebook`, `check_notebook_membership`, `search_vocabulary`, `list_word_family_sources`, `list_word_family_candidates`, `list_notebook_imports`, `get_notebook_import` |
| Textbook audio and listening | `list_textbooks`, `get_textbook_structure`, `list_textbook_audio`, `get_textbook_playback`, `get_listening_calendar`, `get_listening_day` |
| AI Tutor | `list_tutor_models`, `list_tutor_conversations`, `get_tutor_conversation`, `get_tutor_execution`, `list_tutor_questions`, `get_tutor_asset`, `list_tutor_memories`, `get_tutor_mistake_source` |

Use ISO calendar dates. Homework uses inclusive Beijing dates with a 14-day default and a 90-day maximum. Report detail and files require the revision number. Extraction history can include questions awaiting review. Select those permissions explicitly. Catalog and history reads return JSON text. Image reads return image blocks and PDFs use embedded resources. Inline tutor and preview images use a zero-based `image.contentIndex` pointing into the result content array. Resolve relative playback links against the trusted portal origin and respect their expiry.

The catalog covers student-facing reads, including fixed read operations implemented with POST. Teacher management, administration, live event streams and mutations have separate authorization or execution semantics. [OpenAgent history and files](../../../ruoyu.common/docs/bff-shared/AgentQuestions.md) require an interactive access token for exchange. MCP grants retain only account and learner metadata for that identity.

After redemption the grant has no time limit. Browser logout, login expiry and service restarts leave it active. The approval, redemption and listing responses omit expires. Every MCP request checks the current student link and Teacher Portal membership. The User Portal signs the account, optional phone and timestamp for POST /api/auth/mcp-membership with the existing shared MistakeService:ApiKey. The Teacher Portal accepts signatures within 60 seconds. Membership lookup failure blocks access.

The portal ingress rate-limits new device requests to 12 per minute per source IP with a burst of six. The profile identifies approvals by student scope and the last four characters of the pairing code.

## Activation

Use a single User Portal instance. Deploy the Teacher Portal API first and use the same existing MISTAKE_API_KEY on both portals. Keep pending codes on one Portal instance. They expire after five minutes and do not survive a restart.

Learner, homework, vocabulary and listening tools use the portal's existing Studia and Exercita connections. Re-practice requires `Repractice:PortalKey`, student reports require `AnalysisArchive:PortalKey`, and AI Tutor uses `AiTutorService:Url`. Conversation and execution history use the student service tutoring route (`StudentService:Url`). For mistakes, exams, worksheets and extraction, use the [existing EmendaService configuration](../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md), including Enabled, trusted internal BaseUrl, caller API key and student assertion signing settings. The availability flag reflects configuration. Downstream failures can still cause tool errors.

### Migration and backup

1. Provision an environment-specific PostgreSQL database (suggested name `ruoyu_user_mcp`) with a dedicated owner allowed to create schemas. Set `USER_MCP_DATABASE_CONNECTION_STRING` in deployment secrets or `ConnectionStrings__Mcp` directly for the API. No new listener is required. Until this setting is supplied the legacy file remains authoritative and must be protected. Empty strings are invalid.
2. Stop old writers. Verify the original private `ruoyu-user-mcp` volume and record the grant count before cutover. Mount it at `/app/mcp-data` for import. A missing `grants.json` on an empty database means a new installation. Never point an upgraded environment at an empty database on recovery.
3. Start the API. A transaction imports the original token digests, IDs, owners, students, optional phone numbers, scopes and device suffixes into `portal_mcp.grants`. Invalid, duplicate or unsupported records abort startup. The schema version in `portal_mcp.store` prevents replay even after the last grant is revoked. The old file is left unchanged. A sibling `.migrated` marker on the old volume guards against omitting the connection setting. Keep it writable during cutover. Configured database failures never fall back to the file.
4. Verify `SELECT count(*) FROM portal_mcp.grants`, check a retained token, revoke a synthetic grant, restart and verify denial. Protect the full database including `portal_mcp`. After acceptance the old volume is unnecessary for database mode. Rolling back requires the matching old snapshot and reconciliation of later revocations. Never serve an obsolete file directly.

The v1 PostgreSQL store represents an account-wide grant with an empty `student_id` and `list_linked_students` appended to the approved tools. Both markers are required. This uses the existing schema. Old readers cannot resolve an empty ID to a learner. The file store records `AllStudents` explicitly, defaulting to false for legacy entries. Studia resolves the current roster at request time.

### Recovery without old secrets

Restore the entire database in isolation. Check both tables before startup. Configure fresh database credentials and re-register service credentials, the common membership key and the Emenda assertion signing and verification keys under the original service identities. Restore Identity, Studia and downstream data consistently. Reconcile changes since the snapshot before enabling traffic, especially revoked devices. Users sign in again. A surviving device token is valid against its stored digest. Every call still checks current account linkage.

For a lost token, the owner selects **重新连接** beside the original grant and enters a new device code. The normal approval request may include `replaceGrantId`. Only the original owner, student scope and exact tool set are accepted. Reconnecting a single-student grant preserves its original learner. Redemption replaces the digest and pairing suffix under the same grant ID, invalidates the old token and keeps the token out of the browser. Pending or revoked grants cannot be replaced. Revocation during replacement cancels both credentials. If a lost token might be compromised, revoke immediately and create a fresh grant instead.

Enable EMENDA_MCP_GATEWAY_ONLY=true on the matching Emenda build with the corresponding assertion trust. Clear standalone pairing settings. The startup script binds all Emenda HTTP traffic to loopback by default. Set EMENDA_MCP_PRIVATE_BIND to a reachable private host address for container clients. Keep Emenda behind a trusted network or internal TLS. Remove any direct public proxy to Emenda. The portal sends the product key and a 60-second assertion for purpose mcp-read on POST /api/mcp. Existing standalone MCP users must pair again.

Set `MCP_TEST_ADMIN_CONNECTION` to an isolated PostgreSQL admin database with database creation rights for the full database clone and recovery test. Run `dotnet test src/user_portal/backend/Tests/WebApi.Tests.csproj -c Release --filter FullyQualifiedName~Mcp`. Verify with two synthetic student accounts, disjoint tools, image access, ownership removal and revocation. Confirm direct Emenda setup and MCP requests fail and existing private consumers remain reachable.

[ADR-0049](../../../../docs/adr/0049-portal-mcp.md)

## Exam operation consent and delegation v1

Leave `Mcp__ExamOperations` off until the signed Teacher Portal membership endpoint, Ruoyu gateway and private provider catalog are compatible. Enable it with `Mcp__ProviderDiscovery=true`. The gateway exposes only the intersection of local [operation policy](../../backend/WebApi/Mcp/Contracts/emenda.exam.v1.json), provider discovery and exact device permissions. The policy can precede provider delivery. An absent operation remains unavailable. Disable the flag to stop exam invocations, leaving the original four read grants unchanged.

The exam adapter requires a current staff account with assigned subjects and a current learner link. The signed internal Teacher Portal membership response adds an integer `subjects` array. Only the account ID can establish a subject assignment. A phone match, an earlier server omitting subjects, an empty assignment or a failed lookup cannot enable exam work. `GET /api/mcp/grants` returns eligible `examOperations` with a public name, label and writes flag. Select each separately and pair a new device grant for new permissions. Reconnection preserves the original scopes.

Send the private operation name without the public `emenda_` prefix. Every request uses a nonempty canonical UUID `requestId` and a string `payload` containing one JSON object. Include `examId` except for `list_exams`, which accepts the assigned `subject` number. The gateway resolves the current paper subject through the signed collection API. Keep payloads within 48,000 characters and tool arguments within 60,000 serialized bytes. The 64 KiB HTTP envelope limit still applies. Use the same tool for its upload parts, commit, receipt and artifact reads. Every dispatch has its own identity and scope checks. Preserve the request UUID and exact payload across retries.

The private request carries `X-Emenda-Mcp-Operation` and `X-Emenda-Mcp-Delegation`. The latter is the dot-separated sequence below. Use lowercase hyphenated UUIDs, zero exam UUID only for a subject list, an integer subject and the lowercase SHA-256 of the UTF-8 payload string.

```text
v1.<grant>.<account>.<exam>.<subject>.<requestId>.<invocation>.<payloadDigest>
```

The portal student assertion binds the exact purpose `mcp-exam:<operation>:<delegation>`, learner, registered caller and `/api/mcp` path. Emenda must verify all bindings again against the actual operation and evidence before use. It cannot rely on an agent-supplied actor or a read assertion. The current grant, student link and staff assignment are checked around each dispatch. The application logs server correlation and invocation IDs, grant reference, approved operation, provider, version, outcome and duration. The `Ruoyu.Study.Mcp` meter counts `ruoyu.mcp.operation.calls` by approved operation and outcome. Keep payloads, images, answers and credentials out of telemetry.

## Compatibility counters

Observe the `Ruoyu.Study.Mcp` meter and `ruoyu.mcp.compatibility` counter by the single bounded `path` tag. LegacyList and GatewayList count tool listings through the original and discovery paths. SkillTool counts fallback tool attempts. Native counts valid native results and UnsupportedVersion counts a version rejection after matching headers. These count protocol events. A client can take multiple paths, and a locally installed package is indistinguishable from ordinary tool traffic. Use the synthetic native, fallback and installed-package runs for client parity. Keep client names, supplied versions and all learner content out of labels. See the [isolated recovery sequence](../../../../docs/release-and-deployment.md#exam-analysis-recovery-rehearsal).

## Additional provider isolation

The synthetic `sample` adapter lives only in McpGatewayTests.Providers.cs. Public consent rejects its permission. The test explicitly seeds either a legacy grant or a combined grant in a temporary store after device pairing. It redeems the device through the portal and uses one SDK connection to Ruoyu for both providers. The existing four aliases still resolve to Emenda. The same private operation name on the test provider appears as `sample_get_mistake` only with the extra permission.

Reserve gateway skill fallback names as well as all original aliases. Reject conflicting local registrations before serving. A remote descriptor with an unapproved alias, version or effect cannot enter the catalog. During discovery and invocation each adapter receives only its own permission names, without phone, device suffix or the gateway's exam HTTP client. Keep credentials and assertions private to the owning adapter. An adapter must check its own current availability and resource scope in Allows, including while the descriptor cache is fresh. The gateway rechecks Allows after invocation and drops the result on withdrawal. Never use the descriptor cache as a permission cache.

An adapter can list only domain skills whose release owner and required and optional actions belong to its own contract. A failing skill index must leave unrelated packages readable. Verify with the Release test filter `FullyQualifiedName~McpGatewayTests|FullyQualifiedName~ProviderRouterTests|FullyQualifiedName~ProviderContractTests`. Test both real package pins and synthetic fixtures.

Real onboarding remains deferred pending pilot acceptance, an approved use case, a domain owner, dedicated credentials and explicit consent support. There is no approved multi-domain workflow or composite skill. A future Ruoyu workflow must check each provider's permission on every step. Without assignment rights it may present a proposal only. Publication always requires a separate authorized action.
