# Standalone Emenda worksheet extraction

The User Portal displays each question’s recognized subject and grade next to its printed number. The optional `question.grade` comes from Emenda. When absent, the card shows **年级未识别**.

## Family upload access

The worksheet snapshot binds its question ID to the mistake item ID. The mistake item’s own `questionId` links to the question catalog and may be empty. Batch reads join on item ID and return the snapshot’s question IDs.

Only the User Portal exposes extraction tasks to linked family accounts. The Teacher Portal exposes the confirmed mistake book through its item endpoints. On final confirmation or withdrawal, Emenda archives the upload and returns `data.jobArchived: true`. The User Portal closes the detail, removes cached copies of the job and refreshes the upload list and mistake book. The remaining task-level endpoints and capabilities described below apply to the User Portal.

## Portal image delivery

From emenda-extraction-v17, a newly collected question has one `primaryImage` and an empty upstream `images` array, even when it spans multiple regions. The User Portal API returns a single ordered `questions[].images` array for display. A primary image becomes its only entry, including when older crops are also present. Otherwise the array contains the stored crops in reading order. The pending card and confirmed book open the composed picture through the owning mistake's authenticated image route. An empty array shows **暂无题图**. The task header links to the original worksheet gallery, where readers can select a page.

When releasing the User Portal API and web app separately, update the API first. The previous web app can display the normalized `images` list. The updated web app relies on the API to include the composed picture in that list.

Both Portal BFFs read the display links provided by Emenda and bind them to the authorized Portal resource. The mistake list uses the list response’s `displayUrl` (200px). The detail uses its `displayUrl` (400px) and `thumbnailUrl` for the 200px strip. The shared viewer reads only the selected image’s `fullscreenUrl` (800px). **查看原图** loads its `originalUrl`; moving to another image or reopening the viewer starts in preview mode.

Mouse and touch users see the current preview and a loading spinner while the original is being read. The original-image button disappears once the browser loads the original and offers a retry if the read fails.

In mistake details and question crop galleries, the whole image is a keyboard-accessible button. The fullscreen preview opens at its minimum zoom, with the image fitted to the available space. Drag left for the next image or right for the previous one. Release after a predominantly horizontal drag of at least 64 CSS pixels past the image's pan limit to change images. At either end of the gallery, dragging farther leaves the current image selected.

Legacy mistake images keep the temporary signing redirect. Managed images stay on the session-authenticated image routes with student ownership and teacher subject checks. Full extraction reads retain length and SHA-256 verification. The BFF uses only supported variants of the expected Emenda image resource. For older v11 responses that omit display links, the BFF supplies the same four stages during rollout.

## 当前 v2 行为（2026-11-22）

Extraction jobs support more than 32 questions.

The mistake book uses the authenticated `GET /api/mistake/{itemId}/images/{index}?studentId=…` route for extraction pictures. The older task-based image aliases remain available for clients inspecting an active upload.

旧根因重分析入口、接口与活动队列轮询已删除；当前任务的 AI 建议与逐题纠偏继续使用 v2 工作区。

审核队列在计数与分页前，按当前账户的真实关联学生过滤 extraction 来源，并验证返回条目的学生与上传来源一致；传统审核来源保持既有合同。关联查询失败明确返回 503，不能当作没有学生。当前裁图允许至 64 MiB，独立对话图片继续保持 15 MiB；教师相对部署路径也必须通过带会话的图片读取。

## Manual start

A learner upload does not start analysis on its own. Emenda stores the originals and keeps the task in `AwaitingStart`; no worker claims it. The upload list shows the card as **待分析** with an **分析** button. The card and its thumbnail do not open a detail, and the list does not poll a waiting task. An exam archive's analysis task is admitted the same way: creating it from the exam binds the task and leaves it waiting (`Staging` while its originals are stored, then `AwaitingStart`), and the learner starts it from the same upload card once it waits. Clicking **分析** sends one start request. Each card's button is disabled until its own response arrives; separate uploads can be started at the same time. On success the card switches to the queued state, list polling resumes and recognition then follows the usual flow. A failure keeps the card waiting and shows the reason above the list, and the learner can click **分析** again. The message clears once a list refresh shows that upload has started. A waiting card started in another tab or session updates when the learner returns to this tab. A start that finds the task already started returns its current state, so a repeated click never queues a second run. The User Portal advertises the action through `canStart`. Families cannot delete a waiting upload; an Emenda administrator can start or delete it from the Emenda console.

## Current upload detail

Opening an upload checks its current processing state. The detail opens after the server confirms the record is available. List polling observes active uploads and checks the open upload for work submitted in another session. Review controls use fresh, bound item state. Portals advertising `canReadReviewBatch` read the current items once per upload through Emenda's by-upload route and project only the authorized question IDs, item IDs, review status and root cause. Individual item reads remain available for retry and after a review. Crop previews and original galleries load when they enter view. Multi-part strips fetch visible thumbnails and reuse the selected preview. Collapsed questions issue no crop requests.

Opening an upload shows its current recognition result and the questions the caller can access. Both portals omit extraction history. A failed learner detail includes the upstream attempt count when available. At five total attempts (including the initial run), the learner can ask an Emenda administrator to retry the retained originals. A stale retry conflict refreshes the detail. A crop request pinned to a revision returns 404 if the job has changed. Question edits and confirmations carry the inspected revision so concurrent changes require a fresh read.

When upgrading the portals from a build with a history selector, serve the new frontends before removing the history fields from the BFFs. The new frontends accept either response shape.

## Boundary

This adapter provides the learner's default new-photo workflow through the existing portals. The Mistakes page starts with extraction and no longer mounts the old whole-image uploader; disabled extraction shows an unavailable state without a silent legacy fallback. It does not migrate historical mistakes or Student upload records. The learner owns authorization through Account Mapping; only linked family accounts can open the upload. Emenda owns original images, ordered crops, extraction jobs and mistake content and review history.

Historical Student uploads and the confirmed archive remain readable separately. HTTP 202 acknowledges admission. For a completed detail, the BFF authorizes the full upload and reads Emenda’s GET `/api/intake/extractions/{id}/summary`. It matches the task and revision, sums `groups[].summary.total` for the learner’s entire upload across grades, and joins the summary’s mistake UUIDs to the current question details for images and operations. A failed or inconsistent summary read fails the detail request. Printed question numbers may be absent or repeated.

## Per-question review capabilities

Pending mistakes open expanded. A confirmed mistake collapses to its subject, grade, question number and review status, both on opening the task and after confirmation. Expanding it allows inspection of the original answer, crops, explanation, evidence and saved root cause. Confirmed mistakes can be expanded for inspection and have no editing controls.

Recognized question text starts collapsed on desktop and mobile. **查看题干** reveals the full statement for one question, including its line breaks. The statement disclosure works independently of the answer and solution disclosure. Each upload question card shows judgment evidence and any saved root cause directly. On desktop and mobile, one disclosure starts collapsed and reveals the available student answer, reference answer and solution together. This applies to pending questions and to confirmed questions opened for inspection. Use **修改** for question adjustments. Confirmation preserves the stored cause, including an empty one. Deploy Emenda with the extraction v4 review contract before the Portal BFFs. Opening a record from the confirmed archive displays the solution immediately.

Both archive detail endpoints project the authorized item's statement, original answer, reference answer, evidence, explanation, optional reviewed cause and knowledge points. Conversation records can also show earlier attempts and analysis matching the current evidence hash. The archive distinguishes automatic conversation collection from confirmation. When a worksheet still exists, an optional bounded read matches the job, student, question, subject and item before adding the worksheet outcome. A missing worksheet leaves the saved recap readable with no inferred outcome. The archive list does not fetch worksheets.

Once the review write succeeds, the question immediately shows its confirmed status. If the subsequent detail read fails, the collapsed card keeps that status and offers a retry beside the question. Retrying reads only that question and clears the message when the read succeeds.

The **上传记录** list displays recognition status and opens the result. The list needs no per-upload mistake or summary lookup. The learner sees whole-upload totals. Individual confirmation changes the item state independently of the recognition counts.

The learner’s task list previews the first original in upload order using its authenticated thumbnail. If the task has no original or the thumbnail cannot be loaded, the card shows the worksheet icon.

Opening an authorized upload record displays its first original beside the recognized
questions on desktop, or above them on phones. Thumbnails and arrows switch pages in
upload order. A magnifier marks the original page preview. Tapping either a page or a question crop, or activating it with the keyboard, opens the shared zoom and pan viewer.
The gallery loads a 400px image for the selected page and 200px thumbnails for the visible strip. Enlarging a page or crop opens the 800px preview. Reading the original requires a second action in the viewer.

The learner portal opens each extraction task in the Mistakes page content area. The back button returns to the upload list. On wider screens, review cards use the main column and the original pages sit in a compact side panel. Where a card has enough width, its question and crop appear beside the answer comparison and analysis. On phones the card stacks these sections, with a small crop preview beside its page controls and the original pages after the questions. The original-page count in the header jumps to the gallery. Selecting a preview opens the zoom viewer.

The **修改** button on a pending mistake (an incorrect answer, or a question the AI could not judge) expands a natural-language field below its heading. A separate **重新分析** button in the result summary expands a field for the entire completed upload, including uploads with originals and zero recognized questions. A hint can identify continuation pages, provide grading context or point out a missed question. After Emenda accepts the instruction, the detail closes and the original upload card shows background progress. Admission errors leave the detail and draft open. The summary exposes total, incorrect, uncertain, requested and collected. Collected counts current cards once; incorrect counts only incorrect judgments. Each incorrect answer, uncertain answer and correct answer collected on request counts once. Confirmation keeps the count stable. The adapter reads the collection flag on the question draft and accepts the earlier view-level flag. Confirming a requested correct answer adds it to the same confirmed archive while preserving its original outcome. Only one editor or confirmation can be open at once. Collapsing an editor preserves its draft within the current detail. Each empty field shows examples for its scope as native placeholder text. Typing hides the examples, clearing the draft restores them, and the whole-upload editor also accepts an empty hint. Unavailable AI actions display **即将开放** with submission disabled.

All pending cards place **移除** on the left and **确认** on the right, regardless of the original judgment. Each opens an inline explanation scoped to that question. Focus starts on **取消**. Only the explicit second action sends the command. Cancelling returns focus to the opener.

A student or family account mapped to the learner may confirm. The first accepted action completes the pending transition. A conflicting reviewer reloads the current record. A saved revision itself never confirms the item.

| Capability | Portal operation and scope |
|---|---|
| `canReadOriginals` | Read an original belonging to the authorized upload. |
| `canAdjustQuestion` | POST `questions/{questionId}/adjust` with the inspected version, request key and an instruction for the selected pending incorrect or uncertain question. |
| `canReanalyze` | POST `extractions/{jobId}/reanalyze` with a task-wide hint, request key and inspected version. |
| `canStart` | POST `extractions/{jobId}/start` for an upload waiting in `AwaitingStart`. |
| `canSupplement` | Reserved for supplemental-photo operations. |

The BFF checks the student, subject and bound mistake, then posts the instruction to Emenda’s extraction v12 `questions/{questionId}/adjustment-requests` endpoint. HTTP 202 must bind the upload, student, question, item and request key. The latest `reanalysisScope` identifies a question or whole-upload correction. Both a single-question adjustment and a whole-upload reanalysis close the detail on admission. During initial recognition, original retry or either correction, the list card is disabled and the portal detail endpoint returns 409. Completion or failure unlocks that upload. Separate uploads remain available. Emenda checks the binding, version and pending status again before publishing under the same lock as confirmation. If confirmation wins, the portal refreshes the card and explains that the edit was discarded. If an edit wins, confirmation from a stale card refreshes the upload and requires a fresh explicit decision. Retrying an unchanged instruction after an uncertain response reuses its request key.

### Removing an incorrectly recognized mistake

**移除** followed by **确定移除** removes a recognized incorrect or uncertain question from the current upload. The action is available only for a linked mistake whose current review status is PendingReview. Both collapsed and expanded confirmed cards are read-only for removal. An unknown or unavailable review status also hides the action. For a voluntarily collected correct answer, the same buttons, endpoint and guards apply. Emenda clears the collection flag and hides the pending item, retaining the recognition result, crops and withdrawal record for analysis. Both kinds of removal decrease the collection count by one while preserving the recognized total. The User Portal exposes the action through `canRemoveMistake`. On success the portal refreshes the open detail in place, releases superseded crop URLs and focuses the next displayed question, the preceding question at the end, or the summary for an empty list. Confirmation focuses the collapsed question. The detail scrolls only as far as needed to reveal an offscreen target.

The portal command is `POST /api/emenda/extractions/{jobId}/questions/{questionId}/remove-mistake` with `expectedVersion`. After verifying the student, subject, job status, outcome and version, the BFF calls `POST /api/intake/extractions/{jobId}/questions/{questionId}/remove-mistake` with that version, the verified `itemId`, and `expectedReviewStatus: 1` (PendingReview). The BFF rereads the bound mistake before forwarding. Emenda checks the binding, version and pending status atomically with withdrawal and retains the evidence. A concurrent confirmation that wins returns a conflict to the withdrawal caller.

Ruoyu requires HTTP 200 with `{success:true,data:{jobId,studentId,questionId,itemId,version,cleanupComplete:true}}`, where the version is the expected version plus one. The portal closes the detail and removes the upload immediately on `jobArchived:true` or the legacy `jobDeleted:true`. Otherwise it refreshes the current detail. Confirmed mistake book images use the item image endpoint independently of the archived upload. The portal also projects v15 extraction crop links onto that same protected item route, validating the bound item and image index. Legacy extraction links keep their versioned route.

### Emenda contract required for task reanalysis

The portal sends `POST /api/emenda/extractions/{jobId}/reanalyze?studentId=...` with `expectedVersion`, `requestKey` and a trimmed `instruction` of 0–2000 characters. The BFF verifies the student, completed task and original pages, then forwards the same fields and its own `allowedSubjects` to `POST /api/intake/extractions/{jobId}/reanalysis-requests`. Deploy the queue-capable Emenda before enabling this capability.

Emenda reads the original pages with only the current optional hint. A fresh result replaces unconfirmed questions in authorized subjects. Confirmed records survive even when omitted, and a previously removed question can return as pending. Serialize against removal and confirmation. An identical retry returns the original receipt. A new request on stale input returns 409. After durable admission return HTTP 202 with `{success:true,data:{jobId,studentId,requestKey,status}}`. The upload exposes `reanalysisStatus` (Queued, Running, Succeeded or Failed). A failed background run preserves the previous result. A no-op retains the inspected version; a change increments it once. The portal presents the current result.

The portals apply no per-upload question-count limit when reading an extraction or consuming AI suggestions. This includes a record with more than 32 recognized questions. End-to-end support for longer worksheets requires a compatible Emenda and analyzer release as tracked in [Emenda issue 22](https://github.com/philfanzhou/Emenda/issues/22).

## Configuration and deployment

Each participating BFF has the same independent section:

| Configuration | Required when enabled | Meaning |
|---|---|---|
| `EmendaService__Enabled` | No, defaults false | Enable only after paired upstream acceptance |
| `EmendaService__BaseUrl` | Yes | Explicit operator-owned Emenda origin/base URL, not the old Mistake URL |
| `EmendaService__ApiKey` | Yes | Backend-only `X-Emenda-Api-Key`; inject through deployment secrets |
| `EmendaService__TaskReanalysisEnabled` | User Portal defaults to true | Set false to disable while running an earlier Emenda. |
| `EmendaService__StudentAssertionPrivateKeyPath` | For learner uploads and exam collection reads in both portals | Readable, backend-only RSA private PEM file (2048 bits or stronger), mounted read-only; never send it or a signed assertion to the browser. Staff clients that only read mistake items can omit signing configuration. |
| `EmendaService__StudentAssertionIssuer`, `EmendaService__StudentAssertionAudience` | With a signing key | Exact values registered in Emenda's caller-bound public-key trust configuration. |
| `EmendaService__CallerName` | With a signing key | The stable caller name resolved by the existing Emenda API key; not a browser-supplied student or account claim. |

No URL/key is returned to the browser. When disabled, options hide the upload controls, the learner sees the unavailable state and business requests return `503 EMENDA_UNAVAILABLE`. Invalid enabled configuration fails startup. Existing Mistake and Student clients are unchanged. The typed client disables redirects, cookies, request logging and automatic retries, applies finite network/body limits, and maps upstream service-auth failures to a dependency error rather than a Portal `401` that logs the user out.

Use a stable authenticated Emenda caller name for the learner portal. Caller names are the upstream source-key/list namespace, not a student or tenant boundary. Separate backend keys may resolve to that caller only if configured by the operator. Keep the target database and private bucket dedicated; do not point this adapter at a historical platform database as an implicit cutover.

The mistake book admits 1–30 ordered pages as one job. The browser reads GET `/api/students/{student}/worksheet-pages/policy` once per batch. The BFF returns the Emenda v21 limits capped at its 15 MiB request ceiling. The packaged ingress allows 50 MiB. For a smaller external proxy limit, set `WorksheetUpload:IngressMaxBytes` to its effective byte ceiling on the User Portal API. The uploader sends compliant pages unchanged, attempts oriented resizing when needed, uses the raw-page fallback within input limits, keeps successful receipts for a manual retry, then posts the ordered page IDs. Exam archives accept up to 60 pages. Emenda can read the authorized originals independently for analysis.

Deployment order: Emenda with the versioned extraction contract (`emenda-extraction-v16` or later for manual start), `questionNumber` support and the conditional extraction review endpoint, its configured real StructaDoc/AI Tutor dependencies, BFFs with explicit secrets, then portal frontend. Keep `MistakeService:Url` unchanged. Disabling the new section does not delete retained jobs, originals or mistakes. Existing Student upload/returned-record and old mistake counts remain separate.

### Signed images-only admission

Learner uploads require Emenda's signed `POST /api/intake/extractions/images` contract (rc.13 or a verified compatible successor). The BFF always adds `?start=manual`, which requires `emenda-extraction-v16`. An earlier Emenda ignores the query and queues the task immediately, and the Portal reports its missing `/start` route as 503 `EMENDA_START_UNAVAILABLE`, so deploy Emenda before the Portal. The Portal still accepts the selected `studentId`, resolves its canonical identity through the authenticated account's current Student mapping, then signs only that authorized identity. The browser sends the selected student and ordered page IDs to the BFF; the BFF forwards the page manifest, with its existing API key and a server-generated `X-Emenda-Student-Assertion`. Grade is inferred by Emenda, not taken from the learner profile. No browser `grade`, `sourceKey`, identity assertion or signing material is accepted or forwarded.

The RS256 assertion uses `typ=emenda-student-assertion+jwt`, integer `iat`/`exp` with a 60-second lifetime, and exact configured issuer/audience/caller, trusted student `sub`, purpose `worksheet-images-upload` and route `/api/intake/extractions/images`. Emenda selects the public verification key from the authenticated API-key caller before verifying the assertion. Provision a dedicated test key pair outside Git: the private PEM stays with User API, and Emenda receives only its public PEM under `Emenda__Security__PortalStudentAssertions__0__{CallerName,Issuer,Audience,PublicKeyPem}`. Never reuse SignaCore's signing key or the API key as an RSA secret.

Reading [exam archives](MistakeReviewBff.md#teacher-exam-archive) requires an assertion even on GET. Missing signing configuration disables learner upload rather than reverting to the old Emenda route; incomplete or invalid configured signing material fails startup. `start-api.sh` accepts the host file through `EMENDA_STUDENT_ASSERTION_PRIVATE_KEY_FILE` plus `EMENDA_STUDENT_ASSERTION_ISSUER`, `EMENDA_STUDENT_ASSERTION_AUDIENCE` and `EMENDA_CALLER_NAME`, and mounts it at `/run/secrets/emenda-student-assertion.pem` before exposing the container. Existing URL/API-key configuration is unchanged.

After admission, the BFF resolves the returned task ID through the caller-owned job reader and verifies its student before returning the existing Portal job DTO. Same-student ordered content replays the same task; another student produces a separate task. Explicit manual retry preserves the chosen photo bytes/order without a client-generated source key. Content already fenced by deletion returns the upstream deletion outcome rather than creating a replacement job. Deploy provider trust, then the signed BFF and matching frontend; retain the previous image/configuration for paired rollback. This section defines the contract, not proof that a particular environment has completed acceptance.

Images-only jobs report `grade=0` because no learner-profile grade was submitted; per-question content grades remain independent. Portal job/list readers and mistake readers accept `0` as unknown, retaining the `0..12` bound without substituting the Student profile's grade. The admission response is resolved through the task reader before any result is presented as a completed worksheet.

## Portal API

All `/api/emenda/*` routes require normal Portal authentication and are `Cache-Control: no-store`, including auth failures. Student-scoped reads/writes require exactly one authorized `studentId`; no fallback to another/default student. Response envelopes use `{success:true,data:...}` and fixed safe `errorCode` on failure. Arbitrary object paths, upstream URLs, reviewer IDs and caller credentials are not accepted from the browser.

| User Portal route under `/api/emenda` | Behavior |
|---|---|
| `GET /options` | Enabled, upload/review and revision capabilities |
| `GET /extractions?studentId=&page=` | Upstream page of at most 20; with upstream `hasMore` preserved |
| `POST /extractions` | JSON `{pages:[...]}` with studentId in the query. Verifies Account Mapping and signs the canonical student. Grade and content identity derive in Emenda. |
| `GET /extractions/{job}?studentId=` | Check returned job student against the already-authorized student. A job waiting in `AwaitingStart` returns 409 `EMENDA_NOT_STARTED`; queued or running jobs return 409 `EMENDA_PROCESSING`. |
| `POST /extractions/{job}/start?studentId=` | No body. Checks the job's student, then forwards to Emenda `POST /api/intake/extractions/{job}/start` and verifies that the returned job and student match. Returns the job as `Queued`, or unchanged when it had already started. A job still storing its originals returns 409. |
| `POST /extractions/{job}/retry?studentId=` | Explicit `{requestKey:UUID}` without an instruction. Close detail on successful admission and refresh the same upload in the list |
| `GET /extractions/{job}/sources/{source}?studentId=&size=` | Retained original, byte length and SHA-256 checked; `size=medium/small/thumbnail` returns a bounded JPEG variant after the same checks |
| `GET /extractions/{job}/questions/{question}/images/{version}/{index}?studentId=&size=` | Current revision, question membership and student ownership checked before bytes. Full PNGs use digest verification. Part indexes start at 0. |
| `GET /extractions/{job}/reviews?studentId=&version=` | Current review items keyed by question ID. Student, subject, source and item bindings are verified. Stale versions return 409. |
| `GET /extractions/{job}/questions/{question}/mistake?studentId=` | Current item via task-owned ItemId, with matching student, question, subject and `extract:{job}` source |
| `POST /extractions/{job}/questions/{question}/review?studentId=` | `{expectedVersion,reviewStatus:2}`; current positive inspected version required; reviewer derives from authenticated claims (maximum 36 characters), item/subject binding derives from the task; pending-only confirmation, with jobArchived on the final receipt |

Page receipts come from `PUT /api/students/{student}/worksheet-pages`. Emenda v19 issues and resolves these IDs in its own worksheet registry. The portal signs collection operations with the existing Emenda student assertion key. Legacy multipart admission remains available for rollout. Admission and mutation errors never become successful empty records. Images are proxied as authenticated same-origin bytes, not redirected to raw object paths.

Review rejection updates standalone Emenda state only. It does not create a Student returned-upload record or silently resubmit to the old pipeline. Single-question saves use the caller revision API. Administrative endpoints and their sessions remain separate.

Review writes use upstream `/api/intake/extractions/{job}/questions/{question}/review`, including the inspected version and bound item UUID. Emenda serializes the version check and domain write under the same job lock as administrator revisions; a revision racing the BFF preflight returns a conflict instead of confirming unseen content. The legacy lifecycle review route refuses extraction-generated items. Completed or rejected items cannot be reviewed again until a content revision explicitly returns them to pending review.

## UI and isolation

The student switcher selects one linked student. Open an upload in Processing to review its questions. The User Portal refreshes active uploads and offers a retry when the read fails.

The learner’s Mistakes page uses the existing Processing cards for extractions and historical uploads; the confirmed archive follows. Extraction cards open the shared per-question workspace. Current pending items offer confirmation according to the BFF capability. Legacy rejection receipts remain readable but do not create supplement requests.

Student/account/session changes and component disposal cancel requests, invalidate late JSON/body/finally results, stop read polling and revoke generated object URLs. A pending write is never replayed by polling or a network retry. A manually repeated unchanged upload preserves the frozen photo bytes and order; Emenda derives its content identity within the authorized student. Service secrets stay server-side. Model text and labels render as plain text.

Per-question item read sequences also reject older refreshes within the same open detail; starting a write invalidates outstanding reads. This prevents a late pre-write reload from restoring stale review status or root-cause draft after the saved state has been refreshed.

## Verification

Run `node tests/frontend/mistake-recap.browser.cjs` to confirm a question and open the saved recap in both portals at phone and desktop sizes. Set `EMENDA_SCREENSHOT_DIR` to capture the eight views.

After building both active Portal frontends, run `node tests/frontend/emenda-adjustments.browser.cjs` with Playwright and Chromium available. The loopback test opens learner sessions at desktop and phone sizes. It checks action positions, ordered crop selection, task and question inline editors, disabled submission, and cancellation of both card decisions without a write. Optional screenshots can be saved by setting `EMENDA_SCREENSHOT_DIR`. Deployed endpoint verification requires a paired environment.

Tests exercise the adapter rather than source-string wiring:

- Client protocol/config/error/privacy and bounded byte/JSON checks in `src/ruoyu.common/test/Ruoyu.Study.MistakeBff.HttpClients.Tests/Emenda*`.
- Teacher task-route isolation in `src/teacher_portal/backend/Tests/MistakePortalBoundaryTests.cs`.
- Learner ownership, authoritative upload identity/grade, crop membership/digest and review boundaries in `src/user_portal/backend/Tests/EmendaBoundaryTests.cs` and `EmendaHttpBoundaryTests.cs`.
- Shared UI request lifecycle and behavior in `tests/frontend/emenda*.cjs`; actual touched portal builds and desktop/mobile browser verification are also required.

Run `node tests/frontend/emenda-confirm-flow.browser.cjs` with Playwright available to exercise mobile saves, returned focus, family-session confirmation and both publication orders when confirmation overlaps a single-question edit. Set `EMENDA_SCREENSHOT_DIR` for per-portal images. Run the relevant .NET tests with `--filter FullyQualifiedName~Emenda`, both active portals’ frontend `npm run build` commands and the focused Node tests. The backend tests' HTTP dependencies are controlled; they do not establish model accuracy or deployment acceptance. A deployed acceptance must traverse a real authenticated Portal, the current Student mapping and staff/subject facts, configured Emenda, and its real layout/model/S3/database dependencies. No production cutover is implied by a local build or fixture pass.

> Historical implementation record from before the Assistant Portal was retired.

### Local verification, 2026-11-17

- Focused .NET tests passed: 64 client transport/config/privacy cases, 7 staff boundary cases and 12 learner controller/HTTP boundary cases. The HTTP host checks anonymous rejection/no-store and authenticated multipart admission with canonical Student grade and ordered files. Dependencies are controlled, not deployed services.
- `node --test tests/frontend/emenda-workspace.test.cjs` passed all 13 behavioral cases, including late-response isolation and manual idempotency-key retention. `npm run build` passed for learner, teacher and assistant. Teacher and assistant backend Release builds passed with zero warnings/errors; the final learner test build and shared libraries emitted no warnings.
- Ego Lite opened all three real production frontend builds against the loopback `emenda-fixture.cjs`. Browser checks exercised literal HTML-looking and missing question labels, loaded ordered blob crops, read-only historical snapshots, teacher rejection validation/rejection/confirmation, assistant confirmation, learner explicit self-assessment and refreshed practice history, and multipart admission labeled as pending recognition. A single failed crop could be retried without reloading the other failed parts. Switching students cleared tasks/details/images; disabled options hid all three workspaces after capability discovery completed.
- Desktop and 375px screenshots were inspected. All three narrow layouts had document width equal to viewport width (375px), with ordered parts kept in a single column. Fixture request evidence showed authenticated Emenda requests and no duplicate `/teacher/` or `/assistant/` API prefixes.
- Before publication, the adapter was applied as an isolated commit onto current remote `master` (`461dd9bd`), excluding unrelated AI Tutor development commits. Main's existing console registration, Mistake API-key wiring and navigation badge behavior were retained. Revalidation passed 64 client, 7 staff and 14 learner tests (85 total), all 13 UI behavioral tests, all three frontend builds and both staff backend Release builds. The teacher workspace explicitly obtains `apiFetch` from the existing auth composable; this was checked by its full type-check/build. The desktop/mobile browser run above predates this main-branch integration.
- Pre-merge review corrections passed 64 client, 10 staff and 14 learner tests (88 total), all 20 UI behavioral/fixture tests, all three frontend builds and both staff backend Release builds without compiler warnings. Added cases cover inspected-version binding, a revision after the BFF preflight, terminal-review refusal, reviewer schema limits and competing same-detail item/history responses. The earlier synthetic browser sequence allowed reject-then-confirm on one item; that fixture behavior was incorrect and is now rejected by both the real HTTP and fixture regressions. No fresh browser run is claimed for this final pending-only control change.
- No production configuration, real student records or deployed credentials were changed. No deployment, real model/layout extraction, live upstream image integrity or production staff authorization acceptance is claimed. Those remain paired-environment acceptance steps, not outcomes of the synthetic browser fixture.
