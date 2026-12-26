# Paper-based mistake re-practice

**Product specification · agreed target for both portals · implementation in local branches**

[Technical design and delivery](design.md) · [Ownership decision](../../adr/0046-mistake-repractice.md) · [Platform index](../../README.md)

A student picks previous mistakes, prepares one subject's paper, assigns it as homework, prints it, works on paper and photographs the completed pages. A linked family account can submit and check the work. A teacher can also compose and assign a paper to a managed student. Everyone sees the same published assignment and confirmed results for that student within their access rights.

The following requirements consolidate the final decisions. Earlier alternatives are superseded. Chinese text in backticks identifies UI labels. Ordinary homework conventions apply where this specification is silent.

| Stage | What the user can do |
|---|---|
| [Find and select](#find-and-select) | Browse, filter, pick individual records or hand-select across pages |
| [Prepare a paper](#one-saved-list-per-subject) | Maintain a persistent list, get [recommendations](#recommendations), arrange and [preview](#layout-and-publication) |
| [Assign and return](#homework-and-permissions) | Print, scan any page, save photos, submit and start grading |
| [Review](#grading-and-confirmation) | Check AI findings, edit, reanalyze and confirm once |
| [Learn from history](#history-and-statistics) | See handwriting, outcomes and recurring errors in the mistake book |

## Find and select

### Access and catalog eligibility

- Start in `收录 → 错题本` or the teacher's selected student mistake book. Replace the two existing standalone mistake-print actions with this flow. Keep ordinary teacher question-bank worksheets, exams, upload review and ordinary homework available independently.
- Use the student's confirmed, visible mistakes. A teacher must manage that student and be assigned the subject. A student can use the complete flow without a teacher. A guardian acts through the existing account link to the selected student.
- Only a valid link to a current standard question in the same subject qualifies. Keep unlinked records readable. Show a disabled `未关联题库` action and exclude them from manual selection and recommendations. No automatic matching based on text or similar photos.
- Several mistakes by the same student can point to one catalog question. Keep each original record. Use one list entry, one printed question and one result per catalog question on a paper. Associate the result with **all corresponding historical mistakes**, including records outside the current filter. Show the original error count. Never transfer a result between students.
- The original mistake supplies provenance, statistics and historical evidence. The catalog supplies the clean printable stem, options, necessary figures and spacing. Exclude previous handwriting, judgments, causes, keys and explanations from the paper.

### Browse and filter

Order by mistake collection time, newest first. Offer no sort control. A small `筛选` button opens a panel. Keep the subject switch and all other filter controls inside it. Show a compact active-filter count when applied. Provide apply and one-action reset to all accessible records.

| Dimension | Available choices |
|---|---|
| Subject | Accessible subjects |
| Grade | Available grades |
| Collection date | Last 7 days, last 30 days, custom range |
| Re-practice status | `未重练`, `上次正确`, `上次错误`, `上次未作答` |
| Catalog link | `已关联`, `未关联` |

Allow multiple values per dimension. Match any selected value inside a dimension and every active dimension. Empty dimensions impose no restriction. Retain applied filters for the current session, including detail and list round trips. Reset on a new login and isolate switches of student or role. Omit knowledge point, source exam and basket membership as filter dimensions. This does not remove the existing exam-scoped mistake view.

Filter by the last confirmed outcome independently of whether a new original error reopened recommendation eligibility. Show the [counters and latest result](#history-and-statistics) on cards. Keep the normal card detail and photo preview actions usable.

### Two ways to add

1. In list or detail, use `加入组卷` (shown with a plus icon). The action changes to `已加入` and can remove that entry in single-item mode.
2. Use `批量选择` for explicit hand-picking. **No select-all action**, including per page. Disable `已加入` rows. Keep choices across pagination and add them in one operation. Before applying a changed filter or reset with pending selections, warn that choices will be cleared. Cancel preserves both choices and filters. Confirm clears the unsaved choices only.

Manual selection of an item already on an unfinished assignment remains possible with a warning. Mark all duplicate rows consistently. Group mixed-subject additions by subject. A floating `待组卷` button shows the current total of distinct saved entries across subjects, updates on changes and opens a dedicated page.

## One saved list per subject

**The list is the draft.** It persists across sign-in and devices. There is no second draft collection, separate save step or list of versions. The learner has one list per subject. Each teacher has a separate list per managed student and subject. Even a person with both roles has distinct workspaces. Selection or publication in one workspace never clears another.

| Rule | Required behavior |
|---|---|
| Capacity | Up to 100 distinct questions per subject in each workspace. Deduplicate before counting. If an addition exceeds capacity, add nothing, show remaining capacity by affected subject and retain manual choices for adjustment. Never truncate the request. |
| Selection | A paper contains 1–20 checked questions in one subject. Initially check the first 20 in list order, or all if fewer. New entries append and start checked while room remains. At 20, prevent more checks and explain that an existing choice must be unchecked first. Unchecked entries stay available. |
| Editing | Autosave checks, order, spacing overrides, page breaks and editable title. Reopening restores explicit changes. Show counts, allow removal and allow clearing the list. Default order is addition order. Support drag reordering and one-action shuffle. |
| Invalid links | Silently remove entries whose catalog question is deleted or whose link has ceased to qualify. Do not remove an entry while another valid mistake for the student still links to the question. |
| Successful assignment | Remove only the published entries from the publisher's list. Keep the remaining order and layout settings, then check the first 20 remaining entries or all if fewer. An empty remainder leaves no draft content. Preview, abandonment and failed publication consume nothing. |

### Recommendations

Run `系统推荐` within a subject on the same page. Only consider eligible distinct questions for that student. Exclude saved entries and questions in **any** unfinished re-practice assignment for the student, regardless of creator. Canceled and confirmed assignments no longer block eligibility.

1. Prefer the latest confirmed outcome `错误`.
2. Then take the latest confirmed outcome `未作答`.
3. Fill from `未重练`, including new mistakes collected after a successful attempt. Keep the prior successful history visible.

Use the latest **submission** time among confirmed results. A new original error after a correct result reopens eligibility based on the **collection timestamp**, even for a backdated exam. A recorded blank belongs to the second group even when the actual attempt count is zero. Never silently fill a shortage with previously correct questions.

- Show the eligible groups in the recommendation panel. Use the priority order above across the selected groups. Offer 5, 10, 15, 20 and custom sizes from 1 to 20. Default to 10. Within each group use oldest first by default, newest first or random. This order is independent of the mistake book's fixed order.
- Show a preview with a reason per suggestion. Allow unchecking, `换一题` for one row and `重新推荐` for the batch. Preserve other rows when replacing one. Avoid repeats throughout that round, including discarded suggestions. On exhaustion offer an explicit restart. If only six qualify for ten, show six and explain the shortage.
- Only confirmed suggestions enter the saved list. Apply the same uniqueness, capacity and checked-count rules as manual additions. Abandoning suggestions changes nothing.

## Layout and publication

Start with an editable generated subject/date title. Use one title for the PDF and homework. Let the user edit the list, open a **separate** `试卷预览` page, adjust the layout there with the page in view, or return to edit the selection and repeat. Recompute the layout as edits are made so the preview always reflects the latest values. Invalidate stale previews.

While an edit is saved and the layout regenerated, keep the last page thumbnail dimmed and unopenable under an `正在更新预览…` notice (`正在生成预览…` before the first one), and say so in the always-visible footer, which otherwise shows the page count. A failed regeneration shows `预览更新失败` with a retry in place of the thumbnail status. An out-of-range picture width, or an empty or non-numeric answer space, is rejected beside its own field, which names the accepted range and returns to the last valid value; an empty answer space never means 0 mm. Focusing, scrolling over or leaving a millimetre field without a new value saves nothing and does not regenerate the layout. In the separate preview page, the current page stays in place while the next one loads, and pages already loaded are shown again without another request. A page fits the window whole and can be enlarged. When the paper has several pages, the others load one by one after the open page, a page rail shows them from 601 px, and arrow keys or a sideways swipe turn the page.

| Catalog question type | Initial answer space below the question |
|---|---:|
| Choice, including single and multiple | 5 mm |
| Fill-in | 10 mm |
| Calculation | 40 mm |
| Worked response | 80 mm |

The catalog owns the per-question default, including initialization of historical records. Support direct numeric input, 5 mm decrement/increment, minimum 0 mm and reset to the catalog default. A literal zero is valid.

Set re-practice stems and options in 10 pt Song type. Each catalog picture has its own print width in millimeters. New pictures default to 60 mm. Preserve existing catalog widths and draft overrides. In the draft, students and teachers can enter a value from 1 to 182 mm, adjust in 5 mm steps or restore the catalog width independently for each image. Preserve proportions, image order and the placement of referenced option pictures. Fit oversized images within the printable bounds.

Arrange short choices side by side in reading order. For a four-option question, use one row if all four fit, two rows of two if they fit in pairs, and one option per row otherwise. Measure the labels, text, inline math and pictures at print size. Keep explicit line breaks and display equations in a single column.

Prefer a standalone illustration on the right of the stem when the text fits comfortably beside it. Allow short choices alongside a tall figure if the complete option grid fits. Otherwise keep the choices below. Center wide illustrations on a separate line below the stem. Preserve inline references and the configured print dimensions. Automatic positioning changes neither the catalog nor the saved draft.

Draft changes remain private through preview. Saving print defaults requires no extra notice or confirmation. Once the student or teacher confirms publication and the official PDF and assignment are saved, update only the changed answer spaces and per-picture print widths. Preserve the original images, image order, stems, options and answers. Page breaks, title and question order remain specific to the paper. Unchecked items, abandoned previews, unresolved overlaps, failed publications and reprints never update the catalog.

- Fixed A4 portrait, single column. Number questions consecutively in selected order. Keep each question, its figures and answer space together. If the block fits a fresh page but not the remaining space, move it. Split only an oversized block. Provide `另起一页` per question, off by default.
- The header contains only the title and the unique page QR code. The footer contains paper number and current/total page numbers. Reserve the same header space in preview. Provide no answer PDF.
- On `确认布置作业`, recheck the selected items against all other open assignments. Identify overlaps and allow either explicit continuation or removal from this paper and a fresh preview. This covers another author publishing after selection.
- After confirmation, generate the official QR-bearing PDF, publish one homework item and allow forwarding to WeChat, printing and download. The confirm button says that the official paper is being generated. The assignment then opens on handing out the paper, and `转发到微信` stays its main action until the first answer photo arrives. Forwarding sends only the PDF through the system share sheet where the browser can share files. Elsewhere it downloads the PDF and lists the steps for sending it in WeChat, with a short message to copy. Inside WeChat's own browser it explains how to open the page in the phone's browser. A canceled paper can only be downloaded. Preview alone never creates homework or offers formal forwarding, print or download. Reprints use the same file. No standalone mistake-print shortcut remains in either portal.
- Once published, the paper is independent of catalog content. Keep identity links for tracking. Later edits, deletion or unlinking cannot change the paper or its grading evidence. Grading uses the official PDF and the work returned by the student. Never fetch a catalog answer or saved solution for comparison.

## Homework and permissions

Use the existing student and teacher homework lists. Mix these tasks with ordinary homework, label them `错题重练` and provide a type filter in both portals. Show the same seven explanatory states directly on the cards. Completion shows total, correct, wrong and blank counts only. No score, accuracy rate or percentage.

| Card state | Meaning and available transition | Student to-do | Teacher review to-do |
|---|---|---|---|
| 待提交 | Published, including partial photo drafts. Submit complete pages or creator cancels. | Yes | No |
| 待批改 | Complete submission saved. Photos remain editable. Explicitly start AI grading. | Yes | Yes |
| 批改中 | One active grading run. Photos locked. | Yes | Yes |
| 批改失败 | Run failed. Retry or replace photos and resubmit before another start. | Yes | Yes |
| 待确认 | Successful AI run. Review, correct and confirm the paper. Photos remain locked. | Yes | Yes |
| 已完成 | First valid whole-paper confirmation. Only authorized teachers may correct results afterwards. | No | No |
| 已取消 | Pre-submission cancellation. Retain the record. Exclude it from attempt statistics. | No | No |

- Students self-assign without a deadline or overdue state. Teachers can assign to a specified student with an optional deadline, initially unset. Allow late submissions and mark `逾期提交`. Reuse ordinary homework submission timing. Starting grading or confirming never changes submission time. Show lateness alongside the lifecycle state.
- Only the creator may cancel, only before submission, including while uploading a draft. Offer to return questions to the creator's saved list, checked by default. Deduplicate and apply capacity rules. Release the recommendation block immediately, subject to other open assignments and list membership.
- Every teacher currently linked to the student and authorized for the subject receives the review task **on submission**, even before grading starts. All can view papers, photos, history and results, start grading, correct results, comment and confirm. A change of assignment or teacher access must be reflected in visibility.
- Any authorized student, guardian or teacher can perform the single final confirmation. Record that confirmer and time, remove the item from all corresponding to-dos and apply results once. Subsequent teacher corrections update statistics and recommendations without a second confirmation.

### Photograph and submit

Open the assignment from homework or scan **any page**. After login and verification of the account's link to the correct student, land directly on this assignment's upload page. Never confer access by the QR code alone.

Save photos over multiple sessions. Read the distinct paper and page identifiers, order photos automatically and flag wrong papers, duplicate and missing pages. Allow manual page selection if recognition fails. Require all pages before submission. A missing page is never evidence of an unanswered question.

Submission saves a complete return and creates the teacher to-do. **It does not start AI.** A student, guardian or authorized teacher uses `开始批改`. The family may replace individual pages before that action and after a failed run. Lock photo edits during grading and after a successful run. Inaccurate judgments in a successful run are resolved through corrections. A retry after failure may reuse the same photos.

## Grading and confirmation

Compare legible printed material in the official PDF with the corresponding handwriting in the submitted images. Solve the question independently and evaluate the work. Show the handwriting crop, recognized response, correct answer, worked solution, cause of error and analysis of progress. Support opening the full original page. For recurring errors compare **all** original mistakes and all prior finalized wrong attempts for the same learner and catalog question. Explain continuing and changing causes. Avoid claims beyond the available evidence.

Grade each subquestion separately. Use one outcome per full printed question for history, counts and future whole-question selection.

| Evidence | Whole-question outcome |
|---|---|
| Any unresolved uncertainty | Pending human decision. Block confirmation. |
| Every part correct | 正确 |
| Every part blank | 未作答 |
| Any other resolved combination, including correct plus blank | 错误 |

A single-part question follows the same rule. **Uncertain** is a review flag. A human must resolve it. Never infer a blank from a processing failure.

- Before confirmation students, guardians and authorized teachers can edit judgments, recognized work, reference answers, solutions and causes. Allow a single whole-paper confirmation after resolving all uncertain items. There is no automatic acceptance of apparently correct items.
- `重新分析` is optional and per question. Users may write causes directly. Freeze the judgment and student response. Generate only a proposed answer, explanation, cause and progress analysis. Preview the proposal. Explicit adoption replaces those fields. Dismissal leaves the current result unchanged.
- After confirmation only an authorized teacher may correct the current results, including using the same reanalysis flow. **Overwrite in place** for all edits. Retain neither the original AI output nor prior revisions, change diffs or editor histories. Preserve the original submission evidence, first final confirmer and confirmation time. Separate papers remain distinct learning records.
- The results page has no shortcut to add or reassign wrong items. Restart from the mistake book or recommendations.

## History and statistics

Index progress by student and catalog question. Preserve the original mistakes unchanged. Repeated errors during re-practice do not create extra original mistake records.

| Measure | Definition |
|---|---|
| Original errors | Distinct corresponding original wrong records. Excludes re-practice errors. |
| Actual re-practice attempts | Confirmed correct plus wrong whole questions. Excludes blanks. |
| Re-practice errors | Confirmed wrong whole questions only. |
| Unanswered | Confirmed fully blank questions, counted separately. |
| Latest result | Most recent effective submission time and outcome, including blank. Confirmation makes it effective and never reorders attempts. |

Show cumulative counters and the latest submission time and result in the mistake list. A question without any confirmed attempt shows `未重练` and its original errors only, and the unanswered count appears only above zero. In detail also list individual confirmed entries and open the corresponding question, handwriting crop, recognized text, full-page original, outcome, solution, cause and trend. Show blank entries as such. One printed item linked to three original mistakes counts once in the shared attempt history. Review corrections recompute these measures from the current result. Preserve time order when a later review corrects an older submission.

For example, three original errors followed by a wrong, blank and correct confirmed return give **three original errors, two actual attempts, one re-practice error and one blank**. A newly collected fourth error reopens recommendation eligibility without resetting those totals.

## Decision index

Use these discussion numbers to locate the consolidated rules. Where a later choice replaced an earlier one, only the final behavior applies.

| Discussion points | Authoritative section |
|---|---|
| 1–5, 9–10, 47–49, 60, 92–97 | [One saved list per subject](#one-saved-list-per-subject). The list and draft were unified, retiring the separate-draft question in 49. |
| 6–8, 17, 23, 35–36, 98–100 | [Recommendations](#recommendations) |
| 11–15, 27–28, 50–58, 62–63 | [Layout and publication](#layout-and-publication) and [eligibility](#access-and-catalog-eligibility). Publication fixes the PDF, with no grading key snapshot. |
| 16, 37–38, 79–81 | [History and statistics](#history-and-statistics) |
| 18–19, 29–30, 39–46, 59, 61, 75–78, 102–103 | [Homework and permissions](#homework-and-permissions). The withdrawn timing question 104 uses ordinary submission semantics. |
| 24–26, 31–33 | [Photograph and submit](#photograph-and-submit). The corrected lock rule in 31 and explicit start in 32 apply. |
| 20–22, 34, 40–41, 64–74 | [Grading and confirmation](#grading-and-confirmation). Decisions 70–71 supersede the proposed change history in 40. |
| 82–91, 101 | [Browse and filter](#browse-and-filter), [two ways to add](#two-ways-to-add) and [invalid links](#one-saved-list-per-subject). The final decision in 88 removes bulk select-all. |
