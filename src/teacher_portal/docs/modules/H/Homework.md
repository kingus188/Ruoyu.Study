# Teacher homework

Teachers may also [assign an exercise PDF from a learning report](../../../../ruoyu.common/docs/bff-shared/AnalysisArchive.md#assigning-an-exercise). Editing keeps that exercise in the assignment.

Teachers create Normal homework and check-in tasks for their managed students
from the Homework page. Each new assignment targets exactly one student.
Homework owns assignments and submissions; vocabulary settings belong to Daily
and are documented in [Teacher vocabulary plans](../Vocabulary/TeacherVocabularyPlans.md).
Normal access, review and annotation rules are maintained in
[Normal homework review](./NormalHomeworkReview.md).

## List and creation form

Without a student, the teacher sees roster help and can reload the page. The student-specific list and new assignment form become available once a student is selected.

`RecordList.vue` uses `useHomework.fetchTeacherTasks` to request
`GET /api/homework?studentId=...&page=...&size=...`. The BFF verifies managed-student
access and the persisted subject assignment regardless of the creator. Lists, counts and pagination use one assigned subject at a time. The first assigned subject opens by default. Teachers can select another assigned subject on the page.
The loaded page groups submitted Normal homework as awaiting review, pending
Normal and check-in tasks as in progress, and reviewed Normal as reviewed.
Changing students or signing out resets the status filter. Vocabulary homework
is excluded before list counting and pagination.

Cards use text, progress and scores. Normal details and the current student's
check-in progress supplement the list response. These requests share list
cancellation and generation guards; stale results cannot update a new list.

The page header opens `CreateTaskModal` (`BaseDrawer`) on desktop and mobile.
The form has Normal and check-in type cards, a scrollable body, a live preview with a
readiness list on wide screens and fixed footer actions;
visual rules are in the [frontend specification](../../../frontend/docs/frontend-spec.md).

- Homework always targets the current page student. The drawer names that student
  in its subtitle and has no student picker. Preset targets and Daily vocabulary
  selections cannot override the page selection.
- Students come from `useAuth.students`. A missing student or one no longer in the
  managed roster disables submission. The subject comes from `teacherSubjects`;
  one subject is selected automatically, multiple subjects require a choice.
- Normal requires a title, supports optional instructions and deadline, and lets
  the teacher choose the grading scheme. Check-in requires a title, duration and
  start date, with optional instructions. Field contracts are defined in
  [Homework](https://github.com/philfanzhou/Exercita/blob/main/docs/modules/Homework/Homework.md).
- Each submit sends exactly one API request. There is no multi-student loop or
  partial-success retry for homework. Pending requests disable dismissal and the
  submit action, and the handler rejects repeat submits. Changing the page student
  clears the previous homework draft and cancels its image uploads. Late create
  responses cannot clear or close the next student's form. Already dispatched
  requests still target the student captured on submit.
- Success names the student, emits `created` to refresh the list, clears the draft
  and closes the drawer. Failure leaves the same student's draft available for retry
  and displays the error under the title. Identical titles are allowed in separate
  assignments.

The shared drawer keeps Daily vocabulary targets separate from the homework
student ID. Opening or saving Daily settings does not create homework.

## HTTP boundary

The frontend uses `useAuth.apiFetch` against Teacher Portal BFF. The BFF verifies
JWT identity, teacher role, subject authorization and managed-student access.
It injects `teacherId`/`reviewerId` and canonical student IDs; client fields do not
grant permissions.

Normal creation sends `studentId` to `POST /api/homework` and receives
`{ success: true, data: { homework_id } }`. The frontend periodic payload also
uses a scalar `studentId`, serialized as `studentIds: [studentId]` for the existing
`POST /api/admin/homework/periodic` contract. Success remains
`{ homework_ids: [id] }` without an envelope.

Both the periodic BFF and Homework domain reject more than one distinct student
with HTTP 400 `HOMEWORK_SINGLE_STUDENT_REQUIRED`, before forwarding or writing
respectively. The form displays “每次只能为一名学生布置作业”. Blank IDs are removed
and case-insensitive duplicates of the same student normalize to one target;
empty selection and unauthorized students retain their existing errors. Other
errors use `{ success: false, errorCode, message }` and `getHomeworkErrorMessage`.

Old periodic clients cannot create a multi-student batch after the backend
upgrade. Normal was already a single-student API; deploy the new frontend to
remove its former repeated-request behavior. Deploy Homework and Teacher BFF
before the frontend so all periodic callers are protected by server validation.

## Question-bank worksheets

For a single student's normal homework, enter the assignment title and open the question bank. The catalog starts at the student's grade where available. Select up to 100 questions for the assignment subject across grades and filter by type, level, tag or text. Repeated question IDs remain selected once. The selected list permits reordering and removal.

The picker runs in three steps: 浏览题库, 已选题单 and 预览 A4. The dialog is headed by the assignment title. Filters sit under the search field as compact pills, and 清除筛选 resets type, level, tag and text but keeps the grade. Each question card shows its type, level and grade. Short options sit side by side. Pressing 加入题单 again on an added card (已加入) removes it. The selected list keeps the keyboard on the moved question after 上移 / 下移, or on the next question after 移除. In the homework form, the 题库题单 section shows the question count and whether the A4 PDF has been previewed. Until it has, it states that the sheet must be previewed before the homework can be assigned.

The teacher gateway forwards the ordered catalog pictures and their millimeter widths to the worksheet renderer. A picture keeps its aspect ratio within the available page or option width. Older catalogs without width metadata use 60 mm per picture.

Preview the A4 PDF before publication. Changing the title, selection or order requires reviewing a new PDF. The receipt expires after 24 hours. Assignment details offer a download of the reviewed file. The teacher BFF requires `WorksheetCatalog:Url` (Quaestura's base URL) and the matching `WorksheetCatalog:ReaderKey`. It checks the managed student and teaching subject, resolves all selected IDs again and projects only printable fields. See [ADR-0039](../../../../../docs/adr/0039-question-bank-homework-worksheets.md).

## Attachments and assignment management

Normal and check-in creation share an attachment editor: up to 9 teacher images
and 10 HTTP(S) links. Images upload to staging, retain successful uploads if a
later image fails, and block save/close while uploading. Images and links can be
removed before saving. Both creation and editing label the image section
“图片（最多 9 张）”. Teacher and student detail views display the same ordered
attachment collection with image preview and safe external links.

The detail response supplies separate `canEdit` and `canDelete` capabilities.
Only the original creator who still manages the student may edit or delete.
Other teachers managing that student and assigned that subject retain review, annotation and read access. Submitted
homework cannot be deleted, including check-in tasks with any daily submission.
The server rechecks this even if a student submits after the teacher opens the
confirmation dialog. Legacy rows with no known creator remain readable.

`HomeworkAssignmentActions` appears in the fixed header of both Normal detail and check-in progress as the 作业操作 menu. Editing and deletion are separate menu items; deletion is disabled with a reason when submissions exist. The confirmation names the assignment and requires an explicit delete action. Editing/confirmation locks dismissal of the underlying detail, and in-flight deletion locks both confirmation buttons.
Editing identifies the student, subject, status and grading scheme in compact header tags; check-in editing shows its task type instead of a grading scheme. It loads existing title, instructions, attachments and deadline/date window.
The teacher list reads `gradingType` and `maxScore` from Exercita's task summaries.
The creator can change the scheme or maximum before or after submission, even
after the deadline. The editor sends these fields only when changed and omits
the maximum outside Points. A change on reviewed work requires confirmation.
Cancellation keeps the draft. Confirmation sends `confirmResetForUpdatedAt` from
the opened detail and `expectedVersion`. Exercita checks both before returning
the work to 待批阅 with its original submission, review comments and annotations.
A stale confirmation requires reopening the assignment. Upgrade Exercita before enabling
these edits in the Teacher Portal because older services ignore the new PUT fields.

Normal displays a date-only input directly after the title and provides an explicit
clear action. New or changed dates use the end of that local calendar day
(23:59:59.999), matching creation; the UI explains the 23:59 cutoff and never asks
for hours or minutes. An untouched historical deadline keeps its exact timestamp.
Successful edits refresh server `assignedAt`; both Portal cards and
task ordering use it, falling back to `createdAt` for historical data. Original
creation timestamps remain intact.
Saving sends `expectedVersion` and explicit attachment collections. The check-in
window is locked after any submission, including legacy rows without a complete
window. Editing another field preserves the original deadline timestamp unless
the teacher explicitly changes or clears the date. Unrelated edits preserve the grading scheme, score, submission and annotations. Failed saves retain the draft. Success refreshes the detail/list;
delete requires confirmation and refreshes the list. A pending image-cleanup retry
is shown separately from successful physical cleanup. Switching tasks or closing
the view prevents a late response from closing another detail.

API, ownership, migration and cleanup contracts are authoritative in
[Homework](https://github.com/philfanzhou/Exercita/blob/main/docs/modules/Homework/Homework.md#assignment-attachments-editing-and-deletion).
These controls are exposed in Teacher Portal and consumed read-only in the student portal.

## Historical assignments and progress

Removing multi-student creation does not rewrite historical assignments. Keep
all existing homework IDs, submissions, reviews, photos and batch metadata.
New periodic tasks retain independent batch IDs; old multi-student batches and
rows without a batch ID remain readable using the existing compatibility rules.

Progress and calendar routes require a managed `studentId`. A representative homework ID is
resolved to that student's row inside the batch, preserving historical photos.

Clicking a check-in card opens `TaskProgressModal` (打卡详情). Its header is the
task's title with the student, subject and 打卡任务 tags and the task window
(“12月12日 – 12月25日 · 共 14 天”). The body starts with the calendar, then the requirements and
teacher materials. A historical batch with several students first lists them,
each with a progress bar and “已打卡 N / M 天”; choosing one shows that student's
calendar. A current task has one student and goes straight to the calendar.
`StudentCheckInCalendar` reads the calendar and draws it with the shared
`CheckInCalendar`, the same one the student portal uses: a summary with a
progress ring, today's state and chips for the current run, missed days and days
left, then one Monday-first row per week of the task window. Past days without a
check-in read as missed, and days still to come as not started. 催一下 sits beside
the summary while today is inside the window and not checked in. Days with photos
open `ImagePreview`; today is not a button, because teachers cannot submit a daily
check-in. The drawer keeps its 560px width on desktop.
Images use `/api/image?path=...&size=full` with medium thumbnails as placeholders.
Normal image annotations and review completion are separate operations.

## Verification

From the repository root, run the existing [Node/Vue checks](../../../../../tests/frontend/README.md):

```bash
node --test tests/frontend/homework-assignment-attachments.test.cjs tests/frontend/teacher-vocabulary-assign-adjust.test.cjs tests/frontend/teacher-list-pages.test.cjs tests/frontend/checkin-calendar.test.cjs tests/frontend/teacher-daily-roster.test.cjs tests/frontend/teacher-vocabulary-progress.test.cjs
```

The form tests cover single selection, one request per assignment type, failed
retry, duplicate-submit prevention and separation from Daily vocabulary settings.
The calendar tests cover the shared check-in calendar, the teacher's read-only
today and the today state that decides 催一下.
Run `npm run build` in the teacher frontend. In `backend`, run
`dotnet build TeacherPortal.sln --configuration Release` and
`dotnet test TeacherPortal.sln --configuration Release`.
`AdminHomeworkAuthorizationTests` covers rejection without forwarding, canonical
single-student IDs and authorization. Homework's domain, endpoint and repository
checks cover persistence and historical batch compatibility. Controlled tests do
not replace deployment validation of the desktop and mobile form.

Periodic progress and calendar reads first check the assignment's subject and learner. Missing or forbidden assignments return 403. An unavailable or malformed assignment lookup returns 502 before any student activity is fetched.
