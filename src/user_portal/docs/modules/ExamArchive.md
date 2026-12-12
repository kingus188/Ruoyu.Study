# Student exam archive

The student destination 收录 opens 错题本. Its other section, 考试档案, lists a learner's exams by exam date and allows subject filtering. A worksheet reminder or guide opens the existing mistake book. A student can switch sections while composing a worksheet. The existing upload, manual analysis, review, failure, retry, and archive behavior belongs to the mistake workspace.

## Archive flow

Select one to sixty ordered JPEG/PNG photos directly above the archive. The picker supports drag and drop, page preview, reorder, removal and clearing. Save sends the ordered page receipts with all five metadata fields null. The saved paper opens immediately. 继续上传 opens the next file selection. A failed save keeps the draft for retry.

The whole 上传试卷 area opens the photo picker. In detail, the pinned 返回试卷列表 action replaces the collection switch. Returning without changes restores the list position and subject filter. The detail offers a subject shortcut on unclassified papers. 编辑考试资料 can set, change or clear the title, subject, exam date, earned score and maximum score without uploading pages again. An assigned subject makes the paper and its scores visible to [linked teachers of that subject](../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md#teacher-exam-archive). The portal never derives a subject from a filter, an individual question or the uploader’s identity. Untitled exams display 未命名试卷. Undated exams appear under 未注明日期. Papers without a subject appear under 全部.

Each page uses the shared worksheet upload policy. The uploader displays the share of bytes sent, the current page percentage and a check on each stored page. The BFF caps the effective request at 15 MiB. Pages above the storage targets can be normalized on the client or in Emenda; the archive viewer opens the stored version. The portal can read each original independently, including after a related worksheet task has been reviewed or removed. Saving an exam sends no extraction request.

Emenda stores exams, page IDs and private image bytes. The portal verifies the current account-to-student mapping and signs each call with its existing Emenda caller credentials. Near-visible list rows load first-page thumbnails. Horizontal swipes on the inline viewer stop at the first and last pages. The detail and zoom share a medium preview, and 查看原图 requests the selected original. Saving a paper uses an idempotent exam ID and preserves subsequent metadata changes on replay.

Explicit analysis binds an Emenda task using the same ordered pages and leaves it waiting; it does not start recognition. The bound task appears in 上传记录 as 待分析, and the learner starts it from that card's 分析 button. The archive returns the live status, or the saved counts after the job closes. Confirmed questions use the existing mistake review workflow.

## Linked mistakes

The exam detail opens the confirmed mistake list with its exam ID. `GET /api/mistake/list?studentId=...&examId=...` uses the same filter for rows and total. `GET /api/mistake/{id}` includes an optional `sourceExam` with the ID and current title. Selecting it opens the original paper, including after task deletion. Untitled exams show 未命名试卷. Ordinary uploads and ambiguous historical sources have no exam link. A closed task reports completed review only when its archive state is known.

## Deployment

Upgrade Emenda to mistake-http-v15, extraction contract v23 and schema 40 before using exam-linked mistakes or the create-only exam analysis. Extraction contract v23 stops the exam analysis endpoint from starting the task it creates; an Emenda on v22 starts recognition as soon as the task is created, so deploy the v23 Emenda before this portal. Back up the Emenda database together with its mistakes bucket. Deploy the portal with its configured Emenda service URL, API key and student assertion signer. After switching clients, upgrade Studia to retire its empty worksheet registry. Each public upload is a single JPEG/PNG with a 15 MiB cap. Use the ordinary public API ingress.
