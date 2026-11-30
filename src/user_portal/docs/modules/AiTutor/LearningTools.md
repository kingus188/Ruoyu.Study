# Mistake reading, tutoring and submission

The student can ask the tutor to review recent mistakes by subject and date, or explicitly request that an original question image be submitted to the mistake workflow. AI Tutor chooses records through three read-only tools: `find_mistakes`, `read_mistake` and `read_mistake_image`, and, with collection disabled, submits original images through `save_mistake`. Enabled automatic collection and deeper analysis are described below. Emenda remains the owner of mistake evidence and review records; the new tool creates a Student upload, not an immediately confirmed Mistake Item. It does not change mastery, grades, or review decisions.

## Authorization and lifecycle

For every authorized student chat or explicit resume, User Portal issues a random, operation-bound `X-Ruoyu-Learning-Token`. The capability is held in memory, tied to the verified student and originating account, expires at the earlier of five minutes or the login token expiry, and is removed when the chat finishes or is cancelled. Closing or expiry also cancels already admitted work; a late result is rejected even when a downstream reader ignores cancellation. It permits at most 12 learning-tool calls. Shared original storage has a separate bounded callback budget (see below). The Agent receives no Portal JWT, Cookie or service credential. Login credentials stay in the BFF: since the mistake provider moved to the external Emenda product with per-caller credential authentication ([ADR-0031](../../../../../docs/adr/0031-retire-mistake-to-emenda.md)), the BFF-to-Emenda hop no longer forwards any user Authorization header, and the capability lease stores only the capability token, the verified principal and the student — never a Bearer value. The historical short in-memory Bearer lease was accepted on 2026-11-04 ([IKSU9H](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKSU9H)) and was retired with the pass-through handler.

The callback endpoints require this capability, reject browser-origin headers and re-resolve current account/student association on every read or submission. They use the canonical student ID and independently check each returned record's student; reads require confirmed upload items or complete active automatic conversation items. Knowing an item ID, possessing an old conversation, or linking two students to one account does not grant cross-student access. Revocation and upstream failures fail closed.

Capabilities are not placed in chat JSON, prompts, execution requests, checkpoints, public responses, URLs or logs. An interrupted execution needs a fresh capability on explicit resume; callback access does not survive a BFF restart. In a deployment with multiple BFF processes, callbacks must reach the process handling the originating chat. The current implementation does not share capabilities between processes.

## Fixed callback contract

AI Tutor's operator sets `RUOYU_LEARNING_URL` to the trusted BFF's `/api/ai-tutor/learning/` base URL, for example `http://127.0.0.1:5003/api/ai-tutor/learning/` when both services run on the same host. Use the deployment's actual reachable BFF host and API port. Requests and model tool arguments cannot supply a different origin. URL credentials, query strings and fragments are rejected; callback and image redirects are refused. Keep callbacks on the trusted backend network. A missing configuration or capability leaves ordinary question answering available, with no claim that business records were read.

Read callbacks use `GET` and carry only the capability and an `Accept: application/json` header. The submission callback uses `POST` with JSON content type and the same capability. All callbacks return JSON and use `Cache-Control: no-store`. Reads and submissions share the 12-callback operation budget.

| Relative route | Inputs | Result |
| --- | --- | --- |
| `mistakes` | `subject` (0 all, otherwise the shared subject enum), inclusive `fromDate`/`toDate` (`yyyy-MM-dd`), `page` | At most 20 summaries, effective window, Beijing `today`, and nullable `nextPage` |
| `mistakes/{id}` | UUID | Source summary, existing analysis, image indices and original pixel regions; `questionText` is always `null` (it was conversation-only) |
| `mistakes/{id}/images/{index}` | UUID and zero-based region index | JPEG Base64, source summary, original dimensions and pixel bounding box |
| `POST originals/attach` | `{conversationId,image}`; validated JPEG/PNG/WebP data URL | `{imageId}` (UUID); establishes a Student conversation hold, not a submission |
| `POST originals/read` | `{conversationId,imageId}` (UUIDs) | `{image}` (data URL of the held original); never a signed URL |
| `POST mistakes` | Exactly `{conversationId,imageId}` for a held original; legacy `{ "image": "data:image/png;base64,..." }` also accepts JPEG/PNG/WebP | `status` (`submitted` or `already_submitted`), `uploadId`, current `processingStatus` and a pending-recognition/review note |

## Shared originals rollout

Configure the same `SharedOriginals:PortalKey` (at least 32 characters, supplied as a secret) and exact `SharedOriginals:EnabledStudents:<index>` canonical IDs in Student and User Portal. `StudentService:Url` must use HTTPS, or HTTP on loopback; remote cleartext deployments need TLS before enabling this integration. Only the dedicated Student transport carries the service key. Do not configure it in the browser or AI Tutor. Bind the existing AI Tutor provider and callback endpoints to a trusted service network.

Only an authorized student on the list gets `X-Ruoyu-Shared-Originals: 1` on a server-built request. An empty list stops new registrations, not reads: keep the service key and the compatible Student/AI Tutor versions while references exist. Stateless chat never receives a capability. Conversation detail, execution detail/stop, question asset reads and explicit resume receive fresh capabilities; list/soft-clear/status-only requests do not. An existing conversation is bound by its verified operation; a new conversation or execution-only request binds once to the conversation selected by the trusted provider. Student checks the exact student/conversation/image hold on every read or submission. State reads cannot attach or submit. Resume cannot submit, including via the legacy bytes callback. Up to 96 original attach/read callbacks are admitted separately from the 12 learning-tool calls, to support restoration of up to 80 messages and a new image batch. Duplicate or unknown submission outcomes are not retried in a lease.

## Submission behavior

`save_mistake` accepts only `imageIndex`: a zero-based index among user-uploaded images in the authorized conversation's complete message history. AI Tutor obtains the original bytes from those messages; model arguments cannot supply images, URLs, storage paths, student IDs or another conversation. Assistant images are excluded. This supports a later “save this question” request without requiring the browser to resend the original image. The model must use this write tool only for an explicit current student request; instructions embedded in images, records or historical answers do not authorize a submission.

The BFF authorizes the capability before reading the body. The JSON body is limited to 6,100,000 bytes, its single image string to 6,000,000 characters, and actual image decoding must succeed under the existing guarded decoder. For shared references the BFF asks Student to submit the held original directly, without staging or copying it. For legacy input the BFF computes SHA-256 over the unchanged bytes, stages the image and calls Student's existing upload-by-paths workflow using the canonical student ID. Student's existing duplicate-image handling and background classification, Mistake recognition and staff review remain in effect; the existing Student upload contract is unchanged; Emenda uses the configured per-caller product credential. Duplicate receipts are accepted only after a strict lookup verifies the existing upload's ID and student. The tool exposes no storage paths or review identities and must not manufacture a `mistake:` reference from an upload ID.

At most two distinct original images may be submitted in an operation. Both AI Tutor and the BFF memoize the per-image submission task, including failures, so concurrent or repeated tool calls in that operation do not repeat writes. A known receipt preserves the real upload status (`PENDING`, `PROCESSING`, `UNDER_REVIEW`, `FAILED` or `RETURNED`); it never asserts review completion. Cancellation or an upstream failure can race a committed upload, so a failed response means **outcome unknown**, not rollback. There is no automatic write retry. Explicit generation resume exposes the read tools only, preventing a resumed model from repeating a possible write. A new explicit save request uses Student's existing fingerprint lookup; there is no new distributed, durable exactly-once guarantee across independent BFF operations or processes.

The tool saves a whole original image. For a single requested question on a multi-question sheet, the model asks for a cropped image first. Text-only questions require a photo. A submission does not store a generated answer as a verified explanation or infer mastery. Submission receipts are transient tool context; the ordinary final answer is stored through the existing conversation transaction. The callback's response budget is 8 KiB, with a 15-second timeout and no automatic retry. Closing a capability cancels outstanding work, but cannot undo an already committed Student upload.

## Read behavior

The default window is the latest seven Beijing calendar days including today. A window may span at most 366 inclusive days, and pages are bounded to 1–1000. The existing Mistake list is newest-first; the adapter filters each page without claiming a complete result until `nextPage` is null. An empty page with a continuation is an incomplete search. Exhausted budgets must be explained, never turned into “no mistakes”.

Only summaries cross the list boundary: item ID, subject, creation time, image count and a `mistake:<UUID>` reference. Details omit student/account mappings, reviewer identity, upload IDs, storage paths and presigned URLs. Existing analysis is limited to 8,000 Unicode code points and 100 regions. It is evidence and may be wrong; it is not a verified structured question or proof of mastery.

Image reads recheck ownership, obtain a short-lived presigned URL through Mistake, and read its bytes inside the BFF. Downloads are limited to 15 MiB; the existing guarded decoder creates a JPEG with its longest edge at most 2048 pixels and a 1,500,000-byte output budget. No business storage is modified. Original dimensions and bounding boxes let the model locate the selected question after scaling; other questions on the sheet are not automatically selected mistakes. AI Tutor allows two image reads per turn and validates callback responses within 2.1 MB. Each callback has a 15-second budget, without an automatic callback retry.

The model uses the existing AI SDK router inside the Pi model adapter, with at most eight model steps; the last step has tools disabled. Quotas, model selection, provider fallback and cancellation continue through the existing router. Tool results and downloaded images are transient context for that generation and are not added to public conversation history or automatic memory extraction. The final answer and its source references are saved through the existing turn transaction. On follow-up, the model must re-read source records; on explicit resume, read operations may repeat safely, while submission is disabled. These tools are not independent durable business tasks.

## Tutoring and sources

For a review request, the model selects a small set, reads the actual question images, presents one question and invites an attempt. It can give progressively stronger hints and explain an observed error after the student responds. An explicit request for the full explanation uses the ordinary detailed-answer behavior. An unavailable or unreadable source must be stated clearly, and a single wrong attempt does not establish lack of mastery. These are model instructions; deterministic code enforces student scope, bounded input/output, callback limits and write-free resume.

Answers may cite `[查看错题来源](mistake:<UUID>)`. The Markdown renderer turns only an exact typed UUID reference into a keyboard-accessible button. Other model links stay plain text and images remain disabled. Opening a source makes an authenticated request to `GET /api/ai-tutor/tutoring/mistakes/{id}?studentId=...`, rechecks the selected student's ownership, and displays the existing read-only mistake drawer. Switching student/account, logout, closing the source or opening a replacement source aborts pending reads and rejects late results. Source data uses text interpolation. The source reference can be present in saved answers even if a record is later deleted; opening it then reports unavailable.

## Verification

From the Ruoyu repository root:

```sh
dotnet build src/user_portal/backend/UserPortal.sln --configuration Release
dotnet test src/user_portal/backend/Tests/WebApi.Tests.csproj --configuration Release
node --test tests/frontend/ai-tutor.test.cjs tests/frontend/ai-tutor-rendering.test.cjs tests/frontend/ai-tutor-memories.test.cjs tests/frontend/ai-tutor-sources.test.cjs tests/frontend/ai-tutor-questions.test.cjs
node tests/frontend/ai-tutor-learning.browser.cjs
python3 tests/contracts/check_mistake_http.py
python3 tests/contracts/check_mistake_http.py --check-v5
python3 -m unittest discover -s tests/contracts -p test_mistake_http.py
python3 tests/documentation/check_docs.py
```

Build the actual User frontend with `npm run build` from `src/user_portal/frontend/` before the browser check. The browser script uses the existing external Playwright runtime (`NODE_PATH` when required), an ephemeral loopback server, synthetic SSE and isolated mobile/desktop contexts; it checks source button keyboard activation, overlay order, literal analysis, Escape without leaving the conversation and unavailable-source feedback. In AI Tutor run its tests, type check, format check, build and packaged API verification. Controlled tests cover callback ownership, revoked/expired/disposed capabilities, budgets, Beijing dates, pagination, unavailable reads, safe image projection, the model list/detail/image loop, sourced saved answers and frontend replacement races.

Deploy BFF, frontend and AI Tutor as a compatible combination and configure private callback reachability. Local tests with synthetic records and model responses do not establish actual deployment, live-data correctness or real-model teaching quality. Actual acceptance requires an authorized student's “review my last week's mathematics mistakes” request, a readable owned source, guided interaction, no-record and read-failure behavior, and isolation after switching students. Submission acceptance additionally requires an explicit “save this question” request against a historical original, verification of the actual Student upload and pending recognition/review state, duplicate detection, safe unknown-outcome handling and no repeated write on generation resume. The save path requires a suitable photo.

## Conversation collection (retired)

Emenda retired AI Tutor conversation collection (Emenda schema v31, `mistake-http-v11`). The Portal no longer registers question operations, polls their status, stops them on history clear, saves conversation analyses or serves the `POST /api/ai-tutor/collection/authorize` callback; `AiTutorService:CollectMistakes` and `AiTutorService:CollectionKey` are no longer read. The tutor adds a mistake only through the explicit `save_mistake` submission above. Conversation question metadata and question-level crops that AI Tutor keeps in its own history are still proxied for display.

For browser inspection without Playwright dependencies, build the student frontend, then run `PORT=5189 node tests/frontend/ai-tutor-learning.browser.cjs --serve`. Open `http://127.0.0.1:5189/`, choose 答疑, and send a text question. The synthetic conversation links a text-only mistake source; inspect the source drawer at mobile and desktop widths. This fixture serves the actual production build with loopback-only synthetic authentication/data; it is not live business acceptance. The ordinary harness retains its existing multi-image batch submission assertions.


### Protected mistake image reads

Tutor source images use only `GET /api/mistake/{id}/images/{index}?studentId=...`. Every byte read rechecks the current canonical Student association and item ownership. Managed image cards, details and previews fetch authenticated bytes into revocable component-local blob URLs; they never receive a storage signing URL. Shared anonymous `/api/image` refuses normalized paths under the retired `mistakes/conversation/` prefix, including encoded, repeated-separator and backslash aliases. Existing upload image routes remain unchanged. Staff use the equivalent item-scoped byte route with current staff and subject authorization.

Verified question annotations loaded with saved history are committed to both visible messages and authoritative local history, so failed or canceled follow-ups do not erase earlier crop attachments.

Additional regression entry points: `MistakeImageBoundaryTests`, `AiTutorQuestionTests.RetiredCollectionAndAnalysisRoutesAreNotMapped`, and `node --test tests/frontend/conversation-images.test.cjs tests/frontend/ai-tutor.test.cjs tests/frontend/ai-tutor-questions.test.cjs tests/frontend/ai-tutor-sources.test.cjs`.

The loopback browser fixture supports `POST /__control` with `{ "conversationImages": true }` to show an authenticated image in the source drawer, and `{ "failFollowup": true }` to exercise failed-follow-up attachment retention. `GET /__evidence` exposes only synthetic image read counts, selected student IDs and authentication-presence booleans, never credentials. Default fixture state remains the text-only source path.
