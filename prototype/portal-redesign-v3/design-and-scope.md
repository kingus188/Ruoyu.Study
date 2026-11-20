# Rizhi: design and feature evidence

## Design direction

“日知” gives the learning platform a calm, contemporary identity: warm white surfaces, forest green, a small citrus highlight, generous Chinese serif headings and restrained line icons. Teacher blue and assistant ochre identify roles without changing navigation or interaction conventions. The capture notebook is original inline SVG artwork; no external image, font or CDN is required.

Mobile is the primary layout. The student portal has six destinations including AI tutoring; staff portals have five. Each has a persistent bottom bar, a visible student or review context, and reachable primary actions. On wider screens the navigation becomes a sidebar. Teacher review uses a queue and detail panel; the student vocabulary screen separates daily progress from the current question. Forms use 16px input text to avoid mobile Safari focus zoom. Safe areas, reduced motion, visible keyboard focus and overlay focus containment are included.

The landing page contains captured phone previews with three role selectors. Clicking a preview or role link opens the full interactive responsive portal. Screenshots keep the gallery lightweight and avoid nested application navigation. The “原型” menu contains workflow shortcuts and explicitly marked empty/loading/error demonstrations; it is prototype tooling, not a proposed product feature.

## Review method and reuse

The review followed `PROJECT.md`, `CONTEXT-MAP.md`, context terminology, portal/module documentation, current frontend components and the BFF/domain contracts behind them. K3's mobile student, teacher and assistant interfaces were inspected in the browser; all six K3 HTML files were inventoried as reference material. The existing v2 prototype was also inspected.

This version reuses v2's local scenario fixtures, flow handlers and baseline component CSS after checking their scope. It adds an original application shell, landing page, capture compositions, design tokens and SVG artwork. It also changes behavior where the reviewed implementation requires it: same-day check-in replacement, vocabulary question direction, failed-upload recovery, per-image annotation editing and normal-homework management. It is not a backend implementation or a claim that every repository file has been individually audited.

## Repository capability map

| Area | Implemented responsibility | Prototype consequence |
| --- | --- | --- |
| Learner / Student | Student profiles, account mappings, open subjects, staged image upload, fingerprint identity, upload lifecycle, immutable acquired source snapshots and protected handoff receipts | Student selection and image collection belong to the learner; review remains a separate stage. Internal snapshot/receipt operations are not user-facing controls. |
| Vocabulary Learning, hosted in Student | One active plan per student, student/teacher control, unit ordering, daily new words, due/free review, three question directions, answer feedback/audio, memory stages, error-prone meanings, plan statistics | The student portal provides learning, plans and statistics. The teacher portal provides overview, assignment, adjustment, ending and revocation. |
| Mistake Learning | Intake/grouping, AI analysis, confirmation/return, mistake items, practices, asynchronous reanalysis, logs, source return/handoff/reconciliation | Show the currently exposed upload/review/notebook flows. Practices and administrative intake APIs do not become invented “add to revision plan” buttons. |
| Homework | Normal, periodic check-in and vocabulary-plan references; submission, grading schemes, current per-image annotation documents and process history | Keep three task types distinct. Vocabulary tasks open learning/plan controls and do not accept photos or ordinary homework grading. |
| Teaching Staff | Teacher/assistant membership, assigned subjects and associated students | Review queues span students within authorized subjects. Student-scoped notebooks, homework and vocabulary follow the selected student. |
| Shared portal BFFs | Authentication, current account, default student, password change, upload/review clients, enum options and teacher SSO | Retain account and role entry points without inventing settings modules. Authentication and SSO are simulated here. |
| Infrastructure and external products | SignaCore authentication, Lexarbor word content, S3-compatible storage; independent Emenda, Quaestura, Doctheca and StructaDoc boundaries | Do not turn independent/admin/planned services into student, teacher or assistant features. No production service is contacted. |

## Portal coverage and primary evidence

Paths below refer to the current repository implementation, not to the prototype's local data model.

| User journey | Prototype coverage | Primary evidence |
| --- | --- | --- |
| Account access | Password/SMS form switching, SMS countdown, password visibility, account page, password-change demonstration, logout, teacher entry from student account | [Student App](../../src/user_portal/frontend/src/App.vue), [shared authentication](../../src/ruoyu.common/docs/bff-shared/PortalAuthBff.md), [shared components](../../src/ruoyu.common/docs/bff-shared/FrontendShared.md) |
| Student context | Switch associated student, set default, clear an unsubmitted draft/question when switching | [Student selector](../../src/ruoyu.common/frontend/shared/components/data/StudentSelector.vue), [student auth state](../../src/user_portal/frontend/src/composables/useAuth.ts) |
| Collect images | Simulated camera, local file picker, up to nine images, duplicate demonstration, upload feedback and new local processing record | [UploadZone](../../src/ruoyu.common/frontend/shared/components/data/UploadZone.vue), [upload BFF](../../src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/ImageUploadController.cs) |
| Follow uploads | On 错题, below the upload and above confirmed mistakes (no separate student 记录 destination; an empty 处理中 shows one line): processing, awaiting teacher confirmation, returned and failed states; returned reason, append, delete image/record, resubmit; failed reupload without automatically deleting the failure | [UploadRecordDetail](../../src/ruoyu.common/frontend/shared/components/data/UploadRecordDetail.vue), [student RecordList](../../src/user_portal/frontend/src/components/RecordList.vue), [upload-record BFF](../../src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared/UploadRecordController.cs) |
| Read confirmed mistakes | Subject/grade filtering, original image browsing, root cause and confirmation status; no student reanalysis/deletion of confirmed mistakes | [Student MistakeController](../../src/user_portal/backend/WebApi/Controllers/MistakeController.cs), [student RecordList](../../src/user_portal/frontend/src/components/RecordList.vue) |
| Normal homework submission | Assignment instructions, visible grading scheme, photo submission/append, notes, reviewed result; nine per batch and 30 cumulative images | [Submission contract](../../src/user_portal/docs/modules/Homework/NormalHomeworkSubmission.md), [HomeworkDetail](../../src/user_portal/frontend/src/components/HomeworkDetail.vue) |
| Periodic check-in | Task window, daily calendar, previous photos, today's submission and replacement of today's photos without incrementing days twice | [Daily check-in contract](../../src/user_portal/docs/modules/Homework/DailyCheckInSubmission.md), [Homework context](../../src/services/ruoyu.homework/CONTEXT.md) |
| Learn vocabulary | Separate new/in-scope/all-due counts, three question directions during review, unknown/wrong/correct feedback, spelling inputs, audio demonstration, keyboard shortcuts, free review without a plan. Study runs in a full-screen focus layer: one question per screen, exit and mode progress at the top, answer controls fixed in the thumb zone, and feedback shown only by the option marks (no separate result banner) | [Daily learning](../../src/user_portal/docs/modules/Vocabulary/DailyLearning.md), [Free review](../../src/user_portal/docs/modules/Vocabulary/FreeReview.md), [question model](https://gitee.com/philfanzhou/Ruoyu.Study/blob/7ae1659d/src/services/ruoyu.student/src/Domain/Models/VocabDailyModels.cs) |
| Student plan controls | Select book/units in order, 1–200 daily new words, student-owned plan editing/ending; student may only increase daily new words on a teacher-controlled plan | [Plan contract](../../src/user_portal/docs/modules/Vocabulary/Plans.md), [Vocabulary context](../../docs/contexts/vocabulary-learning/CONTEXT.md) |
| Vocabulary statistics | Memory stages, mastered-word count, plan learning progress and check-in rate, error-prone meanings and history-coverage caveats | [Statistics](../../src/user_portal/docs/modules/Vocabulary/Statistics.md), [Student vocabulary module](../../src/services/ruoyu.student/docs/modules/VocabularyLearning/README.md) |
| Teacher/assistant review | Subject-filtered cross-student queue, named student, images, editable subject/grade/root cause, required reason on return, individual confirmation, asynchronous reanalysis simulation | [Shared review BFF](../../src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/MistakeReviewController.cs), [ReviewDetail](../../src/ruoyu.common/frontend/shared/components/data/ReviewDetail.vue) |
| Teacher task management | Normal/check-in/vocabulary creation, student selection and per-student result; normal task editing/deletion, process history, grading/update | [Teacher homework controller](../../src/teacher_portal/backend/TeacherWebApi/Controllers/HomeworkController.cs), [CreateTaskModal](../../src/teacher_portal/frontend/src/components/CreateTaskModal.vue), [normal homework contract](../../src/teacher_portal/docs/modules/H/NormalHomeworkReview.md) |
| Teacher annotations | Selected image persists into editor and back; full-resolution original plus independent marks; drag/pinch/wheel zoom, pen/check/text, color/width, select/move/resize/delete, undo, save per image, unsaved-change confirmation | [Annotation editor](../../src/teacher_portal/frontend/src/components/HomeworkAnnotationEditor.vue), [normal homework contract](../../src/teacher_portal/docs/modules/H/NormalHomeworkReview.md), [annotation authority ADR](../../docs/adr/0007-homework-annotation-current-document.md) |
| Teacher progress and plans | Student calendars/photos, vocabulary overview/error-prone words, plan details/statistics, adjust/end/revoke | [Task progress](../../src/teacher_portal/frontend/src/components/TaskProgressModal.vue), [teacher vocabulary](../../src/teacher_portal/docs/modules/Vocabulary/TeacherVocabularyPlans.md) |
| Assistant workflow | Select student before upload, student-specific records, cross-student review, confirmed notebook and staff reanalysis; no empty homework/document/question-bank modules | [Assistant App](../../src/assistant_portal/frontend/src/App.vue), [assistant frontend spec](../../src/assistant_portal/frontend/docs/frontend-spec.md) |

## Changes from K3 and corrections to v2

| Reference presentation | Decision in Rizhi | Reason |
| --- | --- | --- |
| Notification bell, notification settings and implied return notifications | Omitted | No notification interface is implemented for these portals. Return reasons are visible on upload records. |
| Weekly mistake growth/trend, streaks, today-reviewed counts and assistant productivity statistics | Omitted | The required aggregate data is absent. Queue/list counts shown here come from the corresponding local demonstration lists. |
| AI confidence percentages and recognition percentages | Omitted | Confidence and AI processing progress are not exposed. Upload transfer feedback is a separate, simulated interaction. |
| Batch mistake approval and student filtering of the pending queue | Omitted | Current review is individual; pending-items is a subject-scoped queue across students. The header now explicitly says “全部学生的审核队列”. |
| Student “add to revision plan” and AI reanalysis | Omitted | These are not student notebook controls. Teacher/assistant reanalysis is retained. |
| Bind/add children and administrator management screens | Omitted | Associations and administration belong to authorized administrative workflows. |
| Ordinary homework “18/24 submitted” summaries and student-visible teacher names | Omitted | Do not substitute batch/teacher metadata that the current student contract does not provide. |
| Nine-image ordinary homework limit | Corrected | Nine per batch; 30 images per homework, including append after review. |
| One check-in submission per day in v2 | Corrected | Today's photos can be replaced. Replacing keeps one daily submission and does not increase completed days. Past/future dates remain unavailable for submission. |
| Separate student 记录 destination in earlier versions | Merged into 错题, which is the landing page | Student uploads only feed mistakes; homework is submitted per task. Upload, 处理中 and confirmed mistakes now share one page, and old `#/records` links open 错题. |
| Automatically delete a failed upload before retaking in v2 | Removed | Current portal recovery offers reupload; automatically deleting the failure is an unnecessary side effect. Returned-record deletion remains available. |
| Any question direction for a new word in v2 | Corrected | First presentation is English-to-Chinese. Review demonstrates the three directions. |
| Flat homework images and annotation-count storage in v2 | Replaced | One selected original, per-image current mark documents, editable individual marks, independent save and grading, and index continuity. No annotation version/count badge is introduced. |
| Missing normal-homework management in v2 | Added | Edit requirements/deadline, delete with confirmation, and inspect simulated process events are backed by the existing teacher contract. |

## Simulation limits

All records, names and statistics are fixtures. No network API, token, real SMS, AI analysis, server fingerprint check, cross-tab synchronization or persistence is implemented. The file picker only previews selected local images using object URLs. Camera actions generate sample worksheets. Browser speech synthesis stands in for the signed audio endpoint. Auth accepts demonstration values; no real credential should be entered.

The editor's marks are stored as normalized coordinates in page memory per image. It demonstrates the current-document interaction model, but does not implement the production annotation schema, edit-token concurrency or storage. History shown after editing/saving/grading is generated locally from those actions. Some sample task data is shared narratively across portals; page instances do not exchange changes.

Pagination, service errors and empty states are design demonstrations, not backend integration. There is no production deployment or change to the current frontend theme/specification. Integration should reuse the existing Vue components, auth cancellation, ownership checks and BFF clients rather than replacing them with this static implementation.

## Requested AI tutoring demonstration

`parent.html#/tutor` mirrors the production User Portal: on phones and tablets opening it enters a full-screen conversation layer, like vocabulary study; on desktop (≥ 1024px) the conversation and vocabulary study stay in the page beside the navigation rail, without an exit button for the tutor. The top bar has only exit, the title, the current student (tap to switch) and “新对话”. Exit or Escape returns to the previous destination and asks first when a conversation exists. The empty state is just “有什么想问的？”, with no example shortcut or disclaimer. The composer is one row: a single image button (the system picker offers camera and album), an auto-growing field and send/stop.

The paper and Rizhi prototypes share one local demo. Any question or photo shows a typing indicator, then streams a fixed step-by-step answer (length 11 cm, width 6 cm) behind a caret; follow-ups get two further fixed replies. Replies can be stopped, and a jump-to-latest button appears when reading earlier content. Local images must be at most 15 MB and are previews only; nothing is recognised or solved. The K3 prototype keeps its earlier teaching-style design.

This is an explicit prototype-only addition requested by the user, beyond current implemented portal capabilities. It adds no production frontend, API, AI/OCR integration, persistence or learning-record mutation. Changing student, starting a new conversation or leaving clears the conversation, cancels an unfinished response and releases image URLs.

## Phrase fill review design

The student fill-letter review now follows the approved phrase layout: whitespace separates complete word groups, punctuation stays inside its word, and blank order follows the original character positions. Sufficient height gives each word a centered row. When the visual viewport shrinks, including a keyboard resize without a layout-viewport resize, complete words pack into fewer rows. At 600px or less, the header, prompt and actions become compact and unused audio/answer placeholders collapse. The question area scrolls locally when needed, keeps the focused blank visible and leaves the prompt reachable at its top; bottom actions follow the visual viewport.

Visible instructions such as “填写缺少的字母”, phrase word counts and grouping explanations are omitted. Word/blank labels remain available to assistive technology. Typing advances between blanks across words; empty Backspace clears the previous blank, paste distributes letters, and IME composition does not submit. Answer feedback retains the complete phrase and unlocked audio. The “原型 → 短语填词” shortcut and `parent.html?phrase=1#/vocab/today` cycle five local examples. Their layout/input helper is mirrored in K3 so each prototype can still be served independently or opened directly from a file.
