# Mistake reading and tutoring

The student can ask the tutor to review recent mistakes by subject and date. AI Tutor chooses records through three read-only tools: `find_mistakes`, `read_mistake` and `read_mistake_image`. Mistake remains the owner of review and practice records; no learning status, mastery, grade or practice record is written by these tools.

## Authorization and lifecycle

For every authorized student chat or explicit resume, User Portal issues a random, operation-bound `X-Ruoyu-Learning-Token`. The capability is held in memory, tied to the verified student and originating account, expires at the earlier of five minutes or the login token expiry, and is removed when the chat finishes or is cancelled. Closing or expiry also cancels already admitted reads; a late result is rejected even when a downstream reader ignores cancellation. It permits at most 12 reads. The Agent receives no Portal JWT, Cookie or service credential. Login credentials remain in the BFF and are reused only for the existing BFF-to-Mistake caller pass-through: the capability lease keeps the originating request's `Authorization` value in memory for its lifetime (the same five-minute or token-expiry limit), sets it on the inbound request only while one callback read runs, restores the previous value afterwards, stops using it once the capability expires, and drops it when the chat ends and the capability is disposed. It is never persisted, logged or sent to AI Tutor. The maintainer accepted this short in-memory lease on 2026-11-04 ([IKSU9H](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKSU9H)); `MistakeBearerPassThroughHandler` itself still does not cache tokens.

The callback endpoints require this capability, reject browser-origin headers and re-resolve current account/student association on every read. They use the canonical student ID and independently check each returned record's student and confirmed status. Knowing an item ID, possessing an old conversation, or linking two students to one account does not grant cross-student access. Revocation and upstream failures fail closed.

Capabilities are not placed in chat JSON, prompts, execution requests, checkpoints, public responses, URLs or logs. An interrupted execution needs a fresh capability on explicit resume; callback access does not survive a BFF restart. In a deployment with multiple BFF processes, callbacks must reach the process handling the originating chat. The current implementation does not share capabilities between processes.

## Fixed callback contract

AI Tutor's operator sets `RUOYU_LEARNING_URL` to the trusted BFF's `/api/ai-tutor/learning/` base URL, for example `http://127.0.0.1:5003/api/ai-tutor/learning/` when both services run on the same host. Use the deployment's actual reachable BFF host and API port. Requests and model tool arguments cannot supply a different origin. URL credentials, query strings and fragments are rejected; callback and image redirects are refused. Keep callbacks on the trusted backend network. A missing configuration or capability leaves ordinary question answering available, with no claim that business records were read.

All callbacks use `GET`, carry only the capability and an `Accept: application/json` header, return JSON and use `Cache-Control: no-store`.

| Relative route | Inputs | Result |
| --- | --- | --- |
| `mistakes` | `subject` (0 all, otherwise the shared subject enum), inclusive `fromDate`/`toDate` (`yyyy-MM-dd`), `page` | At most 20 summaries, effective window, Beijing `today`, and nullable `nextPage` |
| `mistakes/{id}` | UUID | Source summary, existing analysis, image indices and original pixel regions; `questionText` is null |
| `mistakes/{id}/images/{index}` | UUID and zero-based region index | JPEG Base64, source summary, original dimensions and pixel bounding box |

The default window is the latest seven Beijing calendar days including today. A window may span at most 366 inclusive days, and pages are bounded to 1–1000. The existing Mistake list is newest-first; the adapter filters each page without claiming a complete result until `nextPage` is null. An empty page with a continuation is an incomplete search. Exhausted budgets must be explained, never turned into “no mistakes”.

Only summaries cross the list boundary: item ID, subject, creation time, image count and a `mistake:<UUID>` reference. Details omit student/account mappings, reviewer identity, upload IDs, storage paths and presigned URLs. Existing analysis is limited to 8,000 Unicode code points and 100 regions. It is evidence and may be wrong; it is not a verified structured question or proof of mastery.

Image reads recheck ownership, obtain a short-lived presigned URL through Mistake, and read its bytes inside the BFF. Downloads are limited to 15 MiB; the existing guarded decoder creates a JPEG with its longest edge at most 2048 pixels and a 1,500,000-byte output budget. No business storage is modified. Original dimensions and bounding boxes let the model locate the selected question after scaling; other questions on the sheet are not automatically selected mistakes. AI Tutor allows two image reads per turn and validates callback responses within 2.1 MB. Each callback has a 15-second budget, without an automatic callback retry.

The model uses the existing AI SDK router inside the Pi model adapter, with at most eight model steps; the last step has tools disabled. Quotas, model selection, provider fallback and cancellation continue through the existing router. Tool results and downloaded images are transient context for that generation and are not added to public conversation history or automatic memory extraction. The final answer and its source references are saved through the existing turn transaction. On follow-up, the model must re-read source records; on explicit resume, read operations may repeat safely. These reads are not independent durable business tasks.

## Tutoring and sources

For a review request, the model selects a small set, reads the actual question images, presents one question and invites an attempt. It can give progressively stronger hints and explain an observed error after the student responds. An explicit request for the full explanation uses the ordinary detailed-answer behavior. An unavailable or unreadable source must be stated clearly, and a single wrong attempt does not establish lack of mastery. These are model instructions; deterministic code enforces authorization, read-only access, bounded input/output and execution limits.

Answers may cite `[查看错题来源](mistake:<UUID>)`. The Markdown renderer turns only an exact typed UUID reference into a keyboard-accessible button. Other model links stay plain text and images remain disabled. Opening a source makes an authenticated request to `GET /api/ai-tutor/tutoring/mistakes/{id}?studentId=...`, rechecks the selected student's ownership, and displays the existing read-only mistake drawer. Switching student/account, logout, closing the source or opening a replacement source aborts pending reads and rejects late results. Source data uses text interpolation. The source reference can be present in saved answers even if a record is later deleted; opening it then reports unavailable.

## Verification

From the Ruoyu repository root:

```sh
dotnet build src/user_portal/backend/UserPortal.sln --configuration Release
dotnet test src/user_portal/backend/Tests/WebApi.Tests.csproj --configuration Release
node --test tests/frontend/ai-tutor.test.cjs tests/frontend/ai-tutor-rendering.test.cjs tests/frontend/ai-tutor-memories.test.cjs tests/frontend/ai-tutor-sources.test.cjs
node tests/frontend/ai-tutor-learning.browser.cjs
python3 tests/documentation/check_docs.py
```

Build the actual User frontend with `npm run build` from `src/user_portal/frontend/` before the browser check. The browser script uses the existing external Playwright runtime (`NODE_PATH` when required), an ephemeral loopback server, synthetic SSE and isolated mobile/desktop contexts; it checks source button keyboard activation, overlay order, literal analysis, Escape without leaving the conversation and unavailable-source feedback. In AI Tutor run its tests, type check, format check, build and packaged API verification. Controlled tests cover callback ownership, revoked/expired/disposed capabilities, budgets, Beijing dates, pagination, unavailable reads, safe image projection, the model list/detail/image loop, sourced saved answers and frontend replacement races.

Deploy BFF, frontend and AI Tutor as a compatible combination and configure private callback reachability. Local tests with synthetic records and model responses do not establish actual deployment, live-data correctness or real-model teaching quality. Actual acceptance requires an authorized student's “review my last week's mathematics mistakes” request, a readable owned source, guided interaction, no-record and read-failure behavior, and isolation after switching students.
