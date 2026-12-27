# Release and Deployment Policy

This is the operational contract for Ruoyu.Study and the companion services deployed with it: Studia, SignaCore, StructaDoc, Lexarbor, Doctheca, Emenda, Exercita and AI Tutor. Teacher question-bank worksheets also require Quaestura and a private SeaweedFS S3 bucket. Product repositories retain ownership of their build pipelines, data and migrations. The platform owns the tested combination and deployment record.

## Release boundaries

- A release publishes a versioned artifact. A deployment changes a named environment. A commit, merge, image push or successful CI run is not deployment authorization or business acceptance.
- Before an external write, establish the authorized repositories, operation and destination. Before deployment, also establish the target host/environment, service scope and permitted interruption. Existing authorization for that same scope remains valid; do not request it again for routine steps.
- Test deployment does not authorize production deployment, credential rotation, application registration changes, database migration, data deletion or real-user writes outside the agreed scope.
- Keep independent repository versions. Do not invent a shared version or force every repository to release for one service change. Verify the actual source/base branches and exact candidate commits; the agreed Gitee delivery branch below takes precedence over historical branch examples.

## Test environment destination

The maintainer-designated test server is **`zhf@192.168.1.8`** (SSH user `zhf`, host `192.168.1.8`). This destination replaces the previous `192.168.31.5` address and is the default for the shared test release and handoff workflow below, not a production target.

This identifies the server only. Its SSH reachability, operating system, repository/deployment paths, service ports, running versions and account permissions must be read back before relying on them. Do not infer those values from older environment examples. In particular, references to `192.168.55.10` or `/mnt/data1/Ruoyu.Study` in older runbooks are not verified facts about this server. Credentials remain outside repository documentation.

### Ruoyu.Study image tags on 192.168.55.10

For Ruoyu.Study images deployed to `192.168.55.10`, use the release date in `Asia/Shanghai` followed immediately by a lowercase letter. Tag the first release of the day `YYYYMMDDa`, the second `YYYYMMDDb`, the third `YYYYMMDDc`, and continue alphabetically for later releases that day. Start again at `a` on the next release date. Studia images use their own semantic versions.

Pin the tagged image in the service startup script. In the deployment record, pair the exact image reference with the full Gitee `master` commit SHA used to build it and the image ID verified on the running container.

### Portal API runtime

Keep both API Dockerfiles on the same ASP.NET Core patch, Ubuntu release and OCI index digest. A cached `aspnet:10.0` may resolve to an earlier patch. Run `python3 tests/deployment/test-portal-api-runtime.py` after updating the pins. Before promotion, compare `dotnet --list-runtimes` in each candidate with the running API, including builds that override `ASPNET_IMAGE`. Stop on an unexpected downgrade and record the resolved digest and runtime versions.

### Portal web runtime

Keep both frontend Dockerfiles on the same Nginx version, Alpine release and OCI index digest. Use that exact base when packaging existing portal assets offline. Run `python3 tests/deployment/test-console-nginx.py` and `python3 tests/deployment/test-console-nginx-runtime.py -v` with Docker before promotion. Compare `nginx -v` in each candidate with the running portal before cutover. Stop on an unexpected downgrade. Record the base digest and observed versions together with the portal source and image IDs.

## Agreed test release and handoff workflow

- **GitHub: publish RC versions for testing.** Use a new `vX.Y.Z-rc.N` tag for each changed candidate and the owning repository's image publication pipeline. Do not publish a stable release solely to deliver a test build. Never reuse an RC tag for different code or advance `latest` with an RC.
- **Gitee: deliver to `master`.** For repositories delivered through Gitee, integrate the reviewed changes into `master` through the repository's normal review/merge process. A personal branch or an open merge request is not completed delivery. This does not rename GitHub branches or authorize a force push. Record the delivered Gitee commit and, when relevant, its correspondence to the GitHub RC source; different repositories need not have identical commit hashes.
- **Deploy the published RC image in the maintainer's test environment.** Wait for publication to finish, pull the registry artifact, and record its digest and source revision. Do not hand off a locally patched, uncommitted or otherwise unpublished image as the tested version. If a running instance contains a fix absent from the registry image, publish a new RC and replace that instance before claiming the environments match.
- **Keep one running instance per service in each shared test environment.** Update the designated instance in place; do not keep a second `biztest`, debug or alternate-port copy running beside it. Retain previous artifacts and necessary data for recovery, not a second active service. Before consolidating existing instances, identify their endpoints, consumers and data ownership; this rule does not authorize deleting databases or volumes.
- **Test interruption is acceptable.** The agreed shared test workflow permits replacing the existing instance even when that interrupts service. It does not require a parallel instance to preserve availability. This allowance does not extend to production, unrelated services or destructive data operations.
- **Make the other maintainer's deployment reproducible.** Hand over the exact published image reference and digest used by the running test instance, its RC tag/source commit, required configuration names and migration notes, plus actual verification results. Both environments use the same artifact; matching a version label alone is insufficient. Fixes found during acceptance require a new RC and a refreshed handoff.

For each delivered service, include this mapping in the deployment record:

| Service / test instance and endpoint | GitHub RC tag and source commit | Published image reference and digest / architecture | Running image identity | Gitee `master` delivery commit, if applicable | Verification result |
|---|---|---|---|---|---|

Read back the running image and compare it with the registry artifact. For multi-platform images, record the index digest and selected platform digest where applicable; do not compare a Docker image/config ID directly to a registry manifest digest. Do not mark the mapping complete while any running instance cannot be traced to the published artifact.

The intended GitHub path is RC tag → verified pipeline → published image. Verify the trigger in the owning repository: Emenda and Lexarbor currently publish from version-tag pushes, while AI Tutor's checked-in workflow uses `release.published` or manual dispatch, so pushing its tag alone does not publish an image. Its current `latest` rule also lacks an RC exclusion. Correct those workflow gaps before using AI Tutor for this RC delivery path; this document does not claim they are already fixed.

## Candidate and artifact requirements

1. Prepare a committed, reviewed candidate with the repository's required checks passing. Preserve unrelated local work. Failed or unavailable checks remain explicit blockers for the affected release; do not disable them to publish.
2. Publish a new version from that candidate using the owning repository's pipeline. Never overwrite or move a released version tag. Prereleases must not advance stable aliases such as `latest`.
3. For deployment, resolve every selected image to its registry digest and record the source commit, version and target architecture. For a non-container package, record the artifact checksum. Floating tags (`latest`, `main`, `dev`) and uncommitted server builds are not accepted deployment identities.
4. Test the exact artifact combination, then promote those same digests/checksums. Do not rebuild from the same source and call it the tested artifact. Configuration changes require their own recorded revision and verification.
5. Do not assume a tag name from a Git version: owning pipelines may remove the `v` prefix. Inspect the actual registry artifact. Image publication alone does not prove runtime compatibility.

Local development experiments may use existing build scripts. Shared test deployment and handoff must use published RC artifacts under the agreed workflow above; a local rebuild is not a substitute.

## Deployment record

Keep one record per deployment in the approved change/release record, with no secret values. It must contain:

| Field | Required evidence |
|---|---|
| Destination and scope | Environment, host, services, authorized operation, operator, interruption window |
| Candidate | Repository, full commit, version, image digest or package checksum, architecture |
| Compatibility | Selected provider/consumer versions, enabled capabilities, contract checks |
| Configuration | Configuration revision, secret references, feature flags, exact public/private origins and OIDC callbacks |
| Data | Schema before/after, migration owner, backup reference, restoration evidence when data changes |
| Verification | Check commands/results, required smoke/business flows, explicit unavailable checks |
| Recovery | Previous artifact/config identities, schema compatibility, rollback or restore procedure |
| Outcome | Actual running identities, readiness and business results, remaining failures |

Do not populate unknown versions, hosts or acceptance results with guesses. A missing required value blocks the dependent step only.

## Deployment sequence

1. Read back the target environment and currently running versions. Confirm database, storage, configuration and persistent key locations. Prepare backups and restoration steps for the affected data before any migration.
2. Fetch and inspect all selected artifacts, validate required configuration and dependency connectivity before stopping services. A missing artifact or credential must fail before disruption.
3. Update only the affected services and necessary dependents. Keep the old artifacts and configuration available. Do not use a whole-stack stop/rebuild for a normal release.
4. Follow the dependency order below, waiting for readiness and the relevant contract check after each step. A failed required dependency stops its downstream rollout. Optional capability failures must be recorded and the capability kept disabled; they cannot silently produce a successful acceptance result.
5. Enable consumer features only after provider verification. Validate the affected user journey and read back running identities after deployment. Process/container startup is not acceptance.

| Change | Ordering and acceptance boundary |
|---|---|
| Authentication | SignaCore and exact registered clients/callbacks before dependent Portal authentication; verify sign-in, sign-out and administrator isolation |
| Question-bank homework worksheets | Provision a private SeaweedFS bucket. Deploy Quaestura with the worksheet reader key and Exercita with storage credentials, renderer and allowed image origins. Configure the matching key and catalog URL on Teacher Portal, then release both portal APIs and frontends. Verify that the preview and the student's authorized download are byte-identical and a different student cannot download. Roll back portal entry points before removing service support. Retain published objects and metadata. |
| Worksheet extraction | StructaDoc and AI Tutor analysis endpoint before Emenda, then Portal BFF and frontend; verify an authorized fixture through extraction, review and student visibility |
| AI tutoring | AI Tutor before User Portal; verify trusted student ownership, streaming, saved history and recovery |
| Vocabulary | Compatible Lexarbor database/image/authentication before Student; verify lookup and the changed learning flow |
| Textbook audio | StructaDoc when parsing changes, then Doctheca before Student and Portal; verify playback and student authorization |
| Homework | Deploy the signed Exercita image against its existing database. Verify the root response and a read through each Portal network before accepting the change. |
| Studia | Deploy the pinned Studia release with the existing Student database, OSS and service keys. Check `/health` and a learner read through each Portal. |
| Platform services | Changed shared contracts before dependent BFFs, then frontend assets |

Apply only rows affected by the change. Deploy compatible additive contracts first; remove old contracts only after consumers have migrated. When backward compatibility is impossible, record the coordinated interruption and rollback combination in advance.

## Persistent data, security and rollback

- Data migrations belong to the service owning the database. Use its migration procedure; do not create a replacement empty database or reset storage to make readiness pass.
- Lexarbor PostgreSQL data and its persistent root keys are a recovery pair. Older SQLite installations must follow the owning product's supported migration before PostgreSQL-only versions are deployed.
- Preserve SignaCore configuration/signing material, Portal session keys, AI Tutor state/checkpoints, and affected object-storage contents. Retain old image digests until the recovery window closes.
- Keep AI Tutor private/source-restricted and block Doctheca `/internal/v1` at public ingress. Production uses HTTPS and exact OIDC callbacks. Do not weaken authentication, network isolation or certificate verification to pass a deployment check.
- Before rollback, check whether the previous application can read the current schema and configuration. If it cannot, stop affected writes and use the approved restore/forward-fix procedure; swapping the image alone is not a rollback.
- Stop downstream rollout on failed readiness, authentication/ownership regressions, persistence failures or failed required business checks. Report the failing service, current state and recovery result; never report partial rollout as complete.

## Exam scoring and PDF acceptance

Promote Emenda schema 44 and extraction v27 before the Portal APIs and frontends for section scoring. Check an overall-only paper, an incomplete split, zero and fractional marks, stale update rejection, and teacher subject enforcement. Verify the two browser tests in tests/frontend for exam archives against built portals. Open a downloaded PDF and check page order, marks and scores. Compare the original page hashes before and after export. Keep exports private and out of source control.

## Manually reviewed exam images

Keep the ordered page receipts and original bytes from the signed [exam archive](../src/user_portal/docs/modules/ExamArchive.md). Use the teacher portal's **在线批改** or its authorized [page annotation endpoint](../src/ruoyu.common/docs/bff-shared/MistakeReviewBff.md#teacher-exam-archive) for all grading marks. Read the current document and edit token before saving. Reload on conflict. Never flatten marks onto the paper, upload a graded replacement or change the archive page list during grading. Use original coordinates for every question crop.

For an authorized offline import targeting Emenda schema 43–44 and extraction v26–v27, use [the offline image checks](../script/ops/emenda_exam_images.py) before writing any files or rows. Recheck the generators against the deployed Emenda revision on upgrade. The helper supports one composed PNG per question with regions stacked in reading order.

1. Capture the ordered page IDs and digests before grading. Verify page IDs and paths with `exam_page`. Use `question_image` for the picture handle and `picture_target` for its storage target. Preserve source IDs across page and region records.
2. Pass the original ID and digest pairs as `archived_pages` to `validate_review` alongside the final sources, questions, item records and staged crops. Include the retained-file manifest used for full-size images. Recheck the original page list under the archive lock. Stop on any mismatch. Keep student records and image bytes out of this repository.
3. After publication, read the exam analysis and the bound job through the authorized service. Match item IDs, pending states and counts. Read each original page and each item's thumbnail, detail, fullscreen and original links. Compare original byte counts and SHA-256 digests with the staged files. A successful object read alone leaves service ownership and path checks untested. Do not confirm or remove questions as a smoke test.

Run `python3 tests/contracts/test_emenda_exam_images.py` for synthetic regression coverage. These checks only cover writers using the helper. They do not intercept arbitrary SQL.

## Existing tooling and enforcement limits

`docs/deploy-test/scripts/rebuild-and-test.sh --environment test` is a **test-only full rebuild**. The environment argument is required before any Docker/configuration/database action; `production`, missing values and unknown arguments are rejected. It is an operator declaration, not host attestation: verify the actual target independently.

The script stops the business stack before building, uses some floating image defaults, can change application registrations, and retains warning-only paths for some dependencies. It neither runs E2E nor provides atomic rollback. It must not be used as a production release entry or as evidence that a candidate passed acceptance. The lower-level build/start scripts are not production approval gates either.

The repository does not currently provide a platform-wide automated production promotion controller. Production execution must follow the recorded artifacts and procedures above; this policy does not claim that every rule is enforced by CI or Docker. Existing product publication triggers remain owned by each repository. Any workflow that can publish a prerelease to a stable alias must be corrected before that release is published.

See the [test deployment guide](deploy-test/DEPLOY-AND-TEST.md) and [deployment boundary tests](../tests/deployment/README.md).

## Managed portal sessions

Optional for same-origin HTTPS portals. Defaults to disabled. Back up the databases, launch configuration, edge routes and prior images. Apply [schema.sql](../src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/Sessions/schema.sql) once. Both portal APIs need the same PostgreSQL store with schema usage and table DML only. Supply the same ConnectionStrings__PortalSession and PortalSession__Key (32 random bytes in Base64) from protected storage. Set PortalSession__Enabled=true in both APIs. Existing identity issuer, app credentials and context settings are reused. Keep the key stable across replicas and restarts. Never log cookies, bearer tokens, connection strings or request bodies.

Preserve Origin, Sec-Fetch-Site, X-Portal-Session and Set-Cookie. Forward __Host-ruoyu-session only to each portal's password-login, sms-login, refresh, sso, session/logout and agent-questions selection/forget endpoints. Strip it before forwarding to other services including Chat. Keep the existing browser handoff and context cookies separate. Deploy APIs before web bundles. Previously signed-in clients retain their legacy flow until a new login.

For a database with the original absolute_until column, run [upgrade-issuer-lifetime.sql](../src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/Sessions/upgrade-issuer-lifetime.sql) as the schema owner before either API upgrade. It queues already expired grants for revocation, preserves live sessions and keeps a compatibility column with an infinite default for old binaries. Repeat after both APIs are upgraded to cover concurrent sign-ins from old binaries. Fresh installations use schema.sql alone. Before rolling back to binaries that require the old column, fence and drain managed grants, add the column if absent and restore the previous schema and APIs. Rolled-back users must sign in again.

Verify rotation after the former seven-day boundary, rejection of expired or revoked issuer credentials, a login without a browser refresh token, one rotation for concurrent portal and Chat requests, closed-tab use, multi-portal switching, logout during renewal and a drained revocation queue. On rollback fence active grants and drain revocations before reverting the portals and cookie rules. Managed clients must sign in again. Preserve the schema and encryption key until all grants and pending revocations have expired.

## Exam analysis recovery rehearsal

This is an isolated source-level rehearsal. It creates no RC, authorizes no host changes and performs no production import. For a later rollout complete the deployment record above including actual digests, running identities, origins, source and recovery object inventories and restore location. Obtain a separate cohort decision.

1. Compare candidates with the [offline check](../tests/deployment/README.md#offline-exam-provider-compatibility). Require four legacy permissions, 22 exam permissions, six pinned manifests and 15 package files. Retain the previous configuration and compatible readers. Take a consistent private database and object backup before any migration. Include report history, receipts, original and correction assets, locations and keys. Verify an independent restore by digest and through the owning reader. Protect temporary PDF artifacts in backups too.
2. Emenda owns schema 44 through 49. Exercise the additive upgrade first. Run its PostgreSQL 15 backup and restore job and exam operation suite in the isolated CI database. Check the saved Markdown digest, publication receipt, confirmed item, ordered page identities and restored original hash. Render with the required fonts and parse the output. Keep the provider private, set `Emenda:Mcp:GatewayOnly=true`, deny public ingress to the private API, and use the signed product route only. Verify unsigned requests and the standalone setup and transport routes are unavailable. Keep historical import off.
3. Install the [provider restrictions](https://github.com/philfanzhou/Emenda/blob/main/docs/Integration/ExamAnalysisProvider.md#isolated-pilot-and-rollback) with all switches false and a synthetic allowlist. Keep report editors, delegated operations and exports off. Verify signed legacy reads, then gateway and both BFFs, then built portal assets. Initially leave `Mcp:ProviderDiscovery`, `Mcp:Skills`, `Mcp:ExamOperations` and both portals' `EmendaService:ExamExportsEnabled` off. Exercise the original gallery and standard browser PDF.
4. Check the staff subject response, product caller, signed reader and editor identities before enabling discovery and pinned skills. Grant only the intended tools to a test device. Enable the matching delegated provider and gateway flags. Turn on Prepare, Draft, Review and Publish separately under `Emenda:ExamPilot` for the allowlisted learner. Verify that each adjacent action stays denied until separately enabled. Restrict reviewer grants by actor and subject. Check renderer readiness before enabling Export, `Emenda:ExamExports:Enabled` and finally the portal export flags. Test a published transfer and deny another binding and a removed learner. Draft preview has an additional teacher-only switch.
5. Monitor [protocol counts](../src/user_portal/docs/Integration/Mcp.md#compatibility-counters), gateway operation outcomes, provider denied and conflict counts, incomplete attempts, render failures and queued job totals. Only collect bounded aggregates. Stop on unexpected access, inconsistent snapshots, missing assets or failed required checks.
6. Inject a renderer failure. Verify zero available bytes for the failed job. Disable Export to stop new work and worker claims. A queued job can resume after re-enabling before expiry. Wait for expiry or reconcile it before reopening. Fence the affected writes with explicit false values, retaining the cohort section. Drain in-flight calls, reconcile authorized committed receipts with the original operation, binding, payload digest and request key. Never replay with a new key. If a grant must be revoked, revoke first and use owner-side reconciliation. Check history and confirmed counts before and after.
7. Disable the portal export flags, exam tools and skills, then discovery if needed. Recheck the original four permissions, legacy reader and standard PDF. Keep private ingress and standalone-route restrictions in place. Leave populated storage, immutable revisions and reviewed items intact. Restore only to an isolated target or under a separately approved recovery procedure.

### Rehearsal evidence

The platform baseline is `2f1b40b81c588e9c6fd32c39428200171429e94d` plus the gateway checks in this change. The [Emenda companion](https://github.com/philfanzhou/Emenda/pull/218) uses `c5472a0540bb7b7c1823bad9e7cc5b8f79eb78c7`. Record the merged platform identity by rerunning the offline check. Use a disposable checkout and the following validation sets.

- Emenda CI runs BackupRestorePostgresTests, ExamOperationPostgresTests, ExamReviewPostgresTests, ExamExportPostgresTests and GatewayOnlyRemovesStandaloneRoutesAndRejectsUnsignedCalls. The restore uses a separate copy of a synthetic original. Actual storage-provider recovery, public edge routing and deployed containers still require environment verification.
- Build both portal solutions in Release. The shared mistake client suite passed 268 checks. Three focused controller checks covered teacher scoping, correction filters and family visibility. The User Portal McpGatewayTests, ProviderRouterTests and ProviderContractTests selection with `RUOYU_TEST_EXAM_PACKAGES` pointing at Emenda's src/Host/Mcp/Skills passed 28 checks including the unsupported protocol counter and a live grant that retained its read alias after an upstream error and two flag changes.
- Repeat the [browser matrix](../tests/frontend/README.md#cross-repository-acceptance) with zero skips. The recorded 49 checks include fallback to standard export, cancellation, revoked downloads and byte comparison for both roles. These are synthetic accounts and simulated portal transports.
