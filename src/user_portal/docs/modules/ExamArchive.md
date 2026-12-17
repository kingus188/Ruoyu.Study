# Student exam archive

The student destination 收录 opens 错题本. The 考试档案 section lists a learner's exams by exam date and allows subject filtering. A worksheet reminder or guide opens the existing mistake book. A student can switch sections while composing a worksheet. The mistake book groups 1–30 ordered photos per upload and keeps them available after review. See [worksheet archives](../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md).

## Archive flow

Select one to sixty ordered JPEG/PNG photos directly above the archive. The picker supports drag and drop, page preview, reorder, removal and clearing. Save sends the ordered page receipts with all five metadata fields null. The saved paper opens immediately. 继续上传 opens the next file selection. A failed save keeps the draft for retry.

The picker flags duplicate positions before save. A page already archived in an exam links back to the original paper. A page found only in the mistake book can be reused after explicit confirmation. Removing flagged pages is a separate action. No page is silently omitted.

The whole 上传试卷 area opens the photo picker. In detail, the pinned 返回试卷列表 action replaces the collection switch. Returning without changes restores the list position and subject filter. The detail offers a subject shortcut on unclassified papers. 编辑考试资料 can set, change or clear the title, subject, exam date, earned score and maximum score without uploading pages again. An assigned subject makes the paper and its scores visible to [linked teachers of that subject](../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md#teacher-exam-archive). The portal never derives a subject from a filter, an individual question or the uploader’s identity. Untitled exams display 未命名试卷. Undated exams appear under 未注明日期. Papers without a subject appear under 全部.

Each page uses the shared worksheet upload policy. The uploader displays the share of bytes sent, the current page percentage and a check on each stored page. The BFF caps the effective request at 15 MiB. Pages above the storage targets can be normalized on the client or in Emenda; the archive viewer opens the stored version. The portal can read each original independently, including after a related worksheet task has been reviewed or removed. Saving an exam sends no extraction request.

Emenda stores exams, page IDs and private image bytes. The portal verifies the current account-to-student mapping and signs each call with its existing Emenda caller credentials. Near-visible list rows load first-page thumbnails. Horizontal swipes on the inline viewer stop at the first and last pages. The detail and zoom share a medium preview, and 查看原图 requests the selected original. Saving a paper uses an idempotent exam ID and preserves subsequent metadata changes on replay.

When an analysis exists, the detail can show its result counts. Families can view saved originals regardless of job state. Only trusted integrations can request analysis. There are no learner start, retry or whole-paper reanalysis actions. Confirmed questions use the existing mistake review workflow.

## Linked mistakes

The exam detail opens the confirmed mistake list with its exam ID. `GET /api/mistake/list?studentId=...&examId=...` uses the same filter for rows and total. `GET /api/mistake/{id}` includes an optional `sourceExam` with the ID and current title. Selecting it opens the original paper, including after task deletion. Untitled exams show 未命名试卷. Ordinary uploads and ambiguous historical sources have no exam link. A closed task reports completed review only when its archive state is known.

## Deployment

Deploy Emenda with schema 42, mistake-http-v15 and emenda-extraction-v25 first. Follow the [staged rollout](../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md#exact-page-checks). Back up the database and private bucket together. Audit and recover historical worksheets with Emenda before switching to this portal API and web app. Keep the configured service URL, API key, caller and student assertion signer. Each public page upload uses ordinary API ingress and has a 15 MiB cap.
