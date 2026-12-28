# Student exam archive

The student destination 收录 opens 错题本. The 考试档案 section lists a learner's exams by exam date and allows subject filtering. A worksheet reminder or guide opens the existing mistake book. A student can switch sections while composing a worksheet. The mistake book groups 1–30 ordered photos per upload and keeps them available after review. See [worksheet archives](../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md).

## Archive flow

Select one to sixty ordered JPEG/PNG photos directly above the archive. The picker supports drag and drop, page preview, reorder, removal and clearing. Save sends the ordered page receipts with all five metadata fields null. The saved paper opens immediately. 继续上传 opens the next file selection. A failed save keeps the draft for retry. Leaving the portal while photos are chosen asks first.

The picker flags duplicate positions before save. A page already archived in an exam links back to the original paper. A page found only in the mistake book can be reused after explicit confirmation. Removing flagged pages is a separate action. No page is silently omitted.

The whole 上传试卷 area opens the photo picker. In detail, the pinned 返回试卷列表 action replaces the collection switch. Returning without changes restores the list position and subject filter. The detail offers a subject shortcut on unclassified papers. 编辑考试资料 can set, change or clear the title, subject, exam date, earned score and maximum score without uploading pages again. An assigned subject makes the paper and its scores visible to [linked teachers of that subject](../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md#teacher-exam-archive). The portal never derives a subject from a filter, an individual question or the uploader’s identity. Untitled exams display 未命名试卷. Undated exams appear under 未注明日期. Papers without a subject appear under 全部.

Each page uses the shared worksheet upload policy. The uploader displays the share of bytes sent, the current page percentage and a check on each stored page. The BFF caps the effective request at 15 MiB. Pages above the storage targets can be normalized on the client or in Emenda; the archive viewer opens the stored version. The portal can read each original independently, including after a related worksheet task has been reviewed or removed. Saving an exam sends no extraction request.

Emenda stores exams, page IDs and private image bytes. The portal verifies the current account-to-student mapping and signs each call with its existing Emenda caller credentials. Near-visible list rows load first-page thumbnails. From 768px the page is sized so that its page numbers and arrows are on the first screen. Horizontal swipes move the pages of the inline viewer and stop at the first and last one. The detail and zoom share a medium preview, and 查看原图 requests the selected original. Saving a paper uses an idempotent exam ID and preserves subsequent metadata changes on replay.

When an analysis exists, the detail can show its result counts. Families can view saved originals regardless of job state. Only trusted integrations can request analysis. There are no learner start, retry or whole-paper reanalysis actions. Confirmed questions use the existing mistake review workflow.

## Overall and section scores

Use 编辑考试资料 for the overall earned score and maximum, or choose A、B 卷分别计分. An assigned teacher can use 填写成绩 on the same paper. Each section has an optional earned score and maximum. A recorded zero counts. Each combined value appears only after both corresponding fields have been filled in. The service computes the totals. Returning to overall scoring and saving removes the section breakdown. Existing overall-only papers keep their marks. No split is inferred from handwriting or annotations.

Scores and metadata use the latest scoreToken. Reopen the paper after a conflict. A subject-only change preserves all four section values. Scores do not approve or alter mistakes.

## Annotated PDF

Under 导出 PDF, choose 标准批注版 for the current paper or 完整分析版 for the published report, its frozen scores and marked originals. A confirmed-material compilation, when offered, names the omissions. Draft previews require a separate teacher permission. Save or discard outstanding edits before choosing an edition. For complete exports see [private download routes](../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md#private-pdf-downloads).

Both portals support the standard browser workflow independently of the report service. Finish editing and save marks before exporting. The download uses the displayed exam metadata, including available section scores, and reads each authorized original and its saved annotation document in order. Hiding the overlay does not suppress marks in the PDF. Each page becomes an A4 photo page in the matching orientation. Chinese text and pen strokes are rendered in the browser. The PDF is a printable snapshot without editable layers or searchable text. A failed page stops the download. Cancel or close the viewer to abandon the export. The workflow stores no new paper image or PDF on the server.

## Page annotations

Teachers managing a learner and assigned the paper subject can annotate any archived page, including earlier uploads. Their shared layer supports pen, check and text marks. Teachers can reopen a saved page, select, move, resize or remove individual marks and add new ones. Undo applies to the current page session. Only the latest document persists. Changes are immediately visible on the next read. Scores, original bytes and extraction inputs remain independent.

Both portals read the [page document and summary](../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md#teacher-exam-archive). The student portal checks account mapping and exposes only GET for these resources. Marks are visible by default in inline and zoom views and can be hidden for comparison. A page without annotations still opens normally.

Exam text scales with the paper in the editor and both viewers. **本页批注** repeats the visible page's text at reading size beneath the gallery. Hiding marks also hides this section. Switching pages clears the previous text while the next document loads.

## Linked mistakes

The exam detail opens the confirmed mistake list with its exam ID. `GET /api/mistake/list?studentId=...&examId=...` uses the same filter for rows and total. `GET /api/mistake/{id}` includes an optional `sourceExam` with the ID and current title. Selecting it opens the original paper, including after task deletion. Untitled exams show 未命名试卷. Ordinary uploads and ambiguous historical sources have no exam link. A closed task reports completed review only when its archive state is known.

## Deployment

For offline grading, see [manually reviewed exam images](../../../../docs/release-and-deployment.md#manually-reviewed-exam-images) for preflight checks and verification of the review links.

Deploy Emenda with schema 43, mistake-http-v15 and emenda-extraction-v26 first. Upgrade both portal APIs before their web clients. Existing papers require no re-upload or annotation backfill. Follow the [staged rollout](../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md#exact-page-checks). Back up the database and private bucket together. Audit and recover historical worksheets with Emenda before switching to this portal API and web app. Keep the configured service URL, API key, caller and student assertion signer. Each public page upload uses ordinary API ingress and has a 15 MiB cap.

## Published reports and corrections

The [report and correction routes](../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md#exam-report-and-corrections-routes) require current student association and a classified exam. Families can read published revisions, publication history and confirmed corrections scoped to one exam. Draft, preview and publish routes exist only on the teacher portal. The existing extraction result remains at `/analysis`.
