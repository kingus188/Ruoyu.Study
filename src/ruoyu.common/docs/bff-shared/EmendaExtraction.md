# Standalone Emenda worksheet extraction

Both portals display each question’s recognized subject and grade next to its printed number. The optional `question.grade` comes from Emenda. When absent, the card shows **年级未识别**.

## 显示尺寸（Emenda mistake-http-v6 / emenda-extraction-v2 增量，2026-11-25）

界面上显示小图的地方都读 Emenda 的缩略图，只有放大查看和框选编辑才读原图。尺寸只有 `full`（默认，`large`/`original` 为别名）、`medium`（800px）、`small`（400px）和 `thumbnail`（200px）四种，其他值在门户直接返回 400，不会请求 Emenda。

| 位置 | 尺寸 |
|---|---|
| 错题列表卡片、审核队列卡片、纠偏首张题图、改框前对比图 | `small` |
| Worksheet crop strip | Reuse the selected preview. Load `small` for other visible parts. |
| Original page strip | Reuse the loaded preview, otherwise load `thumbnail`. |
| Selected worksheet crop, original page, mistake detail or correction preview | `medium` |
| AI 学习对话错题来源、点开大图（原图查看器、题图灯箱、错题大图预览）、框选编辑器、区域 AI 分析 | `full` |

- 切题和对话错题的图片统一走 `GET /api/mistake/{itemId}/images/{index}?studentId=&size=`。BFF 校验学生（教师端还校验学科）后，调用 Emenda 的 `GET /api/mistakes/{id}/images/{index}?size=`；旧错题仍走 `/api/image?path=&size=`。
- `/api/emenda/extractions/.../sources/{source}` 和 `.../images/{version}/{index}` 新增 `size`。`full` 继续做长度与 SHA-256 校验；缩略图没有记录摘要，BFF 校验类型为 JPEG、JPEG 文件头和 4 MiB 上限，读取前的学生/学科/版本检查不变。
- 门户不提供删除上传记录。删除任务只由 Emenda 管理员（管理页）或获授 `canOperateExtractions` 的运维调用方执行：已确认错题保留归档，裁图和缩略图继续按原错题 ID 读取；其余错题、原图、补图、裁图及全部缩略图由 Emenda 回收。

## 当前 v2 行为（2026-11-22）

Extraction jobs support more than 32 questions.

错题列表从已验证的 `sourceUploadId=extract:{jobId:N}`、`questionId` 和裁图顺序生成 `GET /api/emenda/extractions/{jobId}/questions/{questionId}/images/{index}?studentId=…`。这个不带版本的门户别名每次解析当前版本，继续执行学生关联、教师学科、图片长度与摘要校验；前端使用已有会话读取字节并回收临时 Blob URL，不能使用已禁止的 extraction 对象签名入口。

教师能力响应明确 `canLegacyReanalyze=false`。旧根因重分析入口和活动队列轮询不再展示或请求；当前任务的 AI 建议与逐题纠偏继续使用 v2 工作区。

审核队列在计数与分页前，按当前账户的真实关联学生过滤 extraction 来源，并验证返回条目的学生与上传来源一致；传统审核来源保持既有合同。关联查询失败明确返回 503，不能当作没有学生。当前裁图允许至 64 MiB，独立对话图片继续保持 15 MiB；教师相对部署路径也必须通过带会话的图片读取。

## Current upload detail

Opening a completed upload immediately displays the question numbers and statements from the selected student's upload list while the portal refreshes the detail. The current detail replaces that preview. Review controls use fresh, bound item state. Portals advertising `canReadReviewBatch` read the current items once per upload through Emenda's by-upload route and project only the authorized question IDs, item IDs, review status and root cause. Individual item reads remain available for retry and after a review. Crop previews and original galleries load when they enter view. Multi-part strips fetch visible thumbnails and reuse the selected preview. Collapsed questions issue no crop requests.

Opening an upload shows its current recognition result and the questions the caller can access. Both portals omit extraction history and attempt counts from job responses. A crop request pinned to a revision returns 404 if the job has changed. Question edits and confirmations carry the inspected revision so concurrent changes require a fresh read.

When upgrading the portals from a build with a history selector, serve the new frontends before removing the history fields from the BFFs. The new frontends accept either response shape.

## Boundary

This adapter provides the learner's default new-photo workflow through the existing portals. The Mistakes page starts with extraction and no longer mounts the old whole-image uploader; disabled extraction shows an unavailable state without a silent legacy fallback. It does not migrate historical mistakes or Student upload records. The learner owns authorization through Account Mapping; teachers additionally need active staff enrollment, a linked student and a recognized question in an assigned subject to open the upload. Emenda owns original images, ordered crops, extraction jobs and mistake content and review history.

Historical Student uploads and the confirmed archive remain readable separately. HTTP 202 acknowledges admission. For a completed detail, the BFF authorizes the full upload and reads Emenda’s GET `/api/intake/extractions/{id}/summary`. It matches the task and revision, sums `groups[].summary.total` for the learner’s entire upload or the teacher’s assigned subjects across grades, and joins the summary’s mistake UUIDs to the current question details for images and operations. A failed or inconsistent summary read fails the detail request. Printed question numbers may be absent or repeated.

## Per-question review capabilities

Pending mistakes open expanded. A confirmed mistake collapses to its subject, grade, question number, statement preview and review status, both on opening the task and after confirmation. Expanding it allows inspection of the original answer, crops, explanation, evidence and saved root cause. Confirmed mistakes can be expanded for inspection and have no editing controls.

Pending cards put the original and reference answers together above the judgment evidence. A saved root cause appears directly on the card. The solution expands separately. Use **修改** for question adjustments. Confirmation preserves the stored cause, including an empty one. Deploy Emenda with the extraction v4 review contract before the Portal BFFs. The teacher summary counts pending items only in assigned subjects and only after their statuses are available. Expanding a confirmed card or opening the archive displays the solution immediately.

Both archive detail endpoints project the authorized item's statement, original answer, reference answer, evidence, explanation, optional reviewed cause and knowledge points. Conversation records can also show earlier attempts and analysis matching the current evidence hash. The archive distinguishes automatic conversation collection from confirmation. When a worksheet still exists, an optional bounded read matches the job, student, question, subject and item before adding the worksheet outcome. A missing worksheet leaves the saved recap readable with no inferred outcome. The archive list does not fetch worksheets.

Once the review write succeeds, the question immediately shows its confirmed status. If the subsequent detail read fails, the collapsed card keeps that status and offers a retry beside the question. Retrying reads only that question and clears the message when the read succeeds.

The **上传记录** list displays recognition status and opens the result. The list needs no per-upload mistake or summary lookup. The learner sees whole-upload totals. Teachers see recognized, collected and pending counts for their assigned subjects. The BFF applies that scope to list and detail question payloads, individual item reads, crop reads and review actions. Individual confirmation changes the item state independently of the recognition counts.

Both portals' task lists preview the first original in upload order using its authenticated thumbnail. If the task has no original or the thumbnail cannot be loaded, the card shows the worksheet icon.

Opening an authorized upload record displays its first original beside the recognized
questions on desktop, or above them on phones. Thumbnails and arrows switch pages in
upload order. A magnifier marks the original and question crop previews. Tapping the image or activating its button with the keyboard opens the shared zoom and pan viewer.
The gallery loads a medium image for the selected page and thumbnails for its visible
three-page strip, reusing any available medium image for its thumbnail. While a page preview loads, the gallery shows its cached thumbnail when available. Both the gallery and the AI reference panel label this as preview loading. Enlarging a page or crop requests the original. If that request fails,
the portal shows an error and the learner can tap the image to retry. Staff original-image access is controlled by the portal authorization boundary.

The learner and teacher portals open the upload record in a dialog. Each mistake card shows its evidence, answer comparison and solution with the confirmed-record gallery. Multi-part crops have selectable thumbnails and open in the shared zoom viewer. Narrow screens show the mistakes immediately below the summary, with the original pages after the list. On desktop the originals appear beside the mistakes or alone when the result is empty.

The **修改** button on a pending mistake (an incorrect answer, or a question the AI could not judge) expands a natural-language field below its heading. A separate **重新分析** button in the result summary expands a field for the entire completed upload, including uploads with originals and zero recognized questions. A hint can identify continuation pages, provide grading context or point out a missed question. After **开始分析**, the portal reloads the upload and focuses its summary. The summary exposes total, incorrect, uncertain, requested and collected. Collected counts current cards once; incorrect counts only incorrect judgments. Each incorrect answer, uncertain answer and correct answer collected on request counts once. Confirmation keeps the count stable. The adapter reads the collection flag on the question draft and accepts the earlier view-level flag. Confirming a requested correct answer adds it to the same confirmed archive while preserving its original outcome. Only one editor or confirmation can be open at once. Collapsing an editor preserves its draft within the current detail. Each empty field shows examples for its scope as native placeholder text. Typing hides the examples, clearing the draft restores them, and only user input can be submitted. Unavailable AI actions display **即将开放** with submission disabled.

All pending cards place **移除** on the left and **确认** on the right, regardless of the original judgment. Each opens an inline explanation scoped to that question. Focus starts on **取消**. Only the explicit second action sends the command. Cancelling returns focus to the opener.

A mapped learner, an enrolled teacher, or an enrolled assistant with the linked student and assigned subject may confirm. The first accepted action completes the pending transition. A conflicting reviewer reloads the current record. A saved revision itself never confirms the item.

| Capability | Portal operation and scope |
|---|---|
| `canReadOriginals` | Read an original belonging to the authorized upload. When the linked student's upload contains a question in an assigned subject, staff can read every original in upload order. Question content and crops require the question itself to match an assigned subject. Jobs without a matching recognized subject are excluded from the staff list and direct reads. |
| `canAdjustQuestion` | POST `questions/{questionId}/adjust` with the inspected version, request key and an instruction for the selected pending incorrect or uncertain question. |
| `canReanalyze` | POST `extractions/{jobId}/reanalyze` with a task-wide hint, request key and inspected version. |
| `canAddMistake` | Legacy client compatibility. POST `extractions/{jobId}/add-mistake` with a request key and an instruction of 1–2000 characters after trimming. |
| `canAnalyzeRegion` | POST `analyze-region` with the version, region, existing question ID, and an upright JPEG preview of the source page bounded to 1400 pixels on its longest side. The BFF authorizes the job, subject and source, supplies the trusted grade and forwards a single page and region hint to AI Tutor. It selects the overlapping prediction with greatest intersection-over-union within the allowed subject. No match, an error or generation alone produces no write. |
| `canSupplement` | Reserved for supplemental-photo operations. |

The BFF checks the student, subject and bound mistake, then adds the verified item ID to the instruction sent to Emenda’s single-question adjustment endpoint. Emenda checks the binding, version and pending status again before publishing under the same lock as confirmation. If confirmation wins, the portal refreshes the card and explains that the edit was discarded. If an edit wins, confirmation from a stale card refreshes the upload and requires a fresh explicit decision. Retrying an unchanged instruction after an uncertain response reuses its request key.

### Removing an incorrectly recognized mistake

**移除** followed by **确定移除** removes a recognized incorrect or uncertain question from the current upload. The action is available only for a linked mistake whose current review status is PendingReview. Both collapsed and expanded confirmed cards are read-only for removal. An unknown or unavailable review status also hides the action. For a voluntarily collected correct answer, the same buttons, endpoint and guards apply. Emenda clears the collection flag, linked pending item and its crops, and retains the recognized question, answer and source regions. Both kinds of removal decrease the collection count by one while preserving the recognized total. Both portals expose the action through `canRemoveMistake`. On success the portal refreshes the upload, releases cached image URLs and moves focus to a remaining question or the summary.

The portal command is `POST /api/emenda/extractions/{jobId}/questions/{questionId}/remove-mistake` with `expectedVersion`. After verifying the student, subject, job status, outcome and version, the BFF calls `POST /api/intake/extractions/{jobId}/questions/{questionId}/remove-mistake` with that version, the verified `itemId`, and `expectedReviewStatus: 1` (PendingReview). The BFF rereads the bound mistake before forwarding. Emenda must atomically check the job, student, item, version and pending status when deleting, serialized against confirmation. If confirmation wins, return 409 and preserve the item, crops and all downstream records; cleanup may run only for a successful removal. Removal must clear the linked mistake and exclusively owned resources, including all crops, derived display sizes and question-specific supplementary files. Shared originals and other questions must stay accessible. Repeat or concurrent calls must be safe, and incomplete storage cleanup must be recoverable.

Ruoyu requires HTTP 200 with `{success:true,data:{jobId,studentId,questionId,itemId,version,cleanupComplete:true}}`, where the version is the expected version plus one. The updated extraction must already be readable without the removed question. An accepted cleanup job or an incomplete receipt leaves the portal action unsuccessful. This endpoint requires upstream implementation in Emenda.

### Emenda contract required for task reanalysis

The portal sends `POST /api/emenda/extractions/{jobId}/reanalyze?studentId=...` with `expectedVersion`, `requestKey` and a trimmed `instruction` of 1–2000 characters. The BFF verifies the student, completed task and original pages, then forwards the same fields and its own `allowedSubjects` to `POST /api/intake/extractions/{jobId}/reanalyze`. This capability defaults off pending upstream implementation.

Emenda must combine the original pages, current extraction and hint within that same task. Apply changes only to eligible pending questions and newly recognized items in the authorized subjects. Preserve confirmed records, shared originals, and identifiers for existing questions. An earlier removal still permits recognition from the retained originals and creation of one pending mistake, as specified in [Emenda issue 55](https://github.com/philfanzhou/Emenda/issues/55). Serialize against removal and confirmation. An identical retry returns the original receipt. A new request on stale input returns 409. Return HTTP 200 with `{success:true,data:{jobId,studentId,requestKey,version}}` once the result is readable. A no-op retains the inspected version; a change increments it once. The portal presents the current result.

### Compatibility contract for adding a single mistake

Ruoyu calls `POST /api/intake/extractions/{jobId}/add-mistake` with `instruction`, `requestKey` and a server-derived `allowedSubjects` array. The request identifies the original pages through the job ID. Emenda must enforce the subject scope before writing, keep existing questions intact, and resolve an already collected question to its existing item. The same request key and instruction must replay the same result, including after a lost response. A matching recognized question retains its UUID and actual grading outcome. A newly collected correct question must have `includedByRequest: true` on its question view, an item ID and ordered crops.

Ruoyu requires HTTP 200 with `{success:true,data:{jobId,studentId,requestKey,questionId,itemId,subject}}` after persistence. The receipt must match the caller’s job, student, request and permitted subject. An ambiguous instruction returns 422 so the user can clarify. When the upstream endpoint is unavailable, the portal keeps the text for retry. This contract requires an Emenda implementation before the workflow can operate against the live service.

The portals apply no per-upload question-count limit when reading an extraction, consuming AI suggestions or saving a missing question. This includes saving question 33 on a record with 32 recognized questions. End-to-end support for longer worksheets requires a compatible Emenda and analyzer release as tracked in [Emenda issue 22](https://github.com/philfanzhou/Emenda/issues/22).

## Configuration and deployment

Each participating BFF has the same independent section:

| Configuration | Required when enabled | Meaning |
|---|---|---|
| `EmendaService__Enabled` | No, defaults false | Enable only after paired upstream acceptance |
| `EmendaService__BaseUrl` | Yes | Explicit operator-owned Emenda origin/base URL, not the old Mistake URL |
| `EmendaService__ApiKey` | Yes | Backend-only `X-Emenda-Api-Key`; inject through deployment secrets |
| `EmendaService__TaskReanalysisEnabled` | Optional, default false | Enable after the task reanalysis endpoint passes paired acceptance. |
| `EmendaService__TutorBaseUrl`, `EmendaService__TutorAnalysisKey` | For regional AI assistance | Configure the trusted AI Tutor origin and its server-only `X-Emenda-Analysis-Key` for `/api/v1/problems/analyze-images`. Manual changes use only Emenda. |
| `EmendaService__StudentAssertionPrivateKeyPath` | For learner uploads | Readable, backend-only RSA private PEM file (2048 bits or stronger), mounted read-only; never send it or a signed assertion to the browser. Read-only staff clients may omit signing configuration. |
| `EmendaService__StudentAssertionIssuer`, `EmendaService__StudentAssertionAudience` | With a signing key | Exact values registered in Emenda's caller-bound public-key trust configuration. |
| `EmendaService__CallerName` | With a signing key | The stable caller name resolved by the existing Emenda API key; not a browser-supplied student or account claim. |

No URL/key is returned to the browser. When disabled, options hide the upload controls, the learner sees the unavailable state and business requests return `503 EMENDA_UNAVAILABLE`. Invalid enabled configuration fails startup. Existing Mistake and Student clients are unchanged. The typed client disables redirects, cookies, request logging and automatic retries, applies finite network/body limits, and maps upstream service-auth failures to a dependency error rather than a Portal `401` that logs the user out.

Use the **same stable authenticated Emenda caller name** for learner and staff credentials that must share jobs. Caller names are the upstream source-key/list namespace, not a student or tenant boundary. Separate backend keys may resolve to that caller only if configured by the operator. Keep the target database and private bucket dedicated; do not point this adapter at a historical platform database as an implicit cutover.

The Ruoyu upload ceiling is 30 ordered photos in one job. Deployment of 10–30 page exams requires a compatible [Emenda release](https://github.com/philfanzhou/Emenda/issues/13) and downstream analyzer. Allow 451 MiB on the extraction POST at any external reverse proxy and provision temporary multipart storage for concurrent uploads. Each image is bounded to 15 MiB. The Portal forwards buffered form files sequentially. Failed or returned Student records can start a new complete-set extraction without changing the historical record.

Deployment order: Emenda with the versioned extraction contract, `questionNumber` support and the conditional extraction review endpoint, its configured real StructaDoc/AI Tutor dependencies, BFFs with explicit secrets, then portal frontend. Keep `MistakeService:Url` unchanged. Disabling the new section does not delete retained jobs, originals or mistakes. Existing Student upload/returned-record and old mistake counts remain separate.

### Signed images-only admission

Learner uploads require Emenda's signed `POST /api/intake/extractions/images` contract (rc.13 or a verified compatible successor). The Portal still accepts the selected `studentId`, resolves its canonical identity through the authenticated account's current Student mapping, then signs only that authorized identity. The browser sends `studentId` and ordered images to the BFF; the BFF forwards **images only**, with its existing API key and a server-generated `X-Emenda-Student-Assertion`. Grade is inferred by Emenda, not taken from the learner profile. No browser `grade`, `sourceKey`, identity assertion or signing material is accepted or forwarded.

The RS256 assertion uses `typ=emenda-student-assertion+jwt`, integer `iat`/`exp` with a 60-second lifetime, and exact configured issuer/audience/caller, trusted student `sub`, purpose `worksheet-images-upload` and route `/api/intake/extractions/images`. Emenda selects the public verification key from the authenticated API-key caller before verifying the assertion. Provision a dedicated test key pair outside Git: the private PEM stays with User API, and Emenda receives only its public PEM under `Emenda__Security__PortalStudentAssertions__0__{CallerName,Issuer,Audience,PublicKeyPem}`. Never reuse SignaCore's signing key or the API key as an RSA secret.

Read-only BFFs need no private key. Missing signing configuration disables learner upload rather than reverting to the old Emenda route; incomplete or invalid configured signing material fails startup. `start-api.sh` accepts the host file through `EMENDA_STUDENT_ASSERTION_PRIVATE_KEY_FILE` plus `EMENDA_STUDENT_ASSERTION_ISSUER`, `EMENDA_STUDENT_ASSERTION_AUDIENCE` and `EMENDA_CALLER_NAME`, and mounts it at `/run/secrets/emenda-student-assertion.pem` before exposing the container. Existing URL/API-key configuration is unchanged.

After admission, the BFF resolves the returned task ID through the caller-owned job reader and verifies its student before returning the existing Portal job DTO. Same-student ordered content replays the same task; another student produces a separate task. Explicit manual retry preserves the chosen photo bytes/order without a client-generated source key. Content already fenced by deletion returns the upstream deletion outcome rather than creating a replacement job. Deploy provider trust, then the signed BFF and matching frontend; retain the previous image/configuration for paired rollback. This section defines the contract, not proof that a particular environment has completed acceptance.

Images-only jobs report `grade=0` because no learner-profile grade was submitted; per-question content grades remain independent. Portal job/list readers and mistake readers accept `0` as unknown, retaining the `0..12` bound without substituting the Student profile's grade. The admission response is resolved through the task reader before any result is presented as a completed worksheet.

## Portal API

All `/api/emenda/*` routes require normal Portal authentication and are `Cache-Control: no-store`, including auth failures. Student-scoped reads/writes require exactly one authorized `studentId`; no fallback to another/default student. Response envelopes use `{success:true,data:...}` and fixed safe `errorCode` on failure. Arbitrary object paths, upstream URLs, reviewer IDs and caller credentials are not accepted from the browser.

| Route under `/api/emenda` | Learner | Staff | Behavior |
|---|---|---|---|
| `GET /options` | Yes | Yes | Enabled, upload/review, revision, regional AI capabilities and staff subject IDs |
| `GET /extractions?studentId=&page=` | Yes | Yes | Upstream page of at most 20; staff jobs filtered by recognized subject overlap and questions filtered to assigned subjects, with upstream `hasMore` preserved |
| `POST /extractions` | Yes | No | Multipart `studentId` and ordered `images` only; verifies Account Mapping, signs the canonical student and forwards images only. Grade and content identity derive in Emenda. |
| `GET /extractions/{job}?studentId=` | Yes | Yes | Check returned job student against the already-authorized student |
| `POST /extractions/{job}/retry?studentId=` | Yes | No | Explicit `{requestKey:UUID}`, ownership preflight, no automatic replay |
| `GET /extractions/{job}/sources/{source}?studentId=&size=` | Yes | In a visible upload | Retained original, byte length and SHA-256 checked; `size=medium/small/thumbnail` returns a bounded JPEG variant after the same checks |
| `GET /extractions/{job}/questions/{question}/images/{version}/{index}?studentId=&size=` | Yes | Yes | Current revision, question membership and staff assignment to its subject checked before bytes. Full PNGs use digest verification. Part indexes start at 0. |
| `GET /extractions/{job}/reviews?studentId=&version=` | Yes | Assigned subjects | Current review items keyed by question ID. Student, subject, source and item bindings are verified. Stale versions return 409. |
| `GET /extractions/{job}/questions/{question}/mistake?studentId=` | Yes | Yes | Current item via task-owned ItemId, with matching student, question, subject and `extract:{job}` source |
| `POST /extractions/{job}/questions/{question}/review?studentId=` | Confirm only | Yes | `{expectedVersion,reviewStatus:2 or 3,returnReason?}`; current positive inspected version required; reviewer derives from authenticated claims (maximum 36 characters), item/subject binding derives from the task; pending-only transition, rejection reason retained in the review log |

The upload route alone raises the multipart/request budget to `30*15 MiB+65536`; existing 20 MiB upload endpoints are unchanged. Admission and mutation errors never become successful empty records. Images are proxied as authenticated same-origin bytes, not redirected to raw object paths.

Review rejection updates standalone Emenda state only. It does not create a Student returned-upload record or silently resubmit to the old pipeline. Single-question saves use the caller revision API. Administrative endpoints and their sessions remain separate.

Review writes use upstream `/api/intake/extractions/{job}/questions/{question}/review`, including the inspected version and bound item UUID. Emenda serializes the version check and domain write under the same job lock as administrator revisions; a revision racing the BFF preflight returns a conflict instead of confirming unseen content. The legacy lifecycle review route refuses extraction-generated items. Completed or rejected items cannot be reviewed again until a content revision explicitly returns them to pending review.

## UI and isolation

The student switcher selects one linked student. Open an upload in Processing to review its questions. Both portals refresh active uploads and offer a retry when the read fails.

The learner’s Mistakes page uses the existing Processing cards for extractions and historical uploads; the confirmed archive follows. Extraction cards open the shared per-question workspace. Staff can view all original pages of a matching upload and inspect and review candidates in their assigned subjects. Current pending items offer confirmation according to the BFF capability. Legacy rejection receipts remain readable but do not create supplement requests.

Student/account/session changes and component disposal cancel requests, invalidate late JSON/body/finally results, stop bounded read polling and revoke generated object URLs. A pending write is never replayed by polling or a network retry. A manually repeated unchanged upload preserves the frozen photo bytes and order; Emenda derives its content identity within the authorized student. Service secrets stay server-side. Model text and labels render as plain text.

Per-question item read sequences also reject older refreshes within the same open detail; starting a write invalidates outstanding reads. This prevents a late pre-write reload from restoring stale review status or root-cause draft after the saved state has been refreshed.

## Verification

Run `node tests/frontend/mistake-recap.browser.cjs` to confirm a question and open the saved recap in both portals at phone and desktop sizes. Set `EMENDA_SCREENSHOT_DIR` to capture the eight views.

After building both active Portal frontends, run `node tests/frontend/emenda-adjustments.browser.cjs` with Playwright and Chromium available. The loopback test opens learner and teacher roles at desktop and phone sizes. It checks action positions, ordered crop selection, task and question inline editors, disabled submission, and cancellation of both card decisions without a write. Optional screenshots can be saved by setting `EMENDA_SCREENSHOT_DIR`. Deployed endpoint verification requires a paired environment.

Tests exercise the adapter rather than source-string wiring:

- Client protocol/config/error/privacy and bounded byte/JSON checks in `src/ruoyu.common/test/Ruoyu.Study.MistakeBff.HttpClients.Tests/Emenda*`.
- Staff enrollment, linked-student ownership, current subject isolation and review boundaries in `src/ruoyu.common/test/Ruoyu.Study.MistakeReviewBff.Shared.Tests/EmendaReviewBoundaryTests.cs`.
- Learner ownership, authoritative upload identity/grade, crop membership/digest and review boundaries in `src/user_portal/backend/Tests/EmendaBoundaryTests.cs` and `EmendaHttpBoundaryTests.cs`.
- Shared UI request lifecycle and behavior in `tests/frontend/emenda*.cjs`; actual touched portal builds and desktop/mobile browser verification are also required.

Run `node tests/frontend/emenda-confirm-flow.browser.cjs` with Playwright available to exercise mobile saves, returned focus, cross-role confirmation and both publication orders when confirmation overlaps a single-question edit. Set `EMENDA_SCREENSHOT_DIR` for per-portal images. Run the relevant .NET tests with `--filter FullyQualifiedName~Emenda`, both active portals’ frontend `npm run build` commands and the focused Node tests. The backend tests' HTTP dependencies are controlled; they do not establish model accuracy or deployment acceptance. A deployed acceptance must traverse a real authenticated Portal, the current Student mapping and staff/subject facts, configured Emenda, and its real layout/model/S3/database dependencies. No production cutover is implied by a local build or fixture pass.

> Historical implementation record from before the Assistant Portal was retired.

### Local verification, 2026-11-17

- Focused .NET tests passed: 64 client transport/config/privacy cases, 7 staff boundary cases and 12 learner controller/HTTP boundary cases. The HTTP host checks anonymous rejection/no-store and authenticated multipart admission with canonical Student grade and ordered files. Dependencies are controlled, not deployed services.
- `node --test tests/frontend/emenda-workspace.test.cjs` passed all 13 behavioral cases, including late-response isolation and manual idempotency-key retention. `npm run build` passed for learner, teacher and assistant. Teacher and assistant backend Release builds passed with zero warnings/errors; the final learner test build and shared libraries emitted no warnings.
- Ego Lite opened all three real production frontend builds against the loopback `emenda-fixture.cjs`. Browser checks exercised literal HTML-looking and missing question labels, loaded ordered blob crops, read-only historical snapshots, teacher rejection validation/rejection/confirmation, assistant confirmation, learner explicit self-assessment and refreshed practice history, and multipart admission labeled as pending recognition. A single failed crop could be retried without reloading the other failed parts. Switching students cleared tasks/details/images; disabled options hid all three workspaces after capability discovery completed.
- Desktop and 375px screenshots were inspected. All three narrow layouts had document width equal to viewport width (375px), with ordered parts kept in a single column. Fixture request evidence showed authenticated Emenda requests and no duplicate `/teacher/` or `/assistant/` API prefixes.
- Before publication, the adapter was applied as an isolated commit onto current remote `master` (`461dd9bd`), excluding unrelated AI Tutor development commits. Main's existing console registration, Mistake API-key wiring and navigation badge behavior were retained. Revalidation passed 64 client, 7 staff and 14 learner tests (85 total), all 13 UI behavioral tests, all three frontend builds and both staff backend Release builds. The teacher workspace explicitly obtains `apiFetch` from the existing auth composable; this was checked by its full type-check/build. The desktop/mobile browser run above predates this main-branch integration.
- Pre-merge review corrections passed 64 client, 10 staff and 14 learner tests (88 total), all 20 UI behavioral/fixture tests, all three frontend builds and both staff backend Release builds without compiler warnings. Added cases cover inspected-version binding, a revision after the BFF preflight, terminal-review refusal, reviewer schema limits and competing same-detail item/history responses. The earlier synthetic browser sequence allowed reject-then-confirm on one item; that fixture behavior was incorrect and is now rejected by both the real HTTP and fixture regressions. No fresh browser run is claimed for this final pending-only control change.
- No production configuration, real student records or deployed credentials were changed. No deployment, real model/layout extraction, live upstream image integrity or production staff authorization acceptance is claimed. Those remain paired-environment acceptance steps, not outcomes of the synthetic browser fixture.
