# ADR-0045 Prevent duplicate worksheet and exam pages

Accepted, 2026-12-17. Extends [ADR-0042](./0042-independent-worksheet-archives.md).

## Why check at archive save

The [shared uploader](../../src/ruoyu.common/frontend/shared/composables/worksheetPages.ts) retains receipts for retries of the same `File`. Emenda computes SHA-256 after image preparation and derives a stable `imageId` for each student and digest. A receipt proves a page was registered. A student can still abandon a draft, include a receipt twice or submit the same photos under a new archive UUID. Only a committed archive establishes prior use.

Use the existing Emenda page identity for both destinations. Compare exact stored bytes. Renaming a file has no effect. Resizing or re-encoding on different devices can produce different bytes even from the same source. A new photograph of the same question or a changed answer must remain eligible. No visual similarity search, OCR or history download is required.

## What the student sees

| Selection | Result |
| --- | --- |
| The same photo twice in a draft | Mark both positions and offer to keep the first occurrence. Preserve all other pages in order. Block save while duplicates remain. |
| A page already saved in the same destination | Show the existing archive and page number. Offer to open it or remove the duplicate from the draft. A complete repeat, even reordered, creates no record. |
| Only some pages overlap | Keep the entire draft and its receipts. Require the student to resolve the flagged pages before saving. Never silently shorten a paper or save only the new pages. |
| A page exists only in the other destination | Offer explicit reuse in the new destination, so a worksheet photo can remain part of a complete exam. Keep the two records, visibility rules and analysis histories independent. |
| An interrupted upload or a lost save response | Resume with valid receipts. Replay the unchanged save under its original UUID before applying any new duplicate rule. |

Reusing a page means referencing its existing receipt. Emenda retains its existing archive-specific file placement. Existing storage placement and analysis dispatch remain unchanged.

## One check for the batch

1. In the shared picker, compare SHA-256 digests of selected files in the background, one bounded read at a time. Cache digests per file for the draft. Skip local hashing for oversized inputs or unsupported browsers and check returned IDs instead. Clear state on student or session change. Always check the ordered receipts again after preparation.
2. To avoid transferring known duplicates, allow one optional signed `POST /api/students/{student}/worksheet-pages/check` through the User Portal with at most 60 candidate digests and the destination. Use locally available digests without preparing photos twice. Emenda derives candidate IDs, checks the full registered digest and returns matches only for readable, committed archives. A miss, unavailable precheck or changed bytes follow the ordinary upload path. An unverified source digest must never reserve a page or grant read access.
3. Keep the existing [signed collection boundary](../../src/ruoyu.common/docs/bff-shared/EmendaExtraction.md#signed-archive-access). The BFF validates the account mapping. Emenda derives the student and caller from verified credentials and checks the destination limit of 30 worksheet or 60 exam pages. Return only input positions, match kind, authorized archive ID and page position, plus the receipt for permitted reuse. Never expose another caller's private worksheet, object paths or arbitrary upstream error content.
4. Save through the existing archive PUT with ordered receipts. Explicit cross-destination reuse lists the confirmed page IDs and source archive IDs. Recheck those references in the transaction. Report unresolved matches as a typed `409 DUPLICATE_PAGES` with bounded per-page details. The BFF must allowlist and validate these details separately from ordinary UUID conflicts. Keep the draft on any conflict. Changing its page list invalidates prior confirmations and requires a fresh save ID.

## Emenda storage and concurrency

Maintain a small PostgreSQL lookup table with one representative committed use per page and visibility scope. The primary key is `(student_id, page_id, scope)`. Store `archive_id` and the one-based position. Scope is `exam` for student exams or `worksheet:<authenticated caller>` for worksheets. Use only scopes the current operation can read. Working from the shared page registry alone would block abandoned drafts. Searching the ordered arrays of every saved archive would make each check depend on history size.

The core batch lookup takes the student, at most two permitted scopes and the distinct page IDs. Keep the original positions in memory for the response. The preflight query additionally verifies the full registered digest in the same statement.

```sql
SELECT u.*
FROM unnest($3::uuid[]) AS input(id)
CROSS JOIN LATERAL (
    SELECT scope, page_id, archive_id, position
    FROM archive_page_use
    WHERE student_id = $1 AND page_id = input.id AND scope = ANY($2::text[])
    LIMIT 2
) AS u
```

Within the save transaction, retain the existing UUID and admission hash check first. An identical replay succeeds even for historical duplicates. A changed payload under the same UUID keeps its existing conflict. For a new archive, reject repeated IDs, resolve owned pages and lock their registry rows in sorted ID order. In a subsequent statement, recheck committed uses under those locks so simultaneous submissions to different destinations also see the winner. Insert destination uses in bulk under the unique key. On any conflict, roll back the entire new archive, its uses and file binding plan. Return the winning references after authorization. Run no image processing or object reads under these locks.

For `k` submitted pages and `N` indexed uses, draft grouping takes expected O(k) time after reading the selected bytes. The history check uses one database round trip and approximately O(k log N) index work for a bounded number of scopes. The index grows linearly. Cache misses and lock waits can still affect latency.

The query shape matters. In a local PostgreSQL 15.20 experiment, a filter with two array predicates and scope before page ID in the key chose a sequential scan at 10,000 rows. The lookup above used the primary key at 10,000, 100,000 and 1,000,000 synthetic uses for one student. With 60 matching IDs, p95 was 0.93–1.39 ms at one million rows across two runs. Each run used 20 warmups and 100 timed queries over loopback. These figures exclude authorization, image transfer, preparation, locking and archive writes. They inform the index choice without establishing a production latency guarantee.

## Rollout and verification

Drain old writers. Deploy Emenda schema 42 and extraction v25 with `Emenda__DuplicatePages__ObserveOnly=true` for staged upgrades. Backfill both archive types in resumable batches from their ordered page IDs, including recovered worksheets. Preserve every existing archive, choose one stable representative per key and report overlaps. Reconcile concurrent writes and verify coverage before enforcing. Job cleanup leaves uses intact. Any future archive removal must replace or release its representative atomically. Enable the BFF and picker before enforcement. Emenda enforces by default. Rollback can disable blocking while retaining the lookup data and writes.

Exercise the two save paths, caller isolation, partial overlaps, changed order, same-ID retries, concurrent saves with different IDs, and recovery of old duplicate manifests. Check that a blocked save creates no archive or copy plan. Use distinct photos in normal multi-page fixtures and retain the old repeated-ID case for replay compatibility.

Measure 1, 30 and 60 page batches over growing histories, including misses, mixed hits and a single heavy student. Inspect `EXPLAIN (ANALYZE, BUFFERS)` for indexed probes at scale. Track p95 lookup and save latency separately, lock waits, database round trips, and upload bytes avoided. Verify that a lookup reads no historical image objects. Compare with the same workload without enforcement before rollout.
