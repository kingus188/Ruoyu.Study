# Implementing paper-based mistake re-practice

**Implementation contract for the six local branches** · [Product behavior](spec.md) · [ADR-0046](../../adr/0046-mistake-repractice.md) · [Initial proposals](initial-design.md)

## Implementation order

The repository plan is in [mistake-repractice.md](../../../.agent/plans/mistake-repractice.md). Each producer is independently buildable. Publish compatible services before enabling the two portals. No environment is implicitly enabled by this document.

| Order | Repository | Dependency and deliverable |
|---|---|---|
| 1 | Quaestura | Maintain question spacing and per-picture print widths. Expose ordered pictures with key, path and printWidthMm alongside picturePaths in the private batch reader. Explicit zero survives creation, editing and projection. |
| 2 | Emenda | Use the existing catalog UUID link. Expose confirmed, caller-scoped sources, timestamps, statement previews and optional history. Preserve the v15 public contract. |
| 3 | Studia | Reuse homework image staging and promotion. Restrict worker reads to a validated homework, student and part. |
| 4 | AI Tutor | Validate trusted grading requests, solve using clean and handwritten pages, compare historical causes separately and support frozen reanalysis. No dependency on catalog answers. |
| 5 | Exercita | Integrate 1–4. Own the list including optional pictureWidthsMm overrides keyed by the catalog picture key, PDF and page map, homework, durable grading queue, current result, to-do state and history. |
| 6 | Ruoyu.Study | Authorize each command in the selected portal and replace standalone mistake printing. Merge published cards and to-dos into both portals. |
| 7 | Verification | Run provider contracts, real database and rendering tests and both portal suites. Perform the environment acceptance checks below before rollout. |

## Browser and portal boundary

[PracticeBook](../../../src/ruoyu.common/frontend/shared/components/practice/PracticeBook.vue) is mounted in both existing mistake lists, including the learner exam-scoped view. The original detail remains available. The session filter map is isolated by role and student. [PracticeDraft](../../../src/ruoyu.common/frontend/shared/components/practice/PracticeDraft.vue) edits the persistent list directly. It queues saves, discards stale visual previews and displays a separate preview before publication. [PracticeTask](../../../src/ruoyu.common/frontend/shared/components/practice/PracticeTask.vue) handles photos, review and corrections. [PracticeEvidence](../../../src/ruoyu.common/frontend/shared/components/practice/PracticeEvidence.vue) draws normalized crops from authenticated images.

### Portal interaction

The workflow follows the shared [portal skins](../../../src/ruoyu.common/docs/bff-shared/FrontendShared.md#skins). 日知 shows a role-specific landscape on the composition, assignment and history headers. 明窗 uses the student homework grid for both ordinary tasks and re-practice, with a separate action row from 900 px. Both student homework headings use the pending tab count for the selected dates and homework type. The navigation badge also includes other unfinished re-practice states. Both homework lists keep the task dialog open when submission or confirmation moves its card to another group. Switching students closes the dialog. The same actions and data are available in all three skins.

- The book keeps filtering, batch mode and the saved list in a sticky toolbar that pins flush with the top of the page and casts a shadow only while pinned. Ten records show per page with the shared numbered pagination used by the plain mistake archive; changing page returns to the toolbar. The batch action shows the number of unsaved selections. A successful batch addition exits selection mode. Opening the list starts with the recently added subject when available, then a single filtered subject, then a saved or eligible subject.
- The editor numbers checked questions in print order. The title, optional teacher deadline and first-page thumbnail sit alongside the list on larger screens and above it on narrow ones, with `预览试卷` and `调整排版` next to each other. Each checked question also states its current layout (answer space, picture width, page break), and activating that line opens the preview on that question.
- The separate preview is where the layout is adjusted. It shows one whole page with a page rail and zoom, and [PracticeLayout](../../../src/ruoyu.common/frontend/shared/components/practice/PracticeLayout.vue) lists the checked questions, each opening on its own controls in place: answer space, the width of each picture and 另起一页. The panel is docked beside the page from 960 px. Below that `调整排版` in the footer opens it with the page still in view, and publication returns with `完成调整`. An edit saves, regenerates the layout and keeps the reader on the page they were on, then reports the page count or how it changed. `preview` returns only a page count, so the panel cannot say which page a question is on. Instead the page images are compared with what the reader last saw, leaving out the foot margin with its page total: changed pages carry a dot in the rail, and `第 N 页有变化` on the sheet opens the next one. Page navigation and publication stay in the footer. `确认布置作业` ignores presses in the first 600 ms after the preview or the layout panel changes place under the pointer, so a double click cannot assign an unseen paper.
- `PracticeTrail` marks the three steps 选题, 试卷预览 and 转发打印 in the header of the editor, the preview and a paper that was just published.
- [PracticeDeliver](../../../src/ruoyu.common/frontend/shared/components/practice/PracticeDeliver.vue) hands out the official PDF from the assignment: forward to WeChat, print in a new tab (computers only) and download. It reads `file` once and keeps it, because a published paper never changes. On phones that can share files it reads the file ahead while the paper is waiting to be handed out, since a share sheet only opens right after a tap. If the tap has expired, it asks for one more.
- The assignment shows the current step and missing pages. When a QR code cannot be read, the family can match a photo to a page visually. Grading requires explicit confirmation before photos are locked. During review, the page gallery collapses and the question index links to each result, with a shortcut to the first unresolved judgment. Whole-paper confirmation explains who can still make corrections. The same evidence view is available from the book history.

### Server operations

Both [learner](../../../src/user_portal/backend/WebApi/Controllers/RepracticeController.cs) and [teacher](../../../src/teacher_portal/backend/TeacherWebApi/Controllers/HomeworkController.Repractice.cs) controllers accept POST `/api/homework/repractice/{studentId:guid}/{op}`. Use a JSON object, including `{}` for empty inputs. The [proxy](../../../src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/PracticeProxy.cs) allowlists operations, applies role checks and sends POST `/internal/repractice/{op}` with `{studentId,actorId,teacher,subjects,body}`. Only the nested body comes from the browser. Server-side identity checks run for every resource including files, history and QR resolution. The BFF rejects arbitrary paths and redirects. Protected responses use no-store.

| Operations | Inputs and observable results |
|---|---|
| book, add, save | Read records, printable questions and the caller's lists. Add distinct catalog IDs across subjects atomically. Save subject, version, title and ordered items with selected, spaceMm and breakBefore. Save cannot introduce new IDs. |
| recommend | Send subject, count, groups, order and seen IDs. Return IDs and reasons. Add confirmed suggestions with token `recommend` to recheck open papers. |
| preview, preview-page, publish | Send subject and list version. Preview returns only the ID and page count. Read JPEG preview pages by preview ID and 1-based page. Publish by ID, version, subject and optional teacher deadline. A conflict returns duplicate IDs and a challenge. Submit it as override to accept the same overlap or edit and preview again. |
| tasks, resolve, detail, history | Read summaries, resolve an opaque page token under authorized student scope, read a paper by ID or load confirmed attempts by itemId. The student app removes the QR query parameter and waits for login and session restoration. |
| file, photo, upload | Download the official PDF or a selected page JPEG. Upload a base64 JPEG with id and version. A missing QR requires page, an occupied slot requires explicit replacement. Wrong papers and exact duplicate images are rejected. |
| submit, grade, confirm, cancel | Mutate by id and version. Cancel accepts returnToList. Grading requires an explicit start. Confirmation is idempotent across reviewers. |
| edit, comment, reanalyze, adopt | Change one item, leave a teacher comment, request a temporary analysis or adopt a matching proposal. Only a teacher may edit after confirmation. |

The [feed](../../../src/ruoyu.common/frontend/shared/components/practice/feed.ts) loads practice summaries once per active learner and refreshes on changes, focus and a visible-page interval. Both lists show practice rows in the matching status groups on the first ordinary page and expose a dedicated type filter. The student date range and teacher subject still apply. The practice-only view uses the authorized feed without ordinary pagination. Badges count open learner items and submitted teacher review items separately.

## Provider and configuration matrix

Supply service roots without the API path, use private network routing and configure distinct secrets outside source control. Double underscores separate .NET environment key segments.

| Consumer setting | Producer or resource |
|---|---|
| Both portals, HomeworkService:Url and Repractice:PortalKey | Exercita URL and matching Repractice:PortalKey of at least 32 characters. Missing portal configuration disables commands. |
| Exercita, Repractice:PortalUrl | Public student portal root including any path prefix. Every QR adds `/?practice=` and a random 192-bit locator. |
| Repractice:EmendaUrl and EmendaKey | POST `/api/repractice/sources` using X-Emenda-Api-Key for the same product partition as the portals. Follow the UUID cursor in pages of 200. Causes are requested only for history by question ID. |
| Repractice:CatalogUrl and CatalogKey | Quaestura WorksheetCatalog:ReaderKey in X-Worksheet-Reader, POST `/internal/v1/worksheet-catalog/questions/printable`. Match every requested ID in order, up to 100 at a time. Explicit null means unavailable. Missing rows or transport failure abort the operation. |
| Repractice:CatalogLayoutKey | Match Quaestura `WorksheetCatalog:LayoutKey` with a separate secret of at least 32 characters. Only Exercita sends `X-Worksheet-Layout` to POST `/internal/v1/worksheet-catalog/questions/print-layout`. Keep this credential out of both portals. |
| Repractice:StudentUrl and StudentKey | Studia Repractice:WorkerKey, minimum 32 characters. POST `/api/oss/stage-image`, promote or delete under `/api/oss/homework-images`, GET `/api/oss/repractice/{homework}/{student}/{part}`. |
| Repractice:TutorUrl and TutorKey | AI Tutor REPRACTICE_WORKER_KEY, minimum 32 characters. Include the worker in RUOYU_COMPAT_ALLOWED_IPS when the network allowlist is enabled. POST `/api/v1/repractice/assess` with paired clean and returned pages, runId, itemId, version, question number, history and optional fixed parts. |
| Worksheets:Storage, Worksheets:ImageOrigins | Existing private S3-compatible endpoint, region, bucket, access and secret keys. Allow only catalog figure origins. Install the locked renderer dependencies and Chromium. |

## State, recovery and design trade-offs

Exercita initializes `homework_practice` alongside the existing schema. One versioned JSONB document represents each list or paper. The partial unique list index covers owner, student and subject. Per-student PostgreSQL advisory locks serialize list and paper mutations. A stale edit receives a conflict. The initial proposal for separate projection tables and a change feed remains a scaling option. The implementation reads complete authorized slices, derives progress from current confirmed results and filters in the browser. This keeps corrections and revoked links visible on the next read. It increases read cost, image signing and lock duration for large books. Measure representative learner sizes before rollout.

Publication validates the live membership, selection, catalog revisions, preview digest and any overlap again. Chromium renders A4 with temporary boundary markers removed after recording page ranges. Exercita stamps the approved bytes, stores the digest and locators, converts the preview to a paper, inserts a `MistakeRepractice` homework row and consumes selected entries in one database transaction. Replaying the preview ID resolves the same assignment. Ordinary homework queries exclude this kind to protect it from legacy submission paths. Preserve the private PDF and Studia photos with PostgreSQL backups. Never regenerate a published paper from the catalog.

A durable worker leases due jobs for 22 minutes with a 20-minute processing budget. It verifies PDF and photo digests, rasterizes the matching pages and checks result identity and crop bounds. Failure does not apply partial results. Human changes overwrite the current result. Reanalysis proposals expire after ten minutes in instance memory, so multi-instance deployments need affinity between reanalysis and adoption. Clearing a proposal never changes the saved result. The first confirmation records its actor and time. Effective order uses submission time.

Exercita compares the selected draft settings against the current printable projection and binds its full-precision `layoutRevision` to the preview. It queues only changed defaults in the publication transaction, then immediately sends them to Quaestura. A transient failure leaves the published paper available and the worker retries. Quaestura skips stale revisions or changed picture keys. No image URL, content or learner data enters the layout request.

Deploy the updated Quaestura reader and layout endpoint first, then Exercita and the portals. An older reader or an unconfigured Exercita layout key keeps edits local to the paper. No schema migration is needed. Drain pending layout jobs before reverting the worker. Existing catalog defaults and published PDFs survive rollback.

Expire unused previews after 24 hours and queue replaced image cleanup. Object writes precede database commit. Reconcile orphan objects after crashes and protect every referenced homework image, including partial drafts. If rollout fails, stop new writes at the portals, drain running jobs, keep compatible readers and retain stored files and database rows. An older portal cannot show these assignments. Avoid destructive rollback of the catalog migration or homework storage.

## Delivery and verification

Run the providers' own build and test commands. In Exercita, run `node src/Host/renderer/repractice.test.cjs` and the opt-in `RepracticeFlowTests` described in its `docs/modules/Homework/Repractice.md`. In Ruoyu.Study use the existing Playwright setup and run `node --test tests/frontend/mistake-repractice.test.cjs` in addition to the regression commands. Set `PRACTICE_BROWSER=webkit` to repeat the Chromium check in WebKit. Set `RP_ARTIFACTS` to an output directory for screenshots of the synthetic workflow. Verify the actual signed image origins, model configuration, QR login and camera readability on printed sheets before enabling in a shared environment.

### Verification strategy

- **Contract and migration** — exercise legacy type backfill, explicit zero spacing, empty/invalid/many-to-one links, cursor replay, revocation and stale sources. Check provider and consumer fixtures with mixed versions. Verify no catalog calls in grading and no new Emenda mistakes on failure.
- **State and authorization** — cover both portals, linked family accounts, no teacher, overlapping teachers and subject loss. Exercise all seven states, counts and pagination, cancellation, late resubmission, duplicate publication, cleanup after uncertain writes, conflicting page changes, stale AI results, parallel confirmation and teacher correction.
- **Paper and photos** — compare preview and printed PDF pagination with equations, illustrations, manual breaks, oversized items and mixed whitespace. Scan every page on actual printed samples. Validate missing, duplicate, unordered and unreadable photos, resume and full-image access. Confirm content survives a catalog edit and preserves question identity.
- **Progress** — check distinct question counting across multiple sources, blank vs unresolved, partial blanks, correction in place, out-of-order confirmation, a new collection after success, ranking, exhaustion and history comparison. Verify an unavailable dependency never erases a valid list.
- **Regression entry points** — existing suites cover adjacent functionality. Extend them with new provider, state-machine, real database and browser coverage. Run from the repository root with the normal toolchains and dependencies installed.

~~~sh
python3 tests/documentation/check_docs.py
dotnet build src/user_portal/backend/UserPortal.sln --configuration Release
dotnet test src/user_portal/backend/UserPortal.sln --configuration Release
dotnet build src/teacher_portal/backend/TeacherPortal.sln --configuration Release
dotnet test src/teacher_portal/backend/TeacherPortal.sln --configuration Release
node --test tests/frontend/homework-cards.test.cjs tests/frontend/student-homework-submit.test.cjs tests/frontend/mistake-worksheet-print.test.cjs
npm --prefix src/user_portal/frontend run build
npm --prefix src/teacher_portal/frontend run build
~~~

The legacy print test is a transition check until the old flow is removed. Validate the release combination with the [integration suite](../../../tests/integration/docs/README.md) and a paper-to-camera trial. A mocked grader or a successful build cannot establish handwriting accuracy.
