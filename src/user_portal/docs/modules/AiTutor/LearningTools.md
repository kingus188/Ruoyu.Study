# Mistake reading and tutoring

This page covers the legacy provider callback protocol. [Current student tutoring](../../Integration/ManagedTutoring.md) sends verified images directly to the answer agent. Studia saves shared originals internally for every authorized student. The callback key and enrollment settings below do not apply to this flow.

Students can review recent confirmed mistakes by subject and date through the read-only tools `find_mistakes`, `read_mistake` and `read_mistake_image`.

## Authorization and lifecycle

For every authorized student chat or explicit resume, User Portal issues a random, operation-bound `X-Ruoyu-Learning-Token`. The capability is held in memory, tied to the verified student and originating account, expires at the earlier of five minutes or the login token expiry, and is removed when the chat finishes or is cancelled. Closing or expiry also cancels already admitted work; a late result is rejected even when a downstream reader ignores cancellation. It permits at most 12 learning-tool callbacks, with a separate budget for conversation originals. The Agent receives no Portal JWT, Cookie or service credential. Login credentials stay in the BFF: since the mistake provider moved to the external Emenda product with per-caller credential authentication ([ADR-0031](../../../../../docs/adr/0031-retire-mistake-to-emenda.md)), the BFF-to-Emenda hop no longer forwards any user Authorization header, and the capability lease stores only the capability token, the verified principal and the student — never a Bearer value. The historical short in-memory Bearer lease was accepted on 2026-11-04 ([IKSU9H](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKSU9H)) and was retired with the pass-through handler.

The callback endpoints require this capability, reject browser-origin headers and re-resolve current account/student association on every callback. They use the canonical student ID and independently check each returned record's student; mistake reads require confirmed items. Knowing an item ID, possessing an old conversation, or linking two students to one account does not grant cross-student access. Revocation and upstream failures fail closed.

Capabilities are not placed in chat JSON, prompts, execution requests, checkpoints, public responses, URLs or logs. An interrupted execution needs a fresh capability on explicit resume; callback access does not survive a BFF restart. In a deployment with multiple BFF processes, callbacks must reach the process handling the originating chat. The current implementation does not share capabilities between processes.

## Fixed callback contract

AI Tutor's operator sets `RUOYU_LEARNING_URL` to the trusted BFF's `/api/ai-tutor/learning/` base URL, for example `http://127.0.0.1:5003/api/ai-tutor/learning/` when both services run on the same host. Use the deployment's actual reachable BFF host and API port. Requests and model tool arguments cannot supply a different origin. URL credentials, query strings and fragments are rejected; callback and image redirects are refused. Keep callbacks on the trusted backend network. A missing configuration or capability leaves ordinary question answering available, with no claim that business records were read.

Mistake callbacks use `GET` with the learning capability and an `Accept: application/json` header. They return JSON with `Cache-Control: no-store` and share the operation budget of 12 callbacks. The former `POST /api/ai-tutor/learning/mistakes` submission callback is retired.

| Relative route | Inputs | Result |
| --- | --- | --- |
| `mistakes` | `subject` (0 all, otherwise the shared subject enum), inclusive `fromDate`/`toDate` (`yyyy-MM-dd`), `page` | At most 20 summaries, effective window, Beijing `today`, and nullable `nextPage` |
| `mistakes/{id}` | UUID | Source summary, existing analysis, image indices and original pixel regions; `questionText` is always `null` (it was conversation-only) |
| `mistakes/{id}/images/{index}` | UUID and zero-based region index | JPEG Base64, source summary, original dimensions and pixel bounding box |

## Conversation originals

`POST originals/attach` accepts exactly `{conversationId,image}` and returns `{imageId}`. The image must be a decodable JPEG, PNG or WebP data URL. Only a new chat turn for an enabled student may attach an original; attachment does not create an upload record or a mistake. `POST originals/read` accepts exactly `{conversationId,imageId}` and returns `{image}` as a data URL, never a storage path or signed URL. Student verifies the conversation's hold before returning bytes.

Configure the same `SharedOriginals:PortalKey` (a secret of at least 32 characters) and `SharedOriginals:EnabledStudents:<index>` canonical student IDs in Student and User Portal. `StudentService:Url` must use HTTPS or loopback HTTP. Only User Portal's dedicated Student client sends the service key. User Portal adds `X-Ruoyu-Shared-Originals: 1` only to chat requests allowed to attach; removing a student from the list prevents new attachments but preserves existing reads while the key remains configured.

Original callbacks have a separate limit of 96 per lease. A conversation detail, question asset, execution detail/stop or explicit resume gets a fresh lease for restoring existing images, not attaching new ones. Existing conversation requests bind the lease to that conversation; a new chat or an execution-only request binds once to the conversation selected by the trusted provider. Lists and stateless chats receive no original access.

## Read behavior

The default window is the latest seven Beijing calendar days including today. A window may span at most 366 inclusive days, and pages are bounded to 1–1000. The existing Mistake list is newest-first; the adapter filters each page without claiming a complete result until `nextPage` is null. An empty page with a continuation is an incomplete search. Exhausted budgets must be explained, never turned into “no mistakes”.

Only summaries cross the list boundary: item ID, subject, creation time, image count and a `mistake:<UUID>` reference. Details omit student/account mappings, reviewer identity, upload IDs, storage paths and presigned URLs. Existing analysis is limited to 8,000 Unicode code points and 100 regions. It is evidence and may be wrong; it is not a verified structured question or proof of mastery.

Image reads recheck ownership and fetch the selected source through its short-lived signed URL. The BFF forwards the original JPEG, PNG or WebP up to 15 MiB. Older unsupported gallery formats use a native-size JPEG for transport. AI Tutor verifies and prepares the model image, maps the stored pixel bounding box into upright coordinates and limits source reads to two per turn. Each callback has a 15-second budget.

The model uses the existing AI SDK router inside the Pi model adapter, with at most eight model steps; the last step has tools disabled. Quotas, model selection, provider fallback and cancellation continue through the existing router. Tool results and downloaded images are transient context for that generation and are not added to public conversation history or automatic memory extraction. The final answer and its source references are saved through the existing turn transaction. On follow-up, the model must re-read source records; on explicit resume, read operations may repeat safely. These tools are not independent durable business tasks.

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

Deploy BFF, frontend and AI Tutor as a compatible combination and configure private callback reachability. Local tests with synthetic records and model responses do not establish actual deployment, live-data correctness or real-model teaching quality. Actual acceptance requires an authorized student's “review my last week's mathematics mistakes” request, a readable owned source, guided interaction, no-record and read-failure behavior, and isolation after switching students.

## Conversation collection (retired)

Emenda retired AI Tutor conversation collection (Emenda schema v31, `mistake-http-v11`). The Portal no longer registers question operations, polls their status, saves conversation analyses or serves the `POST /api/ai-tutor/collection/authorize` callback; `AiTutorService:CollectMistakes` and `AiTutorService:CollectionKey` are no longer read. Conversation question metadata and question-level crops that AI Tutor keeps in its own history are still proxied for display.

For browser inspection without Playwright dependencies, build the student frontend, then run `PORT=5189 node tests/frontend/ai-tutor-learning.browser.cjs --serve`. Open `http://127.0.0.1:5189/`, choose 答疑, and send a text question. The synthetic conversation links a text-only mistake source; inspect the source drawer at mobile and desktop widths. This fixture serves the actual production build with loopback-only synthetic authentication/data; it is not live business acceptance. The ordinary harness retains its existing multi-image batch submission assertions.


### Protected mistake image reads

Tutor source images use only `GET /api/mistake/{id}/images/{index}?studentId=...`. Every byte read rechecks the current canonical Student association and item ownership. Managed image cards, details and previews fetch authenticated bytes into revocable component-local blob URLs; they never receive a storage signing URL. Shared anonymous `/api/image` refuses normalized paths under the retired `mistakes/conversation/` prefix, including encoded, repeated-separator and backslash aliases. Existing upload image routes remain unchanged. Staff use the equivalent item-scoped byte route with current staff and subject authorization.

Verified question annotations loaded with saved history are committed to both visible messages and authoritative local history, so failed or canceled follow-ups do not erase earlier crop attachments.

Additional regression entry points: `MistakeImageBoundaryTests`, `AiTutorQuestionTests.RetiredCollectionAndAnalysisRoutesAreNotMapped`, and `node --test tests/frontend/conversation-images.test.cjs tests/frontend/ai-tutor.test.cjs tests/frontend/ai-tutor-questions.test.cjs tests/frontend/ai-tutor-sources.test.cjs`.

The loopback browser fixture supports `POST /__control` with `{ "conversationImages": true }` to show an authenticated image in the source drawer, and `{ "failFollowup": true }` to exercise failed-follow-up attachment retention. `GET /__evidence` exposes only synthetic image read counts, selected student IDs and authentication-presence booleans, never credentials. Default fixture state remains the text-only source path.
