# Standalone Emenda worksheet extraction

The User Portal displays each question’s recognized subject and grade next to its printed number. The optional `question.grade` comes from Emenda. When absent, the card shows **年级未识别**.

## Family upload access

The worksheet snapshot binds its question ID to the mistake item ID. The mistake item’s own `questionId` links to the question catalog and may be empty. Batch reads join on item ID and return the snapshot’s question IDs.

Only the User Portal exposes current result review to linked family accounts. Teachers use the confirmed mistake book. When Emenda returns `data.jobArchived: true` after final review, the portal closes the result, clears the job cache and refreshes the mistake book. The saved photos remain accessible.

## Portal image delivery

From emenda-extraction-v17, a newly collected question has one `primaryImage` and an empty upstream `images` array, even when it spans multiple regions. The User Portal API returns a single ordered `questions[].images` array for display. A primary image becomes its only entry, including when older crops are also present. Otherwise the array contains the stored crops in reading order. The pending card and confirmed book open the composed picture through the owning mistake's authenticated image route. An empty array shows **暂无题图**. The task header links to the original worksheet gallery, where readers can select a page.

When releasing the User Portal API and web app separately, update the API first. The previous web app can display the normalized `images` list. The updated web app relies on the API to include the composed picture in that list.

Both Portal BFFs read the display links provided by Emenda and bind them to the authorized Portal resource. The mistake list uses the list response’s `displayUrl` (200px). The detail uses its `displayUrl` (400px) and `thumbnailUrl` for the 200px strip. The shared viewer reads the selected image’s `fullscreenUrl` (800px) first, then those on either side. **查看原图** loads its `originalUrl`; moving to another image or reopening the viewer starts in preview mode.

Mouse and touch users see the current preview and a loading spinner while the original is being read. The original-image button disappears once the browser loads the original and offers a retry if the read fails.

In mistake details and question crop galleries, the whole image is a keyboard-accessible button. The fullscreen preview opens at its minimum zoom, with the image fitted to the available space. The crops, and the original gallery below them, also turn pages by swiping in place. [Paging and zoom](FrontendShared.md) work as in every other viewer.

Legacy mistake images keep the temporary signing redirect. Managed images stay on the session-authenticated image routes with student ownership and teacher subject checks. Full extraction reads retain length and SHA-256 verification. The BFF uses only supported variants of the expected Emenda image resource. For older v11 responses that omit display links, the BFF supplies the same four stages during rollout.

## 当前 v2 行为（2026-11-22）

Extraction jobs support more than 32 questions.

The mistake book uses the authenticated `GET /api/mistake/{itemId}/images/{index}?studentId=…` route for extraction pictures. The older task-based image aliases remain available for clients inspecting an active upload.

旧根因重分析入口、接口与活动队列轮询已删除；当前任务的 AI 建议与逐题纠偏继续使用 v2 工作区。

审核队列在计数与分页前，按当前账户的真实关联学生过滤 extraction 来源，并验证返回条目的学生与上传来源一致；传统审核来源保持既有合同。关联查询失败明确返回 503，不能当作没有学生。当前裁图允许至 64 MiB，独立对话图片继续保持 15 MiB；教师相对部署路径也必须通过带会话的图片读取。

## Independent uploads

The learner chooses the mistake book or the exam archive. An acknowledged save completes either flow. Analysis can be absent indefinitely. No family request starts, retries or reruns a whole job. A trusted integration can later bind and start a task directly with Emenda. The student portal reads existing summaries and opens available results for review.

## Current upload detail

Opening a saved group reads its own ordered pages. Review controls use fresh, bound item state. With `canReadReviewBatch` the portal reads current items once per result and projects only authorized questions, items, review states and causes. Individual reads remain available after review.

The result shows only the current revision and authorized questions. Stale revision crops return 404. Edits and confirmation carry the inspected version.

When upgrading the portals from a build with a history selector, serve the new frontends before removing the history fields from the BFFs. The new frontends accept either response shape.

## Boundary

User Portal stores no original photos or business records. Emenda owns the page registry, grouped originals, jobs and confirmed mistakes.

Historical Student uploads and the confirmed archive remain readable separately. HTTP 202 acknowledges admission. For a completed detail, the BFF authorizes the full upload and reads Emenda’s GET `/api/intake/extractions/{id}/summary`. It matches the task and revision, sums `groups[].summary.total` for the learner’s entire upload across grades, and joins the summary’s mistake UUIDs to the current question details for images and operations. A failed or inconsistent summary read fails the detail request. Printed question numbers may be absent or repeated.

## Per-question review capabilities

Pending mistakes open expanded. The worksheet view initially hides confirmed cards. **显示已确认** reveals them collapsed to subject, grade, question number and review status. Expanding a confirmed card allows read-only inspection of the original answer, crops, explanation, evidence and saved root cause.

Recognized question text starts collapsed on desktop and mobile. **查看题干** reveals the full statement for one question, including its line breaks. The statement disclosure works independently of the answer and solution disclosure. Each upload question card shows judgment evidence and any saved root cause directly. On desktop and mobile, one disclosure starts collapsed and reveals the available student answer, reference answer and solution together. This applies to pending questions and to confirmed questions opened for inspection. Use **修改** for question adjustments. Confirmation preserves the stored cause, including an empty one. Deploy Emenda with the extraction v4 review contract before the Portal BFFs. Opening a record from the confirmed archive displays the solution immediately.

Both archive detail endpoints project the authorized item's statement, original answer, reference answer, evidence, explanation, optional reviewed cause and knowledge points. Conversation records can also show earlier attempts and analysis matching the current evidence hash. The archive distinguishes automatic conversation collection from confirmation. When a worksheet still exists, an optional bounded read matches the job, student, question, subject and item before adding the worksheet outcome. A missing worksheet leaves the saved recap readable with no inferred outcome. The archive list does not fetch worksheets.

A successful confirmation immediately removes the question from the pending view. If the subsequent detail read fails, the collapsed card keeps that status and offers a retry beside the question. Retrying reads only that question and clears the message when the read succeeds.

The **上传记录** list uses archive summaries. Emenda exposes `analysisJob` for a successful job and withdraws that link on archival. A retained `resultTotal` without the link indicates completion. The retained `resultIncorrect` and `resultUncertain` describe recognition outcomes and can include already confirmed questions. The portal never sums them to count pending reviews. When a linked result has neither outcome, the portal checks `summary.collected` for voluntarily collected correct answers. If this check fails, **查看结果** still opens the result. The [student review view](../../../user_portal/frontend/docs/frontend-spec.md#student-collection) counts pending items from current review states.

The first original supplies an authenticated thumbnail in the upload list.

Saved, pending and completed uploads share the worksheet archive detail and paper gallery. The portal reads ordered pages from the student's worksheet routes in every state. It uses the extraction job for review cards and their crops while the job is available. Archived uploads require no extraction requests.

The paper gallery loads a medium preview for the selected page and thumbnails for the visible strip. Thumbnails, arrows and swipes switch pages in upload order. A magnifier marks the page preview. Activating a page or question crop opens the zoom and pan viewer. A large picture that fails to load says so there and can be loaded again without leaving the viewer. Reading the original requires a second action in the viewer.

On wide screens the paper stays on the left while the learner reviews questions on the right. On phones the cards come first and **查看原卷** jumps to the paper. Confirming a question preserves the selected page while other questions remain. **← 返回上传记录** returns to the upload list. Closing the detail restores focus to its upload row or the button for the full history when that control is still available.

When another family session changes a question, refreshing the same job keeps the worksheet and its original pages open. A confirmation that wins a race with an edit leaves a visible status message even when the confirmed card is hidden. While the result is reloading or unavailable, the portal cannot infer that the upload is complete.

Extraction tasks opened from an exam use the job's authorized source links. Their header links to the original gallery. On wide screens these pages sit in a compact side panel. On phones they follow the questions.

The **修改** button on a pending mistake expands a natural-language instruction for that question. Only one editor or confirmation can be open at once. Collapsing an editor preserves its draft within the current detail. The summary counts each collected question once, including uncertain answers and correct answers collected on request. Confirmation preserves its original outcome.

All pending cards place **移除** on the left and **确认** on the right, regardless of the original judgment. Each opens an inline explanation scoped to that question. Focus starts on **取消**. Only the explicit second action sends the command. Cancelling returns focus to the opener.

A student or family account mapped to the learner may confirm. The first accepted action completes the pending transition. A conflicting reviewer reloads the current record. A saved revision itself never confirms the item.

| Capability | Portal operation and scope |
|---|---|
| `canReadOriginals` | Read an original belonging to the authorized upload. |
| `canAdjustQuestion` | POST `questions/{questionId}/adjust` with the inspected version, request key and an instruction for the selected pending incorrect or uncertain question. |
| `worksheetArchives` | Save and read grouped originals. Both `canStart` and `canReanalyze` are false. |
| `canSupplement` | Reserved for supplemental-photo operations. |

The BFF checks the student, subject and bound mistake, then posts to `questions/{questionId}/adjustment-requests`. HTTP 202 must bind the upload, student, question, item and request key. A pending correction can temporarily block changes to the result. Emenda checks the binding, version and pending status again before publishing. A stale confirmation requires a fresh decision. Repeating an unchanged instruction after an uncertain response reuses its request key.

### Removing an incorrectly recognized mistake

**移除** followed by **确定移除** removes a recognized incorrect or uncertain question from the current upload. The action is available only for a linked mistake whose current review status is PendingReview. Both collapsed and expanded confirmed cards are read-only for removal. An unknown or unavailable review status also hides the action. For a voluntarily collected correct answer, the same buttons, endpoint and guards apply. Emenda clears the collection flag and hides the pending item, retaining the recognition result, crops and withdrawal record for analysis. Both kinds of removal decrease the collection count by one while preserving the recognized total. The User Portal exposes the action through `canRemoveMistake`. On success the portal refreshes the open detail in place, releases superseded crop URLs and focuses the next displayed question, the preceding question at the end, or the summary for an empty list. Confirmation in the pending view follows the same focus order. With confirmed cards displayed, focus stays on the collapsed question. The detail scrolls only as far as needed to reveal an offscreen target.

The portal command is `POST /api/emenda/extractions/{jobId}/questions/{questionId}/remove-mistake` with `expectedVersion`. After verifying the student, subject, job status, outcome and version, the BFF calls `POST /api/intake/extractions/{jobId}/questions/{questionId}/remove-mistake` with that version, the verified `itemId`, and `expectedReviewStatus: 1` (PendingReview). The BFF rereads the bound mistake before forwarding. Emenda checks the binding, version and pending status atomically with withdrawal and retains the evidence. A concurrent confirmation that wins returns a conflict to the withdrawal caller.

Ruoyu requires HTTP 200 with `{success:true,data:{jobId,studentId,questionId,itemId,version,cleanupComplete:true}}`, where the version is the expected version plus one. The portal closes the detail and removes the upload immediately on `jobArchived:true` or the legacy `jobDeleted:true`. Otherwise it refreshes the current detail. Confirmed mistake book images use the item image endpoint independently of the archived upload. The portal also projects v15 extraction crop links onto that same protected item route, validating the bound item and image index. Legacy extraction links keep their versioned route.

## Configuration and deployment

Each participating BFF has the same independent section:

| Configuration | Required when enabled | Meaning |
|---|---|---|
| `EmendaService__Enabled` | No, defaults false | Enable only after paired upstream acceptance |
| `EmendaService__BaseUrl` | Yes | Explicit operator-owned Emenda origin/base URL, not the old Mistake URL |
| `EmendaService__ApiKey` | Yes | Backend-only `X-Emenda-Api-Key`; inject through deployment secrets |
| `EmendaService__TaskReanalysisEnabled` | Ignored for family accounts | User Portal always disables whole-task reanalysis. |
| `EmendaService__StudentAssertionPrivateKeyPath` | For learner uploads, exam collection reads in both portals and teacher annotation writes | Readable, backend-only RSA private PEM file (2048 bits or stronger), mounted read-only; never send it or a signed assertion to the browser. Staff clients that only read mistake items can omit signing configuration. |
| `EmendaService__StudentAssertionIssuer`, `EmendaService__StudentAssertionAudience` | With a signing key | Exact values registered in Emenda's caller-bound public-key trust configuration. |
| `EmendaService__CallerName` | With a signing key | The stable caller name resolved by the existing Emenda API key; not a browser-supplied student or account claim. |

No URL/key is returned to the browser. When disabled, options hide the upload controls, the learner sees the unavailable state and business requests return `503 EMENDA_UNAVAILABLE`. Invalid enabled configuration fails startup. Existing Mistake and Student clients are unchanged. The typed client disables redirects, cookies, request logging and automatic retries, applies finite network/body limits, and maps upstream service-auth failures to a dependency error rather than a Portal `401` that logs the user out.

Use a stable authenticated Emenda caller name for the learner portal. Caller names are the upstream source-key/list namespace, not a student or tenant boundary. Separate backend keys may resolve to that caller only if configured by the operator. Keep the target database and private bucket dedicated; do not point this adapter at a historical platform database as an implicit cutover.

The mistake book admits 1–30 ordered pages as one archive. The browser reads GET `/api/students/{student}/worksheet-pages/policy` once per batch. The BFF returns the Emenda v21 limits capped at its 15 MiB request ceiling. The packaged ingress allows 50 MiB. For a smaller external proxy limit, set `WorksheetUpload:IngressMaxBytes` to its effective byte ceiling on the User Portal API. The uploader sends compliant pages unchanged, attempts oriented resizing when needed, uses the raw-page fallback within input limits, keeps successful receipts for a manual retry, then posts the ordered page IDs. Exam archives accept up to 60 pages. Emenda can read the authorized originals independently for analysis.

Deploy Emenda schema 44 and emenda-extraction-v27 before enabling [section scores](../../../user_portal/docs/modules/ExamArchive.md#overall-and-section-scores). List and detail include scoreToken and four nullable section values. Older responses without a token hide section and teacher grading controls. Check a stale write, a subject change, a recorded zero, and an incomplete total. No new storage permission is needed for client-side PDF downloads.

Deploy schema 43 and emenda-extraction-v26 first for [exam annotations](MistakeReviewBff.md#teacher-exam-archive). Drain older writers. For a staged switch, set `Emenda__DuplicatePages__ObserveOnly=true` until the resumable startup backfill is complete and both portal components support duplicate responses. Remove the override to enforce. See [ADR-0045](../../../../docs/adr/0045-exact-page-deduplication.md). Back up the database and private bucket together, then audit and recover eligible historical jobs with Emenda’s `recover-worksheets` command before switching the User Portal API and web app together.

### Exact page checks

The shared picker hashes files up to 15 MiB sequentially when Web Crypto is available. A draft with a repeated photo offers to keep its first occurrence. Before transfer, a signed `POST /api/students/{student}/worksheet-pages/check` sends the destination and ordered lowercase SHA-256 hashes with null for skipped pages. A missing check, different encoding or unavailable digest falls back to the normal upload and transactional receipt check. No historical images are fetched.

Both archive PUTs accept up to 16 KiB of JSON, including optional `reuse` pairs of `imageId` and `archiveId` for explicitly confirmed cross-destination matches. HTTP 409 `DUPLICATE_PAGES` carries one-based `position`, `sourcePosition`, `kind` and permitted IDs in `matches`. The preflight returns the same rows in `data`. The BFF validates and projects these fields. The picker keeps the draft and page order. A retry of a lost save response preserves its UUID, receipts and confirmations and skips the advisory check. A changed selection requires new confirmation. Historical duplicates remain readable.

### Signed archive access

The BFF verifies current student mapping and signs each request under `/api/intake/extractions/collection/{student}` with its own caller key. Browser-provided assertions, caller names and storage paths are never trusted.

The RS256 assertion uses `typ=emenda-student-assertion+jwt`, integer `iat`/`exp` with a 60-second lifetime, and exact configured issuer/audience/caller, trusted student `sub`, purpose `worksheet-collection:{uppercase HTTP method}` and the exact collection path. Emenda selects the public verification key from the authenticated API-key caller before verifying the assertion. Provision a dedicated test key pair outside Git: the private PEM stays with User API, and Emenda receives only its public PEM under `Emenda__Security__PortalStudentAssertions__0__{CallerName,Issuer,Audience,PublicKeyPem}`. Never reuse SignaCore's signing key or the API key as an RSA secret.

Reading [exam archives](MistakeReviewBff.md#teacher-exam-archive) requires an assertion even on GET. Missing signing configuration disables learner upload rather than reverting to the old Emenda route; incomplete or invalid configured signing material fails startup. `start-api.sh` accepts the host file through `EMENDA_STUDENT_ASSERTION_PRIVATE_KEY_FILE` plus `EMENDA_STUDENT_ASSERTION_ISSUER`, `EMENDA_STUDENT_ASSERTION_AUDIENCE` and `EMENDA_CALLER_NAME`, and mounts it at `/run/secrets/emenda-student-assertion.pem` before exposing the container. Existing URL/API-key configuration is unchanged.

A save uses a client-generated UUID and ordered page receipts. A lost response can be retried with the same ID and receipts. A changed manifest returns 409. Interrupted page uploads retain successful receipts for retry. Roll back API and web app together and preserve all archive data.
## Portal API

All `/api/emenda/*` routes require normal Portal authentication and are `Cache-Control: no-store`, including auth failures. Student-scoped reads/writes require exactly one authorized `studentId`; no fallback to another/default student. Response envelopes use `{success:true,data:...}` and fixed safe `errorCode` on failure. Arbitrary object paths, upstream URLs, reviewer IDs and caller credentials are not accepted from the browser.

| User Portal route under `/api/emenda` | Behavior |
|---|---|
| `GET /options` | Enabled, upload/review and revision capabilities |
| `GET /extractions?studentId=&page=` | Upstream page of at most 20; with upstream `hasMore` preserved |
| `GET /extractions/{job}?studentId=` | Check returned job student against the already-authorized student. A job waiting in `AwaitingStart` returns 409 `EMENDA_NOT_STARTED`; queued or running jobs return 409 `EMENDA_PROCESSING`. |
| `GET /extractions/{job}/sources/{source}?studentId=&size=` | Retained original, byte length and SHA-256 checked; `size=medium/small/thumbnail` returns a bounded JPEG variant after the same checks |
| `GET /extractions/{job}/questions/{question}/images/{version}/{index}?studentId=&size=` | Current revision, question membership and student ownership checked before bytes. Full PNGs use digest verification. Part indexes start at 0. |
| `GET /extractions/{job}/reviews?studentId=&version=` | Current review items keyed by question ID. Student, subject, source and item bindings are verified. Stale versions return 409. |
| `GET /extractions/{job}/questions/{question}/mistake?studentId=` | Current item via task-owned ItemId, with matching student, question, subject and `extract:{job}` source |
| `POST /extractions/{job}/questions/{question}/review?studentId=` | `{expectedVersion,reviewStatus:2}`; current positive inspected version required; reviewer derives from authenticated claims (maximum 36 characters), item/subject binding derives from the task; pending-only confirmation, with jobArchived on the final receipt |

Under `/api/students/{student}`, PUT each photo to `/worksheet-pages` and PUT the ordered pages to `/worksheets/{id}`. GET `/worksheets?page=1`, `/worksheets/{id}`, `/worksheets/{id}/pages/{position}` or `/worksheets/{id}/analysis` for the list, detail, authenticated image or summary. Exam and worksheet analysis are read-only in the portal. Student task creation, start, retry and whole-task reanalysis are unavailable.

Review rejection updates standalone Emenda state only. It does not create a Student returned-upload record or silently resubmit to the old pipeline. Single-question saves use the caller revision API. Administrative endpoints and their sessions remain separate.

Review writes use upstream `/api/intake/extractions/{job}/questions/{question}/review`, including the inspected version and bound item UUID. Emenda serializes the version check and domain write under the same job lock as administrator revisions; a revision racing the BFF preflight returns a conflict instead of confirming unseen content. The legacy lifecycle review route refuses extraction-generated items. Completed or rejected items cannot be reviewed again until a content revision explicitly returns them to pending review.

## UI and isolation

Student photo groups show their upload time, page count, first page and optional result. Only historical Student failures count toward the badge. The result action opens the existing question workspace. Saved photos remain accessible when the task is closed or missing.

Student/account/session changes and component disposal cancel requests, invalidate late JSON/body/finally results, stop read polling and revoke generated object URLs. A pending write is never replayed by polling or a network retry. A manually repeated unchanged upload preserves the frozen photo bytes and order; Emenda derives its content identity within the authorized student. Service secrets stay server-side. Model text and labels render as plain text.

Per-question item read sequences also reject older refreshes within the same open detail; starting a write invalidates outstanding reads. This prevents a late pre-write reload from restoring stale review status or root-cause draft after the saved state has been refreshed.

## Verification

Run `node tests/frontend/mistake-recap.browser.cjs` to confirm a question and open the saved recap in both portals at phone and desktop sizes. Set `EMENDA_SCREENSHOT_DIR` to capture the eight views.

Build both active portal frontends and run the following Playwright scripts against loopback fixtures. Set `EMENDA_SCREENSHOT_DIR` for optional captures in the interaction tests.

- `node tests/frontend/worksheet-archive.browser.cjs` covers saving photos, external publication, mixed-subject review counts, confirmed cards and completed uploads in history.
- `node tests/frontend/emenda-adjustments.browser.cjs` checks ordered crops, the single-question editor, draft retention and cancellation without writes at four viewport sizes.
- `node tests/frontend/emenda-confirm-flow.browser.cjs` uses two independent family sessions to check stale actions, readback recovery, mobile focus and both orders of competing confirmation and adjustment requests.
- `node tests/frontend/mistake-touch-focus.browser.cjs` checks touch and keyboard navigation between the upload list, worksheet, full-size viewer and other portal pages in Chromium and mobile WebKit.

Tests exercise the adapter rather than source-string wiring:

- Client protocol/config/error/privacy and bounded byte/JSON checks in `src/ruoyu.common/test/Ruoyu.Study.MistakeBff.HttpClients.Tests/Emenda*`.
- Teacher task-route isolation in `src/teacher_portal/backend/Tests/MistakePortalBoundaryTests.cs`.
- Learner ownership, authoritative upload identity/grade, crop membership/digest and review boundaries in `src/user_portal/backend/Tests/EmendaBoundaryTests.cs` and `EmendaHttpBoundaryTests.cs`.
- Shared UI request lifecycle and behavior in `tests/frontend/emenda*.cjs`; actual touched portal builds and desktop/mobile browser verification are also required.

Run the relevant .NET tests with `--filter FullyQualifiedName~Emenda`, both active portals’ frontend `npm run build` commands and the focused Node tests. The backend tests' HTTP dependencies are controlled; they do not establish model accuracy or deployment acceptance. A deployed acceptance must traverse a real authenticated Portal, the current Student mapping and staff/subject facts, configured Emenda, and its real layout/model/S3/database dependencies. No production cutover is implied by a local build or fixture pass.

> Historical implementation record from before the Assistant Portal was retired.

### Local verification, 2026-11-17

- Focused .NET tests passed: 64 client transport/config/privacy cases, 7 staff boundary cases and 12 learner controller/HTTP boundary cases. The HTTP host checks anonymous rejection/no-store and authenticated multipart admission with canonical Student grade and ordered files. Dependencies are controlled, not deployed services.
- `node --test tests/frontend/emenda-workspace.test.cjs` passed all 13 behavioral cases, including late-response isolation and manual idempotency-key retention. `npm run build` passed for learner, teacher and assistant. Teacher and assistant backend Release builds passed with zero warnings/errors; the final learner test build and shared libraries emitted no warnings.
- Ego Lite opened all three real production frontend builds against the loopback `emenda-fixture.cjs`. Browser checks exercised literal HTML-looking and missing question labels, loaded ordered blob crops, read-only historical snapshots, teacher rejection validation/rejection/confirmation, assistant confirmation, learner explicit self-assessment and refreshed practice history, and multipart admission labeled as pending recognition. A single failed crop could be retried without reloading the other failed parts. Switching students cleared tasks/details/images; disabled options hid all three workspaces after capability discovery completed.
- Desktop and 375px screenshots were inspected. All three narrow layouts had document width equal to viewport width (375px), with ordered parts kept in a single column. Fixture request evidence showed authenticated Emenda requests and no duplicate `/teacher/` or `/assistant/` API prefixes.
- Before publication, the adapter was applied as an isolated commit onto current remote `master` (`461dd9bd`), excluding unrelated AI Tutor development commits. Main's existing console registration, Mistake API-key wiring and navigation badge behavior were retained. Revalidation passed 64 client, 7 staff and 14 learner tests (85 total), all 13 UI behavioral tests, all three frontend builds and both staff backend Release builds. The teacher workspace explicitly obtains `apiFetch` from the existing auth composable; this was checked by its full type-check/build. The desktop/mobile browser run above predates this main-branch integration.
- Pre-merge review corrections passed 64 client, 10 staff and 14 learner tests (88 total), all 20 UI behavioral/fixture tests, all three frontend builds and both staff backend Release builds without compiler warnings. Added cases cover inspected-version binding, a revision after the BFF preflight, terminal-review refusal, reviewer schema limits and competing same-detail item/history responses. The earlier synthetic browser sequence allowed reject-then-confirm on one item; that fixture behavior was incorrect and is now rejected by both the real HTTP and fixture regressions. No fresh browser run is claimed for this final pending-only control change.
- No production configuration, real student records or deployed credentials were changed. No deployment, real model/layout extraction, live upstream image integrity or production staff authorization acceptance is claimed. Those remain paired-environment acceptance steps, not outcomes of the synthetic browser fixture.
