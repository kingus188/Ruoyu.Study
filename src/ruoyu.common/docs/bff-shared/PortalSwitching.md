# Continuous account-bound Portal switching

**Target contract; not yet implemented or deployed.** [ADR-0020](../../../../docs/adr/0020-portal-root-session-switching.md) records the decision and alternatives. [IKP40P](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKP40P) owns production acceptance; [IKP4RM](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKP4RM) supplies this design prerequisite. Current behavior remains documented in [PortalAuthBff](./PortalAuthBff.md#同域-sso-契约same-origin-sso-contract) until compatible implementation replaces it.

This is the sole normative model for the proposed capability. It retains all existing Portal login forms, password/SMS policies, Shared audiences and ordinary access-token/Bearer API behavior. Student, Teacher and Assistant identify the three configured Portal destinations; “account” means a verified issuer and subject pair, not a student profile, phone, menu role or username. Existing [Teaching Staff](../../../../docs/contexts/teaching-staff/CONTEXT.md) membership and [Learner](../../../services/ruoyu.student/CONTEXT.md) account mapping remain their respective authorities.

## Event × output × result

| ID | Event/input | Output/persistence | Required result |
|---|---|---|---|
| R1 | Existing password/SMS form completes a direct grant, complete token/account validation and local Portal admission | New root with encrypted original refresh and a new current-Portal binding; set only that Portal's cookie; access/profile response without refresh | Failed, partial, exchanged or browser-imported credentials cannot create roots. Protect login establishment against cross-site account replacement. |
| R2 | Current user selects a configured destination | Verify source Bearer, its own Portal binding cookie, exact origin and CSRF proof; compare account and active generation; create pending handle with fixed target | Source identity is authoritative; reject missing/expired/mismatched bindings. Menu visibility is only a hint; target authority decides admission. |
| R3 | Browser POSTs handle to destination | Verify fixed target, source/browser cookie proof, origin, TTL and source generation; atomically claim pending handle | A stolen handle alone, replay, other browser, wrong target or unknown origin cannot start an exchange. No raw refresh or redirect URL is accepted. |
| R4 | Claimed destination differs from root app | Serialize root operation; persist operation intent before calling the grant using root refresh and destination's own AppSecret | SignaCore independently checks direct root→target trust, credential admission and callbacks. Discard derived refresh credentials; preserve original root. |
| R5 | Claimed destination is root app | Same-app grant rotates original refresh; durably persist replacement with expected credential version before completing handoff | Never reuse a spent credential. Authentication epoch and absolute lifetime stay fixed; only credential version advances. |
| R6 | Provider returns success | Validate target JWT signature, issuer, subject, configured audience, lifetime and complete profile consistency; perform fresh authoritative target role/membership checks | Exact account must match source/root. Shared audience does not prove target permission; a role response, menu hint or old destination session alone is insufficient. |
| R7 | Final local transaction wins | Recheck root, source and captured target generations and deadlines; atomically consume claimed handle, replace target binding, invalidate its old handles, and persist encrypted completion | Only the expected account replaces the destination. No prior destination login is needed. Set target binding/completion cookies and redirect only to its configured root. |
| R8 | Target SPA completes handoff | CSRF-protected one-time JSON POST using completion and target-binding cookies; consume completion transactionally before returning access/profile and bounded session deadline; clear completion cookie | No inline token script or browser refresh credential. Suppress old local target restoration during handoff; only this result installs the new account. |
| R9 | Source logout or successful direct account replacement | Revoke/advance that Portal's binding generation and invalidate its pending/claimed handles before acknowledging logout or installing the new account | Late source transactions cannot commit. Other Portal bindings continue independently; no implicit global logout or root-family revocation. |
| R10 | Root/source expired, root revoked, admission denied, account mismatch, stale/replayed handle or cancellation wins before commit | No target login/result; mark transaction failed/cancelled where storage is available; fixed safe error and explicit source return | Never borrow another stored token, display a previous target account as switch success, or silently reduce the chain to direct-login-only switching. |
| R11 | Concurrent switch, root return/rotation, logout, target replacement or cleanup | Durable root operation serialization plus source/target generation fencing and one terminal commit per handle | No lost rotation, double redemption, stale-account overwrite or resurrection. Independent roots do not block one another. |
| R12 | Same-app rotation outcome uncertain, or replacement refresh cannot be durably saved | Root becomes unusable for further exchange; invalidate pending handles; leave operation unresolved until safe failure recovery | Never retry the old refresh or release authority on an expired worker lease. Existing login form creates a new root. |
| R13 | Cross-app response lost, validation denied, or final commit fails | No completed switch; discard unusable response; terminally fail claimed handle | An orphan provider token is not a local session. Do not automatically retry; a later explicit new switch can use an intact root. |
| R14 | Store, encryption key or required configuration unavailable | New capability fails closed without local login success or credential fallback | Ordinary unrelated Bearer APIs retain their existing contract. No plaintext or localStorage-refresh fallback. |

### Transaction ordering, cancellation and recovery

Root **authentication epoch** identifies one direct authentication; root **credential version** advances only when its refresh rotates. Portal **binding generation** changes when that Portal logs out, replaces an account or is replaced by a successful switch. Rotation must not invalidate unrelated active bindings merely because their stored credential version is older; they reference the root epoch and resolve its current version under serialization. Session expiry never advances with rotation.

Persist a claimed handle and durable operation marker before sending a provider request. Use database-coordinated serialization/fencing across all BFF instances, not an in-process mutex. A worker lease expiring is not proof that an upstream rotation did not occur. Recovery must fence the old worker, reject its late writes and treat a same-app operation that may have been sent as R12. A cross-app unknown outcome follows R13. A failure known to occur before send can terminally cancel the handle without poisoning the root. There is no provider/database distributed transaction.

On a known successful same-app rotation, first persist the new encrypted refresh/version under the operation fence, even when subsequent target permission checks, source logout or cancellation prevent R7. This prevents abandoning a valid family with a spent root. If that durable persistence cannot be proven, R12 applies. A provider response lacking a usable replacement is also unsafe. Complete response validation and permission/generation checks still precede target installation; persisting rotation is not permission to sign in.

Logout/account replacement invalidates source generation without waiting for the upstream call. R7 serializes its final check against that invalidation. If logout wins, the switch fails; if switch commits first, a later source logout leaves the already-independent destination binding active. A concurrent destination login/logout also changes its generation: a switch may replace only the generation captured at claim, so a late switch cannot overwrite a newly selected destination account. Competing switches into an empty destination use an explicit empty-slot generation, not absence of a check. Lock participating bindings in a consistent order with the root operation; never hold a database transaction open across provider I/O. Terminal cleanup cannot delete an unresolved operation marker and thereby make an old credential reusable.

Cancellation before send is terminal with no provider call. During/after a provider request but before R7, do not install a target; resolve known rotation or fail closed on unknown rotation as above. After R7, browser disconnect/cancellation cannot roll back the committed binding or resurrect the previous one. Lost cookie/redirect delivery leaves bounded unused state. Completion consumption is at most once: a lost JSON response cannot be retried as a new login. The SPA shows failure and clears its pending handoff view; it may start a fresh explicit switch from a valid source or use the existing login form. It never restores the old target token as a successful result. Post-commit cancellation is not global sign-out or guaranteed provider token revocation.

## Output × persistence

| Output | Required persisted fields and ownership | Bound and deletion |
|---|---|---|
| Root session | Random ID/digest; verified issuer/subject; original app; encrypted original refresh; authentication epoch; credential version; absolute deadline; active/unusable/revoked status; fenced operation marker | Owned by shared Portal authentication infrastructure. Deadline fixed at direct login; never created from a switch. Delete expired ciphertext after fencing all operations; retain minimal terminal metadata through outstanding handle deadlines. |
| Portal binding | Random cookie-ID digest; exact Portal; root/epoch; account; generation; active/revoked status; source-session deadline; browser slot | Independent per Portal. Logout/replacement invalidates this binding and its handles, not another root family. Expired cookies never authorize. |
| Switch handle | Random high-entropy handle digest; source binding/generation; expected account/root epoch; exact target; captured target slot/generation; browser proof; created/deadline times; pending/claimed/completed/failed/cancelled state | Maximum 60 seconds from initiation, also capped by source/root expiry. Claim and terminal transitions are compare-and-set operations. No TTL renewal on retry. |
| Completion | Random completion-cookie digest; transaction/new-target binding and generation; encrypted access/profile result; session deadline; unused/consumed state | Maximum 60 seconds from commit and no later than session expiry. Consume once; delete result ciphertext on consumption/expiry. Minimal replay tombstone survives original deadline. |
| Browser context | Random cookie-ID digest and three stable Portal slots with independent generations; no account/credential authority | Anonymous bootstrap expires in 60 seconds. A successful direct login may extend context deadline to the latest active root deadline, never a switch; delete only after associated bounded state is fenced/expired. |
| Browser | Existing access/profile state plus distinct opaque binding/completion cookies for each Portal | Host-only, HttpOnly, Secure, SameSite=Strict, Path=/ so same-origin target can verify the source binding; distinct names prevent replacement of another Portal cookie. No Domain wildcard. Cookie expiry cannot outlive server deadline. |

The root deadline is the earliest authoritative expiry in the original validated direct-login access JWT and provider access-expiry fields, measured against response receipt/request timing conservatively; missing/inconsistent identity or unusable expiry means no root. Relative expiry must never be interpreted from an arbitrarily late retry. Every derived binding and presented SPA session uses `min(root deadline, source deadline, validated target access expiry)`. The frontend must honor that deadline, clear its current session on expiry and send no silent refresh. The switch backend checks it independently. Do not invent an unavailable provider refresh expiry; provider revocation or earlier expiry can end exchange earlier.

A newly minted JWT may have a later embedded expiry than this local deadline. The BFF cannot rewrite a signed JWT. Local session/switch bounds do **not** promise earlier revocation of already-issued Bearer tokens at unchanged downstream APIs; those retain their existing validation. A universal token-revocation or access-token hardening contract is outside this slice.

Use a dedicated Portal authentication PostgreSQL database/schema with shared EF/Npgsql persistence and explicit migration ownership. Do not add session state to Teacher/Assistant business tables or imply User Portal now owns business data. All three BFFs are explicitly trusted readers/writers of this sensitive store; paths on one origin are not security isolation. Other services receive no store access.

Encrypt refresh and completion payloads with framework authenticated encryption, a versioned key-ID envelope and fresh nonce. Authenticate purpose, root/transaction identity, issuer/subject, original/target app as applicable, epoch and credential/binding version so copying ciphertext across rows/accounts fails. Keys come from dedicated external secret files with read-only BFF mounts; never source, ordinary configuration, logs or database rows beside ciphertext. Rotation keeps required old decryption keys only until their bounded records expire or are explicitly revoked; missing key fails closed. No provider AppSecret is stored in root rows or shared between apps.

Bound row/payload sizes and active roots, bindings, handles, completions and unresolved operations with positive per-browser/account and global limits. Initial ceilings are 64 KiB per encrypted payload, 3 active bindings per browser context, 9 active roots per browser context, 20 active roots per account, 1 nonterminal handle per source binding, and 10,000 browser contexts and roots plus 30,000 bindings and 10,000 handles/completions each globally. Counts include unresolved operations/tombstones until safe cleanup. These conservative configurable ceilings are engineering defaults, not measured production capacity; increases require explicit resource sizing and boundary tests. Reject overflow without silently evicting active roots or pruning unresolved markers. Periodic bounded batches prune owned expired records under the same fencing rules. Rate/capacity rejection never creates a partial session. Restart preserves durable state; no in-memory fallback. Store/key outage during logout clears the local UI but cannot acknowledge authoritative invalidation; show a safe failure and require retry once storage returns. In-flight R7 also cannot commit while storage is unavailable.

## Entry point × external input

| Entry | Accepted external input | Boundary |
|---|---|---|
| Existing direct password/SMS login | Existing validated credential form | Exact configured origin plus CSRF protection, including anonymous login; perform current provider policy/admission and local initialization before R1. Never adopt a browser refresh token as a root. |
| Source initiation POST | Fixed destination enum, validated source Bearer, source Portal cookie, CSRF proof | Validate signature/issuer/audience/expiry and exact subject against binding/root. Ignore caller account/phone/role/redirect selectors. Empty/unknown origin fails. |
| Target handoff POST | Opaque handle and browser cookies only | Resolve stored source Portal, compare its binding-cookie digest and generation, require expected configured origin and exact target. A handle is not sufficient CSRF/browser proof. No arbitrary redirect, token or URL. |
| Completion POST | Target binding cookie, one-time completion cookie and CSRF proof | Same origin, binding generation and transaction must match; no arbitrary handle query selector. JSON is no-store, access/profile only; duplicate/expired/missing state returns no login. |
| Logout/account replacement | Current binding, existing authenticated action and CSRF proof | Revoke/advance local generation before acknowledgement; recheck at final switch/completion commit. No account-wide logout inferred. |

A separate opaque browser-context cookie establishes the stable key for the three Portal slots before any root is created. It is not a root selector or authentication authority, is never changed on Portal login/logout, and carries no account. Store only its digest; bind every Portal binding and handle to it as well as to the source binding. Missing/mismatched context requires a fresh login/bootstrap, never adoption of another cookie. First concurrent bootstraps that disagree fail binding checks instead of merging identities. An empty target slot has a persisted generation under this context; source initiation can reserve it without logging in the destination. Keep this cookie host-only, HttpOnly, Secure, SameSite=Strict and Path=/, subject to the same finite context/root lifetime cleanup.

Context, binding, handle and completion cookies/values use independent high-entropy random values (at least 256 bits); persist only digests. Source and target cookie proof is read by trusted backends, never exposed to JavaScript. SameSite is defense in depth, not a substitute for explicit origin/CSRF checks. Deploy only on an explicit HTTPS public origin; no environment-name or network-range exceptions. Cross-origin direct LAN/alternate-host switching is unsupported until separately designed; changing host requires explicit origin/cookie/trust configuration review.

Route names and exact HTTP error codes are assigned by the corresponding implementation slice without changing these semantics. Fixed configured frontend roots map Student `/`, Teacher `/teacher/`, Assistant `/assistant/` in the present topology; callers cannot override them. Safe status categories contain no token/account/handle in URL. Handoff pages do not embed credentials in script, redirect arbitrary inputs, cache results or restore a prior destination on failure. A failed handoff may leave the old server binding intact before R7, but any explicit later use of that unrelated session must be visibly separate from switch success.

## Sensitive value × trust boundary

| Value | Allowed boundary | Forbidden exposure |
|---|---|---|
| Password/SMS code | Current form → owning BFF → SignaCore for this request | Retention, logs, analytics, result state |
| Original refresh | SignaCore → direct-login BFF → encrypted shared store → target BFF's grant | JavaScript, localStorage, form/URL, inline HTML, logs; derived refresh never replaces it |
| Application secret | Each target's existing protected configuration → SignaCore | Another Portal's configuration, shared root row, browser |
| Encryption key | Dedicated secret file → authorized backend cryptography | Ordinary config, source, logs, database beside ciphertext |
| Access token/profile | Validated provider result → encrypted completion → authenticated same-origin SPA → existing Bearer APIs | URL, inline credential injection, logs; same-origin script secrecy is not promised |
| Cookie/handle/CSRF value | Browser↔intended BFF and digest comparisons | Logs, referrers, analytics, exception objects, plaintext persisted request/response dumps |

Log only fixed outcome categories, non-secret internal correlation IDs and durations. Do not log raw digests that serve as usable lookup authorization. Apply no-store to login/handoff/completion responses, including errors. A compromised same-origin script remains able to act as the user and read browser access tokens; HttpOnly root cookies do not claim to solve that separate threat.

## Provider trust and rollout boundary

Follow [SignaCore ADR-0003](https://github.com/philfanzhou/SignaCore/blob/3dae92287c6d09fbca1d83f35dd3f2ad57e81949/docs/adr/0003-cross-application-refresh-grant.md). For every allowed starting application, provision its direct edge to each different permitted destination:

| Original direct-login app | Destination USER | Destination TEACHER | Destination ASSISTANT |
|---|---|---|---|
| USER | Same-app rotation | USER → TEACHER | USER → ASSISTANT |
| TEACHER | TEACHER → USER | Same-app rotation | TEACHER → ASSISTANT |
| ASSISTANT | ASSISTANT → USER | ASSISTANT → TEACHER | Same-app rotation |

These six edges are a requirement for full three-way coverage, **not** a statement that current deployed rows exist. Each grant still independently checks current credential admission, provider policy/callbacks and target membership. Enabling an edge is not granting every account that role. Do not compose edges or weaken single-hop validation, enable disabled methods/admission, or copy AppSecrets between apps.

The rollout owner must present exact application IDs, required edges, current readback and intended delta for operator review, use authorized provider management APIs, read back results and preserve a narrow rollback plan. Existing `register-apps.sh` registration alone does not establish this matrix. No provider code, hosted-login package or audience migration is required by this contract. No deployment mutation is performed by the design PR.

## Compatibility and rollback

Enable the new mode only after compatible backend, frontend, encrypted shared-state configuration and exact public-origin mapping exist for all three Portals. Continue existing forms and ordinary API access. Unknown-provenance legacy browser tokens cannot be imported as roots, particularly after old SSO overwrote the original refresh. Legacy sessions keep ordinary access until expiry; their next ordinary login through the same form establishes R1. A legacy switch attempt gives a clear migration-required path. This one-time migration is distinct from steady-state acceptance; drain the legacy window before declaring all active sessions covered.

Do not allow an enabled new-flow session to fall back to the old raw-refresh SSO endpoint. Coordinate the mode gate across consumers; store/login prerequisites alone do not enable new public switching. Existing teacher switching remains available in legacy mode until the compatible replacement is deployed. Login options, disabled SMS handling, password changes, membership and ordinary Bearer regressions must continue to pass.

Rollback disables new switching entry/processing, revokes its local bindings and preserves the forms and existing API contracts. Keep additive schema and compatible readers until no active version uses it. Existing-form login may be required; never export stored refresh credentials back to JavaScript to reconstruct legacy sessions. Restore only trust/configuration rows changed by this rollout, not unrelated relationships. Backups/key retention must remain usable together; deleting a key or active schema is not a rollback strategy.

## Production task × capability stage

| Stage | Independently reviewable output | Validation and enablement boundary |
|---|---|---|
| Design | This single model and ADR, narrowly reconciled PD-001 | Semantic walkthrough and documentation/quick checks only; no runtime capability. |
| Shared store | Additive schema, encrypted envelopes, finite limits, expiry, serialization/generation/operation primitives | Real isolated PostgreSQL negative/race/crash tests and key tamper/rotation/outage tests; no public flow enabled. |
| Direct-login binding | Integrate existing grants/forms, provenance, cookies, refresh-free responses, local logout/account replacement | Both methods in each Portal, partial failures, account mismatch, CSRF and existing auth regressions; keep mode disabled until consumers are compatible. |
| Switch and completion | Source proof, direct-root target grants, rotation, permission, one-time result and replacement | Real provider semantics or documented fixture parity, all R1–R14 failure/race boundaries; no UI rollout inferred. |
| Portal UI integration | Shared destination action in all menus, bounded refresh-free restoration/errors | All three Portals, keyboard/mobile interaction, same-account chain with no pre-login and wrong prior destination account; keep existing forms. |
| Operator rollout | Store/key provisioning, coordinated mode/origin configuration, exact trust/admission matrix, migration and rollback | Real end-to-end deployment evidence and rollback; do not infer readiness from unit fixtures or design merge. |

These are dependency boundaries, not a single implementation PR. Prepare exact independent Issues from the reviewed contract; split service and completion further if needed to keep one reviewable public contract per slice. The original Issue remains open until its real chain acceptance and deployment conditions are satisfied.

## Validation strategy and limits

Implementation tests must map R1–R14 to executable assertions and inspect durable writes, provider call counts, credential versions, binding generations, browser result/account and forbidden secret output. Require both password and SMS roots from each permitted starting Portal, with no previous target login, repeated Student → Teacher → Assistant → Student and reverse/other permitted routes. Preserve membership and existing teacher switching, keyboard/mobile menu access and ordinary login/API behavior. A fixture must reproduce single-hop rejection, cross-app non-rotation and same-app rotation; pre-logged-in destinations cannot establish acceptance.

Required negative/race coverage: denied or revoked destination role/admission; missing/wrong direct trust; disabled login policy; missing/expired/revoked root; wrong issuer/subject/cookie; stale source access; logout/account replacement at every await and final-commit boundary; wrong target/origin/CSRF/browser; duplicate/expired/replayed handles and completion; simultaneous root return/rotation/logout/target replacement; uncertain provider response; crash before/after send, rotation persistence and local commit; cancellation at each boundary; store/key/limit/cleanup failures. Secret canaries must cover response, HTML, URL, localStorage, logs and exception paths. Distinguish state that did not commit from committed state whose HTTP response was lost.

For this documentation-only slice run:

```bash
python3 tests/documentation/check_docs.py
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration
```

Record semantic walkthrough outcomes in the PR/evidence, not as runtime test results here. No new runtime tests are needed for documentation. Non-guarantees remain browser access-token secrecy, universal cross-origin SSO, automatic refresh or longer sessions, global logout/immediate downstream Bearer revocation, and preservation of unsaved pages.
