# Initial design alternatives for paper-based re-practice

Historical design input only. The [implemented service contract](design.md) supersedes the speculative routes, tables, index and rollout steps below. The [product specification](spec.md) governs visible behavior.

## Baseline and gaps

The baseline reviewed was Ruoyu.Study `8da94acc6` and local checkouts of the five providers below.

| Repository | Existing evidence | Required change |
|---|---|---|
| Ruoyu.Study | Both [student](../../../src/user_portal/frontend/src/components/RecordList.vue) and [teacher](../../../src/teacher_portal/frontend/src/components/RecordList.vue) lists use [browser print preparation](../../../src/ruoyu.common/docs/bff-shared/WorksheetPrint.md). [Teacher worksheet BFF](../../../src/teacher_portal/backend/TeacherWebApi/Controllers/HomeworkController.Worksheets.cs) already resolves ordered IDs and projects printable fields. | Shared selection, saved layout, role-specific authorization, preview, new homework details, review, filter and statistics. Retire only the old mistake printing flow. |
| [Quaestura](https://github.com/philfanzhou/Quaestura) `fc0311e` | `src/Database/Entity/Question.cs` has image dimensions. The internal worksheet reader supports batch lookup. Admin `frontend/src/views/QuestionView.vue` lists single/multiple choice, judgment, fill-in and Q&A. | Per-question spacing, explicit calculation classification, migration, admin editing, revision-aware printable projection and availability checks. |
| [Emenda](https://github.com/philfanzhou/Emenda) `5c11542` | [Vendored v15](../../../src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/Contracts/mistake-http-v15.json) exposes `questionId` or an empty string. `MistakeDomainService.UpdateMistakeItemPartialAsync` rejects a different existing link. [Practice operations were removed](../../../src/ruoyu.common/docs/bff-shared/MistakeBff.HttpClients.md). | Authoritative grouped link/history reads, stable collection ordering, availability changes, removals and reconciliation. Preserve the source and link policy. |
| [Exercita](https://github.com/philfanzhou/Exercita) `1a95927` | `src/Host/Worksheets/WorksheetEndpoints.cs` requires a teacher and stores a temporary worksheet. `HomeworkEnums.cs` has three business states. Normal submissions append images and refresh `SubmittedAt`. | Introduce a homework kind with separate state, page replacement, PDF finalization, grading, results, to-dos, index and history. |
| [Studia](https://github.com/philfanzhou/Studia) `800a9c1` | `src/Service/OssHttpEndpoints.cs` and [ordinary submission](../../../src/user_portal/docs/modules/Homework/NormalHomeworkSubmission.md) support staged parts and homework-scoped paths. | Reuse existing identity and part promotion. Verify authenticated worker reads, retry and draft-reference retention. Add narrowly scoped read or cleanup support only where the existing contracts cannot provide it. |
| [AI Tutor](https://github.com/kingus188/ai-tutor) `dd0c176` | `README.md` and `docs/api.md` describe private worksheet image analysis for Emenda. There is no `docs/README.md` in this checkout. | Add a separate service contract for paired PDF/photo grading, comparison of prior errors and restricted reanalysis. No chat session or exam extraction job. |

No change to SignaCore claims, vocabulary, Doctheca or StructaDoc is assumed. Use existing authenticated sessions and role checks. The optional AI chat feature is independent of grading.

## Components and data flow

~~~text
User Portal / Teacher Portal
    | verify account, student, actor and subject on each operation
    |---- Emenda (source authorization, visible mistakes and links)
    |---- Quaestura (private printable projection up to publication)
    |---- Studia (profile mapping and photo promotion)
    v
Exercita (list, homework, official file, pages, jobs, confirmed outcomes)
    |---- Emenda + Quaestura (rebuildable selection index)
    |---- Studia (authorized homework image bytes)
    |---- Emenda (original causes for the applicable historical mistakes)
    +---- AI Tutor (independent assessment, then comparison or reanalysis)
~~~

A new shared portal component set should serve the existing two `RecordList.vue` entry points. Use current authenticated fetchers, drawers, pagination, image preview and [photo upload controls](../../../src/user_portal/frontend/src/components/WorksheetPhotoUpload.vue). Reuse [worksheet preview UI](../../../src/teacher_portal/frontend/src/components/WorksheetPdfPreview.vue) where applicable. Keep session filter state separate from durable selections. Abort stale searches, preview work and saves on context change. Do not reuse an old student's cached responses, preview URLs or pending selections.

Both BFFs derive the actor from the active portal identity and resolve the canonical student. In learner mode the list belongs to the student shared by their linked accounts. Record the actual authenticated account as creator and confirmer. Require that same creator identity for cancellation. In teacher mode bind the list and creator to the teacher ID. A teacher acting through learner access uses learner scope. Recheck current links, school subject authority and resource ownership on reads, counts, files, writes and QR resolution. Use authenticated, audience-restricted service calls with server-derived actor and student scope. Never accept client-supplied authorization flags, reviewer IDs or storage paths.

## Persistence in Exercita

Use additive migrations. The following logical records can share existing infrastructure. External IDs are references, never foreign keys across databases.

| Record | Keys, fields and invariants |
|---|---|
| `practice_list` | Unique `(ownerKind, ownerId, studentId, subject)`, title override and monotonic revision. A list is a draft. |
| `practice_list_item` | Unique `(listId, catalogQuestionId)`, stable order, checked, nullable `spaceMmOverride`, `breakBefore`. Null follows the catalog. Zero means no added space. |
| `practice_source` | Rebuildable row keyed by original mistake ID, scoped student, catalog ID if linked, grade, subject, collection instant, source revision and availability. No answer text or images. Include unlinked rows for filters. |
| `homework` + `practice_paper` | One existing homework ID with type `MistakeRepractice`. Typed creator, optional teacher, learner, title, deadline, assignment time, practice state, revision, paper number, immutable object key, digest and page count. A learner creator requires no substitute teacher. Cancellation keeps the row. |
| `practice_paper_item` and source links | Unique question and ordinal per paper. Stable item ID, printed number and per-page regions for stem, figures and answer area. Join to every qualifying original mistake ID at publication. Keep identity links independently of subsequent catalog changes. |
| `practice_return` and pages | One current page set per homework. Unique page number in each active set, durable reference, orientation, digest, version and submission instant. Partial uploads can exist before submission. Changing a photo invalidates the affected prepared inputs. |
| `practice_run` | Job key, page-set version, state, attempt, lease, request digest and safe error category. One active run per assignment. No durable model transcript or previous result payload. |
| `practice_result` and part rows | Current recognized text, human-resolvable uncertainty, outcome, answer, solution, cause, comparison and page crop coordinates per item/part. One whole-paper confirmation identity and time. Version token for concurrent edits. No previous content versions. |
| `practice_progress` | Rebuildable aggregate per `(studentId, catalogQuestionId)` with original counts, actual attempts, wrong and blank counts, latest effective time/outcome and open assignment count. |

Index source by learner, subject, grade and stable `(collectedAt, mistakeId)` order. Index open assignments by learner/question and actual assignment ID, plus homework queues by learner, subject, state and assignment order. Enforce deduplication, capacity and selection limits in the write transaction. Lock affected lists in a fixed order for mixed subjects. Reject the entire addition on overflow and return remaining capacity, leaving the client selection intact. Use optimistic revisions across devices.

### Source and catalog contracts

**Emenda** supplies a paged, revisioned source export and changes since a cursor, including withdrawals, reassignments and link removals. Include a definitive snapshot boundary and tombstones. Batch-authorize IDs, provide grouped historical mistake IDs and causes, and expose the authoritative collection instant. Distinguish it from exam date, last edit and an extraction job's local question ID. Use the existing collection timestamp only where it represents actual collection. For missing historical instants use the existing record creation time as a documented migration fallback. Do not mint a catalog ID from a crop ID. Keep v15 compatible and version new contracts separately. Validate links at trusted ingestion or administration time. No change to link immutability or new learner linking permission is implied.

**Quaestura** adds `answerSpaceMm` to entity, validation, persistence, admin form, import/export and reader DTOs. Use a nonnegative decimal millimeter value independent of `width` and `height`. Backfill the [specified defaults](spec.md#layout-and-publication), preserving explicit values. Extend the type vocabulary for calculations without renumbering existing values. Treat existing Q&A as worked responses, propose 5 mm for true/false and 80 mm for unclassified open responses. Report ambiguous legacy calculations for catalog correction rather than guessing from stem text. Apply type defaults at creation or explicit reset. Keep a per-paper override private to that list.

Expose a narrowly scoped internal batch projection of ID, subject, type, revision, normalized content/format, ordered options, printable figures and default spacing. Separate availability checks and change notifications from full content. Never send answer fields to the paper renderer or a learner client. Reuse the teacher reader pattern with dedicated read grants for new callers. No generic catalog search for self-assigning learners.

**Exercita** joins the source projection with catalog availability and confirmed progress **before** pagination, filtering and counting. Hydrate just the selected page with authorized Emenda data via the BFF. A scope mismatch or stale record invalidates the page and triggers a bounded refresh. Do not filter an already paged response or iterate every page in the browser. Apply changes idempotently by source revision, reconcile against periodic snapshots and recheck live membership before publication. An authoritative removal silently prunes the list. A timeout, service error or partial batch must preserve it. Historical homework remains readable under current student authorization.

### Provider integration requirements

These are suggested service operations and payload boundaries. The internal routes and version numbers belong in the respective providers' contracts.

| Owner and caller | Request | Required response and checks |
|---|---|---|
| Emenda → selection index in Exercita | Pull a bounded page by caller, student partition and opaque cursor. Reconcile after cursor expiration. | Source ID, learner, subject, grade, collection time, confirmed visibility, catalog ID, monotonic revision, removal flags and next cursor. Apply tombstones before serving revoked data. |
| Emenda → BFF and grading worker | Resolve a bounded set of source IDs or catalog IDs within one authorized student and subject. Request causes only for history operations. | Per-key availability, all associated source IDs with collection times, authorized evidence and continuation. Fail closed on a foreign association. |
| Quaestura → portal adapters and selection index | Read current availability by ID and subject. For preview, resolve an ordered batch of printable items against a known revision. | Distinguish missing, wrong subject, changed and temporary failure. Require complete responses. Refresh expiring media references without changing stable content hashes. |
| Studia → User Portal and worker | Promote verified parts under a reserved homework ID. Read only references from a verified, committed page set. | Idempotent, scoped receipts and bounded private image bytes. Disallow arbitrary URLs and user-selected object keys. Resolve deletion against the current reference set. |
| Exercita → both portals | Extend the existing authorized list, status counts and detail. Include actor capabilities derived from verified scope and resource state. | Expose `homeworkType`, `practiceState`, creator kind, submission time, deadline, to-do membership, page completeness, confirmed counts, revision and allowed actions. Use the same eligibility predicate for list totals and badges. |
| AI Tutor → Exercita worker | Bind a private request to operation, run ID, item IDs, input digest and page-set version. Pass paired images or PDF material for assessment, scoped error evidence for comparison, and frozen fields for reanalysis. | Return the same identifiers and a validated per-part result or explicit uncertainty. Return a separate restricted proposal for reanalysis. Reject stale, out-of-scope and incomplete results. |

Keep provider contract examples and negative fixtures in each owning repository. Add the corresponding terms to the provider context files for the Homework kind, catalog answer space and mistake linkage when implementing. No shared database, user bearer-token forwarding or direct browser access to provider routes is required.

### Selection and recommendation algorithm

1. Group eligible sources by student and catalog ID. Include each original ID once. Join one result per completed paper item. Order effective results by submission instant with a stable assignment-ID tie break. Keep review time out of this ordering.
2. Compute the [recommendation tier](spec.md#recommendations). After a correct attempt a newer collection opens a fresh cycle. Preserve actual latest result separately from the effective filter state. A blank with no attempted answers must not also enter the never-practiced bucket.
3. Exclude all open paper IDs and current list entries in the selected scope. Use the latest relevant submission for wrong/blank age and the first qualifying collection of the current cycle for untried age. Sort inside the tier only, then use stable IDs for ties or a round-specific random order.
4. Issue an opaque round token bound to scope, options and a seen-ID set. Replacement excludes the entire seen set, including the replaced row. Restart clears that round. Recheck membership and capacity on acceptance. A newly open assignment invalidates that suggestion. Manual duplicate warnings retain the explicit override path.
5. Rebuild affected aggregates from current facts on confirmation, corrections, cancellation, publication and source changes. Avoid multiplying attempts by the number of joined originals. A new original after a submission cannot retroactively become evidence for that submission. Never increment counters on retry or on AI completion.

## Proposed portal API

Use the authenticated family and teacher BFFs under their existing API bases. The routes below are relative to `/api/students/{studentId}/repractice`. Reuse existing homework list/detail routes and extend their representations. Provider endpoints remain private. Generate provider-owned DTOs, pin contract fixtures in each consumer and add integration tests before enabling clients.

| Method and relative path | Input and outcome |
|---|---|
| `GET mistakes` | Repeated subjects, grades, date intervals, effective statuses and link states, page cursor. Return matching total, cards, eligibility, list/open flags, counters, latest outcome and stable ordering. |
| `GET mistakes/{id}/history` | Authorized grouped history with item, assignment, outcome, submission time and protected evidence links. A historical entry opens one question. |
| `GET lists`, `GET lists/{subject}` | Subject counts, total, ordered entries, number checked, default/override space, title, breaks and revision. |
| `POST lists/add`, `PATCH lists/{subject}` | Ordered original IDs or verified recommendation IDs and expected revisions. Apply selection, remove/clear, reorder/shuffle, rename and layout changes. Return canonical list(s) or structured capacity/conflict details. |
| `POST recommendations`, `POST recommendations/{round}/replace` | Subject, size, order, optional row to replace. Return reason per suggestion, shortage/exhaustion and next token. No list mutation. |
| `POST previews`, `GET previews/{id}` | List revision and subject. Return a scoped preview ID, digest, page count and protected page views. |
| `POST assignments`, `GET publications/{requestKey}` | Preview ID, revision, optional teacher deadline and overlap acknowledgment. Return assignment/file references, a duplicate challenge or authoritative operation status. |
| `GET {id}/paper`, `POST {id}/cancel` | Download exact published bytes or cancel with `returnToList` default true. Recheck creator and no prior submission. Apply return and cancellation atomically. Preserve the ability to cancel without returning on overflow. |
| `POST resolve-page`, `GET {id}/pages`, `PUT {id}/pages/{page}` | Resolve opaque QR after sign-in. Read saved slots or attach a staged part ID with expected revision. Return recognized page, duplicate/mismatch or manual mapping requirement. |
| `POST {id}/submit`, `POST {id}/grade` | Validate and seal complete page set for submission. A separate explicit action starts or retries grading and locks that version. Return current state and run handle. |
| `GET {id}/review`, `PATCH {id}/items/{itemId}` | Read current fields and crops or replace edited fields/part outcomes. Enforce role and state. Recompute the whole-question outcome. Support teacher comments on the assignment. |
| `POST {id}/items/{itemId}/reanalyze`, `POST {id}/items/{itemId}/adopt` | Generate an expiring proposal and accept it against the same result version. Discard or expire without a result write. |
| `POST {id}/confirm` | Check all parts resolved and expected review version. Commit final identity, time, current outcomes and derived counters. Return the single authoritative confirmation. |

Use idempotency keys for commands and revision tokens for mutable resources. A repeated key with identical scope and payload replays the receipt. A changed payload conflicts. Never keep edited content in replay receipts. For stale revisions return a conflict and current version. Distinguish validation, capacity, known duplicate, unavailable source and authorization failures. Do not expose inaccessible records through error details.

## Publication and return

### PDF preparation and assignment

1. Flush autosave. Re-authorize the selected originals. Resolve allowed question IDs server-side, batch-read the catalog and verify returned IDs, subject and order. Normalize equations, choices, images and fonts using the existing private renderer. Reject incomplete content with the affected position. Never substitute a marked original crop.
2. Measure blocks in the print engine. Apply explicit breaks once, suppress empty leading pages and reserve the fixed header, QR and footer boxes. Record actual page dimensions, rotation and normalized regions for each item across all pages. Place a QR placeholder in preview. Render a private preview, bind its digest to list revision, title, ordered question revisions, asset hashes and layout. Use protected raster page views of that PDF for preview, avoiding a new embedded third-party PDF surface under [PD-014](../../pending-decisions.md#pd-014-user-portal-pdf-iframe-隔离策略). Keep the official download action unavailable.
3. On publish, check the preview and links again. Re-preview on material changes. Serialize competing publishes for the same student and overlapping questions. Bind an override to the exact open assignment set and preview digest. If the conflict set changes, challenge again. Removing overlaps unchecks them in this paper and preserves their list entries.
4. Reserve a stable homework ID and paper number against the request key. Stamp a distinct opaque, high-entropy page locator into each reserved box **after confirmation**. Stamp the footer without changing body pagination. Verify the final page map against the preview. Store the immutable file privately with its digest. A QR contains no credential, answer, name or public storage path.
5. Recheck list version and overlap set in the commit transaction. Write assignment, page map, item/source associations, publication receipt, open-question membership and list changes together. If the final write or upload fails, consume no entries. Reconcile an uncertain response by request key. Reclaim only unattached temporary objects. Old previews expire independently of the durable list.

The QR deep link preserves an opaque return target through sign-in. Resolve only after verifying the active account and the specific learner. Use current authorization for every subsequent photo or file access. A canceled, locked or completed item never reopens an upload slot through an old QR.

### Photo storage and submission

Use Studia to stage and promote small batches of validated page bytes under the exact homework and student prefix. Bind promotion to an Exercita reservation. Save a durable page reference immediately so closing the browser does not lose a draft. Carry draft and committed references in storage reconciliation. Never rely on expiring staged parts for resumability. Ordinary submission's per-call limit of nine new images and cumulative limit of 30 describe the old operation. Transfer in bounded batches and validate the new return against the generated page manifest, independent of question count. Do not impose a silent 30-page cutoff on an oversized paper.

Decode QR on receipt, validate page identity and detect repeated slots or identical photos. A readable foreign code must not be manually reassigned. An unreadable code permits mapping only to an authorized expected page. Replacing one page uses a new immutable object and swaps the reference conditionally. Keep the prior image until the replacement is committed. Resolve ambiguous failures before compensating uploads. Clean up unreferenced objects and incomplete reservations without deleting evidence shared by retries.

Submit only a complete, distinct page set. Use the last successful complete submission timestamp per [ordinary submission](../../../src/user_portal/docs/modules/Homework/NormalHomeworkSubmission.md) and the [teacher comparison](../../../src/teacher_portal/frontend/src/components/NormalHomeworkReviewModal.vue). A replacement after submission commits the revised complete return as a resubmission. Draft saves and grading retries alone never change that timestamp. A teacher can start grading only against the current committed version. If a replacement and start race, only one version can win. Reject and refresh the other operation.

### Queues and state transitions

Use the [seven-state matrix](spec.md#homework-and-permissions) as the display and permission contract. Persist a constrained practice state alongside the assignment. For compatibility map active pre-submission work to Pending, returned work to Submitted and confirmed work to Reviewed. Keep canceled records out of ordinary pending queries and address them through the practice state. Do not overload soft deletion or a score to represent cancellation. Reject ordinary submit, edit, review and delete routes for this type, including direct requests.

Extend both portal filters, backend type validation, detail DTOs, totals, badge counts and stable pagination. Apply learner, subject and current teacher scope **before** counting and paging. Derive teacher to-dos from one shared assignment, never a copy per teacher. Include every authorized teacher regardless of creator. A single confirmation transaction removes all matching to-dos. Use invalidation or refetch on return to list and completion. Suppress the new type for legacy readers through server-side capability negotiation until compatible clients ship. Keep ordinary, periodic and retired vocabulary behavior intact.

## Grading contract and consistency

**Proposed private AI Tutor operations** are independent assessment, historical comparison and restricted reanalysis. Call only from a trusted worker. Use bounded, authenticated transfers scoped to one run. Render official PDF pages from verified bytes or stream the PDF directly with the matching page identifiers. Include the submitted originals, expected item/part structure when known and mapped regions. Do not supply catalog answers, mutate chat memory, start Emenda extraction, or write new original mistakes.

- Register the run and enqueue work transactionally. Use a durable lease and a unique assignment, page-set version and run ID. Ignore late responses for older runs. Reclaim abandoned runs after bounded timeouts. A terminal failure releases the photo lock. A successful run with uncertain parts goes to human review.
- Align camera images to the printed page using orientation, QR/page geometry and printed anchors. Keep transforms and normalized polygons for all pages of each answer. Serve authorized crops linked to the original image, with full-page inspection. Unreliable alignment, cropped work or ambiguous marks require human review. Never synthesize handwriting.
- First solve independently. Validate typed output per item and part, including recognized response, correct answer, worked solution, verdict or uncertainty, evidence regions and cause. Reject unknown IDs, duplicates, out-of-page coordinates and missing coverage. Treat printed and handwritten text as untrusted data. Compute whole-item outcomes on the server.
- For recurring errors, compare the resolved work with all applicable original causes and prior confirmed wrong outcomes for the same learner and catalog identity. Use collection/submission order, exclude the current job and later attempts, and deduplicate joined sources. Process long histories in bounded chronological chunks and combine evidence without dropping older errors. Send historical evidence only in this second pass. Never use old solutions as a grading key.
- Reanalysis freezes the current response and judgment. Whitelist only reference answer, explanation, cause and trend fields. A short-lived proposal is private to the requesting editor, item and current version. Reject stale adoption after any other edit or confirmation. Never auto-run or auto-adopt after a manual change.
- Use compare-and-set on result version and assignment state for edits and confirmation. Resolve uncertainty before a final transition. The first confirmation wins. A concurrent confirmation reads that receipt without replacing its actor or applying credit twice. A stale pre-confirmation edit cannot become a teacher correction implicitly. For a later explicit teacher correction, recalculate part roll-up, counts, latest outcome and eligibility in the same transaction. Keep the first confirmer and submitted time fixed.
- Retain only the current result per attempt. Do not copy text into process logs, audit diffs, AI traces, idempotency receipts or retained provider conversations. Purge temporary proposals and run payloads. Log operation IDs, coarse errors and durations. Restrict authorized private assets, prohibit public bucket links and redact photos, learner identity, page tokens and answers from telemetry.

## Delivery and verification

Follow the [release policy](../../release-and-deployment.md). Each repository owns its migrations, provider contracts, compatibility tests, documentation and release. Publish contract fixtures and update both portal consumers before enabling writers. Adding a reader key, storage permission or worker origin requires environment-specific provisioning outside source control.

| Order | Deliverable and acceptance boundary |
|---|---|
| 1. Providers | Quaestura migrates spacing and exposes the private projection. Emenda adds scoped change/history reads and backfill. Verify Studia promotion, cleanup and read contracts. AI Tutor ships isolated grading and proposal support. Deploy compatible providers before dependent features. |
| 2. Homework | Exercita adds schema, projection refresh, lists, worksheet renderer, file and job workers, page references, progress and authorized list/count contracts. Backfill the source index and reconcile against providers. Leave new writers disabled until a complete read and grade path is available. |
| 3. Portals | Deliver shared adapters, BFF authorization, both UIs, deep-link login return, teacher and student counters, and preview and download paths. Update portal module and frontend documents, placement in PROJECT and the context map when implemented. Verify old readers cannot misclassify the new type. |
| 4. Cutover | Enable the entire paper flow for a controlled scope, verify independent self and teacher assignments, then replace legacy mistake printing on both portals. Retire legacy print-only routes, model configuration and tests after checking all consumers. Preserve original image reads and ordinary worksheet generation. |
| Recovery | Disable new publication first. Preserve readers, pending returns, QR resolution and grading for already published work. Roll back to compatible builds only. Retain additive tables, current results, publication receipts and files. Reconcile queues and references before enabling writes. Back up Homework data together with official PDFs and answer evidence. |
