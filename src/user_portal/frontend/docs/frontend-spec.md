# User Portal 前端 Spec

The student portal and its administration console share the [frontend release notice](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#frontend-release-notice).

The signed-in pages load as a [separate chunk](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#sign-in-page-loading). Add new ones to `src/workspace.ts`, not as direct imports in `App.vue`.

The student profile links to the public topic directory at `/guides/index.html`. The question mark on the Book Screening card opens `/guides/book-screening.html` in a new tab. Readers can copy the article URL without any query string or fragment, or copy it manually if clipboard access fails. A signed-out recipient signs in at that address and automatically sees the article in the same tab. Both the header and footer link to the screening card under Daily → Vocabulary → Learning plan. Following either link focuses the card in the same tab so the learner can select a book or resume saved progress.

The upload card and guide directory link to the signed-in article at `/guides/worksheet-upload.html`. It covers photo order, submission and reviewing the questions found in an upload.

The directory is its own small entry (`src/guides.ts`): it needs no sign-in and does not load the portal. It and both articles follow the reader's skin. Titles, captions and screens for all three pages live in `src/utils/guides.ts`.

Each article pairs its numbered steps with a demo of five screens captured from the current student UI with sample data (`public/guides/*.webp`, 780 × 1360). An orange frame marks the control to press. Pressing it, swiping, the arrow buttons, the left and right arrow keys, the progress segments and the 图示 buttons in the steps all change the screen; the caption and the highlighted step follow. **自动播放** advances every 3.2 seconds and stops at the last screen or as soon as the reader takes over. With reduced motion, screens change without sliding. The demo stays beside the steps from 741px and sits above them on phones, where a 图示 button scrolls back to it. **保存 GIF** downloads the same screens as one animation. When the screens of either feature change, recapture its images and GIF and update the `spot` positions.

A question-bank worksheet appears as a named PDF download in the normal homework detail attachment list. It uses the active learner's authenticated homework download route.

Homework cards show `assignedAt ?? createdAt` as assignment time, with check-in
windows on a separate line. Teacher edits refresh that timestamp without changing
original creation/submission records; see [homework lists](../../docs/modules/Homework/ViewAndSubmit.md).

Confirming or removing the last pending question closes the result and refreshes the mistake book. The saved photo group remains visible.

The public /mcp/setup.html page provides terminal-first instructions, a WorkBuddy installer and a copyable prompt. The #examples link jumps to eleven learner topics. Each topic lists the required consent labels, an opening question and a follow-up. Each copy button copies only its own message. If clipboard access fails, the page selects the message for manual copying. The examples remain readable without JavaScript.

The /mcp/authorize route keeps users on the consent page through login and shows the grant form beside the connected assistants for eligible accounts. Teachers without student portal access can authorize tools for their own linked learners here. The panel loads their roster from /api/mcp/students and keeps it local to the consent page. The form displays the entire roster and explains that the assistant can list names and IDs, newly linked students are included automatically and removed links lose access. With no linked learners, teachers can retry the lookup, revoke existing grants or switch accounts.

The student profile links to this page and exposes MCP device consent under **我的 → 智能助手授权 · MCP**. One approval covers all linked students. The mistake summary permission starts selected when available. Additional learner queries appear in expandable groups from the grants catalog. Each group starts unchecked and can be selected in full or one query at a time. Unavailable choices are hidden. The code field accepts a pasted code with spaces, dashes or surrounding text. The original mistake choices stay visible when available, and the submit bar identifies the student scope and the permissions being granted. A rejected code keeps the entry and explains the error at the field. The panel lists pending and redeemed approvals. Revoking one asks for confirmation first. A redeemed grant with a current link offers **重新连接**. The owner enters a fresh pairing code with the original student scope and tools locked. Older single-student grants show only that learner during reconnection. To authorize all students, revoke the old grant and pair again. Redemption invalidates the previous device token. Device secrets and issued MCP tokens stay with the agent.

## Student collection

The student navigation label is **收录**. Its default **错题本** section preserves the existing mistake workspace. The sibling **考试档案** section stores ordered exam pages and scores via Emenda. See [Exam Archive](../../docs/modules/ExamArchive.md).

The page shows the shared **收录 COLLECTION** heading with a three-option switch at the end of its line, or under it on a phone. The embedded mistake book omits its own heading there. **学情分析** opens [read-only learning reports](../../../ruoyu.common/docs/bff-shared/AnalysisArchive.md) with subject and term filters, revision history and permitted materials.

**考试档案** uses the shared collection switch, exam browser and gallery. The student view uses a compact `WorksheetPhotoUpload` above the list. The whole upload area opens the photo picker and expands into the page organizer after selection. Select and order 1–60 pages, then press 保存 N 页. Progress covers the whole set and each individual page. There is no metadata form during upload. The saved view offers 继续上传, optional subject assignment and 编辑考试资料. Editing preserves the page in view. Changing student or account discards the draft.

The list groups papers by month and uses a first-page thumbnail, available subject, date, title, page count and any recorded score. Opening a paper replaces the collection switch with a compact navigation row. The title and earned score sit above a fit-to-frame preview with a paper margin. The sticky detail toolbar keeps the arrow button 返回试卷列表 visible while scrolling through pages, analysis and linked mistakes. Returning from an unchanged paper restores the subject filter, loaded pages and scroll position. After a save the list reloads. Detail opens with the original above the optional result counts on phones and beside them on wide screens. In the inline preview the page follows a horizontal swipe with the next one beside it, and does not wrap. The shared thumbnail strip and zoom follow the same page. 查看原图 loads that original on demand. Inline and zoom views show saved teacher marks by default. 隐藏批注 and 显示批注 switch the layer without modifying the paper. A dot identifies annotated pages. Learners have no editing controls for this layer.

Existing exam results may show counts and links to confirmed mistakes. The student portal offers no analysis controls.

In the confirmed mistake list, the **打印试卷** tool ends the record-count row. Its settings panel opens on a full-width line below the count.

See the [shared question-editing and confirmation capabilities](../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md#per-question-review-capabilities) for upload detail actions and upstream availability.

With no photos selected, the mistake-book upload is the same compact bar as the exam upload: **上传错题**, one line of guidance (同一份材料的照片一起传，也可拖入照片 · 每次最多 30 张 · JPG / PNG) and a **选择照片** button. A **?** badge at its right edge opens the upload guide. Below 580px the bar drops the button and the drag hint, and the whole bar is the tap target. A resubmission keeps the full card with its heading (退回后整组重交 or 重新上传错题照片) and explanation. Dragging files over the card highlights it, and dropped photos go to the end of the set. Selected pages appear as numbered 3:4 tiles with a capacity meter (N / 30). A trailing 继续选图 tile adds more photos. With a pointer, tiles can be dragged to reorder them. The arrow and remove buttons stay on every tile for touch and keyboard. 清空 and the primary 提交 N 张 action stay visible at the bottom of the screen while a long set scrolls. Exam uploads use the same component.

Both use [exact page checks](../../docs/modules/Image/ImageUpload.md). Mark repeated positions, let the student remove duplicates or open the previous archive, and require confirmation before reusing pages from the other destination. Preserve the order and all unremoved photos. Never start analysis during save.

**上传记录** shows only the photo groups that still concern the learner, from the first page of the list. These are groups with questions to review (**待审核**), results still to open (**查看结果**), and groups saved in the last three days without a result (**已保存**). Finished groups leave the page. When none remain, a green line reads 目前没有待处理的上传. **全部上传记录**, the last row of the card (or at the end of the green line), opens every group in a drawer, newest first, with **查看更多** for older pages. Opening a group there closes the drawer and opens its detail. The browser's Back closes the drawer too. A group found on an older page that still needs review also joins the page. Rows show the first page, upload time and page count. Recent rows read 今天 / 昨天 HH:mm, and the full timestamp is in the tooltip. A **待审核** row opens the pending questions directly. A finished group shows **已完成** even if the archive retains the original outcome counts. Returning to the browser tab refreshes the list when no detail is open. Each status is a quiet tinted tag at the end of its row, in the style of the homework tags. Only **待审核** is red, because it is the one that waits for the learner. Dividers run the full width of the card and of the history drawer.

Every upload opens the same paper panel with **返回上传记录** (`.ip-back`), the upload timestamp, page count, status badge and original pages. The badge reads **已保存** before a result is available and **已完成** after review. Pending uploads add question cards above the original pages on phones and to their right on wide screens. **查看原卷** jumps past the cards on narrow screens. Page selection and zoom work the same way in every state.

Students submit 1–30 ordered JPEG/PNG files through the worksheet page policy and receipt endpoints. The final PUT saves one archive. Preserve receipts and the group ID across an uncertain save. Only an acknowledged save clears the draft. No job is created by uploading.

The student portal keeps unsubmitted photos in page order in memory while the same student navigates between tabs. An upload failure preserves the selection for manual retry. An admission receipt clears it even if the student has navigated away. Clearing the selection, changing student or account, signing out, reloading or closing the browser page discards the draft.

The upload detail shows **待审核 N 题** from current item states. **显示已确认** includes the collapsed confirmed cards for inspection. Reopening resets the view to pending questions. Read failures remain visible and prevent a false completion message. Changes to one question do not remove the original archive.

Each completed question card leads with its subject and grade. The subject appears as a solid chip in the shared subject color, and the same color marks the card’s leading edge, so a change of subject between neighbouring questions is visible without reading the label. The printed question number follows as secondary plain text (第 N 题, or 题号未知 when absent), preserving duplicate labels and authoritative question/part order. The legacy job view displays **识别 X 题 · 收录 Y 题** from Emenda’s whole-upload summary. The collection count includes every listed question once, including uncertain answers and correct answers collected on request. A requested correct answer shows 主动收录 · 作答正确 alongside the shared 确认 action. Confirmation adds it to the archive and preserves the count. Student archive cards display the worksheet question statement alongside the crop. The detail labels the evidence 判定依据 for both correct and incorrect answers. Mistake cards show fixed-size thumbnails that open the cropped image in the zoom viewer. Crops use authenticated byte requests and revocable blob URLs, never upstream object paths; opening an upload displays its ordered [original-image gallery](../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md#per-question-review-capabilities). The current review status and root cause are fetched for the question. Confirmed questions open for inspection of the original answer and analysis.

Student/account/token changes, logout, close and unmount invalidate request generations, abort owned requests, stop polling and revoke image URLs. Late fetch, JSON, blob and finally results cannot update another context. Historical snapshots are read-only. Errors distinguish unavailable service, failed requests and conflicts; HTTP 202 is labeled as pending admission.

Item refreshes also use a per-question sequence, invalidated when saving a review, to prevent late same-detail responses from restoring stale status or root-cause drafts. The shared workspace uses the current job revision and the BFF’s canReview capability for confirmation. There is no routine rejection or whole-upload resubmission action.

Verification entry points (run after integration): `node --test tests/frontend/emenda-workspace.test.cjs` from the repository root, and each Portal's existing `npm run build`. Tests execute the real composable and compiled SFC behavior, including stale requests, unchanged ordered-photo retries, source/crop identity, multi-part order/numbering, disabled discovery, review and confirmed evidence. Prerequisite: install the existing student frontend dependencies (`npm ci`), with Node supporting `File`, `FormData` and `Response`.

For controlled browser verification, build the two Portal frontends, then run `PORT=5188 node tests/frontend/emenda-fixture.cjs`. Open `http://127.0.0.1:5188/`, `/teacher/`, log in with any nonempty fixture-only credentials, and select the student's Mistakes or staff Review page. Check desktop and 375px width, plain-text `<b>12</b>` numbering, ordered two-part crops, source retries and confirmed evidence. The loopback-only fixture uses synthetic responses; it does not establish real model accuracy or production authorization. `POST /__control` accepts `enabled`, `delay`, `failImage`, `admission` and `reviewStatus`; `/__evidence` exposes fixture request metadata without credentials. Example: `curl -X POST http://127.0.0.1:5188/__control -H 'Content-Type: application/json' -d '{"reviewStatus":2,"admission":false}'` enables a confirmed correction; set `enabled:false` then reload to verify hidden UI.


Daily learning dates use the server Beijing calendar ([ADR-0025](../../../../docs/adr/0025-server-learning-calendar.md)). Shared `ListeningCalendar` shows month totals/check-ins and separate effective passes on date selection; student entry is 日常 → 听课文, teacher entry is the selected student’s 日常 → 听课文 page. Earlier dates have no statistics. Device clock/timezone does not select the learning day.

The student listening calendar starts folded above textbook selection, showing a monthly check-in count and today's effective listening feedback. Click to expand month navigation and daily details. See [TextbookAudio](../../docs/modules/TextbookAudio.md#check-in-summary). The vocabulary strip prioritizes a positive streak, falling back to cumulative check-ins; see [CheckIns](../../docs/modules/Vocabulary/CheckIns.md#页面行为).

## Continuous daily vocabulary (current)

[ADR-0024](../../../../docs/adr/0024-vocabulary-continuous-daily-routine.md) supersedes earlier vocabulary plan lifecycle and Homework-card descriptions in this spec. Vocabulary is available through Daily (student) and Daily (teacher); both homework query screens exclude all historical vocabulary rows through server counts/pagination. Settings need at least one book ([ADR-0026](../../../../docs/adr/0026-vocabulary-plan-requires-book.md)) plus an even daily total split equally between learning and assigned review; there is no review-only option, and an empty catalog shows that no plan can be set yet. Without settings the learning page shows due-card free review and directs students to the plan tab. The long-term routine has no end action; historic learning/check-ins remain visible. Empty scope hides scope-progress percentages. Teacher creation starts from the Words overview, never the homework type selector.

Retired plan cards and VocabularyPlan homework rendering/enrichment are removed. Current settings use active only; cached clients temporarily receive latestFinished: null and explicit 409/410 rejection routes. Historical check-in/archive readers and migrations remain.

## Vocabulary notebook

学习计划 displays the [scope summary and editor](../../docs/modules/Vocabulary/Plans.md) and the [notebook](../../docs/modules/Vocabulary/Notebook.md) together. The separate 每日学习量 control edits the group size. The notebook shows counts, catalog search, photo import, word-family expansion and filtered lookup directly on the plan. Both portals use `VocabularyPlanCount`, `VocabularyPlanScope`, `VocabularyScopeBooks` and `VocabularyNotebook`. Rejected words show a 未通过 badge and the reason as plain text (no `v-html`). A rejected word can be edited and resubmitted in an inline form. A word revised during review shows a 审核时已修改 badge with the entered text (原来填写) and the note, or a generic line, as plain text.

The student notebook's lookup filters are toggle pills. Each pill shows its total until a filter or keyword is active. Matches list below the add and lookup columns, one compact row per meaning. The word, part of speech and meaning share the first line, and the added date sits at its right. Badges, the rejection reason and the 修改并重新提交 and 移除 actions follow only when present. Once the notebook is at least 760 CSS pixels wide, matches use two columns. They return to one column while a rejected word's edit form is open. The 单词筛查 card shares the notebook's tokens. It shows the current book beside a progress ring, with the words waiting to be added on a row of their own. A wide notebook places the main button at the end of the first line. Choosing a book and checking the waiting words replace the card in place. Focus moves to the new heading. Both lists end in an action bar that stays at the foot of the page while the list scrolls, and that bar also carries the list's error. Wide notebooks show two books or words to a line. A waiting word names its book only when it comes from a different book than the current one.

## AI Tutor mistake sources

The [mistake tutoring contract](../../docs/modules/AiTutor/LearningTools.md) adds typed `mistake:<UUID>` source buttons to assistant answers. Opening a source rechecks the currently selected student and uses the existing read-only mistake drawer. Other model links remain plain text; source reads and late responses are cleared on student/account change, logout, close and unmount.

## Conversation question records

Tutor answers remain streaming; question metadata arrives with saved conversation history. Complete question crops open through the selected-student BFF asset route. Mistake cards and details display plain-text question statements where Emenda provides them and are labeled as confirmed. Text-only questions need no synthetic image. Student/account changes and unmount cancel pending asset reads. Emenda conversation collection was retired (`mistake-http-v11`), so the page shows no collection counts.

## Teacher reminder links

A teacher reminder ([催一下](../../../teacher_portal/docs/modules/StudentNudge.md)) links to
`/?go=vocabulary|listening|homework&student=<id>[&id=<homeworkId>]`, parsed by
`@shared/utils/studentLink`. `App.vue` reads it once at start and removes the parameters from the
address immediately (`history.replaceState`). While the signed-in bundle is unavailable, the current
history entry keeps the destination and account ID so a reload can resume the reminder or scanned
practice link. Opening the destination, signing out or restoring another account clears it. After the session is
fully restored (including the `/me` refresh, which would otherwise pick the default student again), or
after signing in from the landing page, it switches to that student when the account is
linked to it (an unknown id is ignored and the current student stays), then opens 日常 → 背单词,
日常 → 听课文, or 作业. A homework id is handed to `HomeworkList` through `useLinkedHomework` and opened
once the list is mounted, even when it is not on the current page; a check-in link has no id and lands
on the homework list. Unknown targets or malformed ids are ignored. Permissions are unchanged: the link
only chooses where to land.

## Administration console

The console is a second Vite entry: `console/index.html` → `src/console/main.ts` → `src/console/ConsoleApp.vue`, built to `dist/console/` and served at `/console/`. It renders the shared `ConsoleShell` and shares no state, storage or code path with the student app. Behavior and deployment: [Administration console](../../docs/modules/AdminConsole.md).

## 技术栈

| 项目 | 技术 |
|------|------|
| 框架 | Vue 3 + TypeScript |
| UI 库 | 无（纯手写 CSS） |
| HTTP 客户端 | 原生 fetch API |
| 构建工具 | Vite |
| 入口 | `src/main.ts` |

---

## 项目结构

```
src/user_portal/frontend/src/
├── App.vue                          # 主应用：PortalShell + 五个一级页
├── main.ts                          # 入口
├── components/                      # Portal 独有组件（共享组件见下方引用）
│   ├── AiTutor.vue                  # 答疑（真实题目 / 图片与增量详细解答）
│   ├── DailyModules.vue             # 日常页模块卡片（背单词、听课文可切换；每日知识点即将上线）
│   ├── TutorHistory.vue             # Searchable conversation history for desktop and mobile
│   ├── TutorRecents.vue             # 答疑空页面的最近三次对话
│   ├── AiTutorAnswer.vue            # AI 回答的 Markdown / 数学公式展示，按需加载
│   ├── AiTutorMemories.vue          # 辅导记忆查看、原文核对、更正和确认删除
│   ├── TextbookAudio.vue             # 听课文：教材、课文目录与本次播放控制
│   ├── WorksheetPhotoUpload.vue     # Ordered exam photo selection and whole-set resubmission
│   ├── RecordList.vue               # 记录列表（分类筛选 + 卡片，user_portal 独有逻辑）
│   ├── RecordCard.vue               # 已确认错题 / 任务卡片（user_portal 独有：task 分支）
│   ├── RecordDetail.vue            # 记录详情（抽屉，仅 mistake/task/homework 三类；upload 走共享 UploadRecordDetail）
│   ├── HomeworkSubmitPanel.vue      # Normal homework submit/append panel inside the detail drawer
│   ├── CheckInSubmitPanel.vue       # Today's check-in panel inside the detail drawer
│   ├── PhotoPicker.vue              # Choose, check, order and replace pictures; used by both submission panels
│   ├── PhotoCount.vue               # Chosen count against the limit in the panel headers
│   ├── UploadThumbGrid.vue          # Numbered, reorderable upload tiles with state, retry and remove
│   └── VocabularyPlans.vue          # 学生词汇计划管理
├── composables/
│   ├── useAiTutor.ts                 # 请求隔离、完整历史与增量回复 / 取消
│   ├── useTutorMemories.ts           # 按学生隔离的记忆读取、版本化维护与取消
│   ├── useTextbookAudio.ts            # 独立目录读取、链接续签与媒体清理
│   ├── useVocabularyPlans.ts        # 计划/词库请求与取消竞态
│   ├── useHomeworkSubmission.ts     # Homework submit and check-in drafts shared by panel and footer
│   ├── useAuth.ts                   # 认证状态管理（核心；provide StudentContext）
│   └── useModalManager.ts           # 模态框管理
├── types/
│   └── index.ts                     # 类型定义
└── utils/
    └── record.ts                    # 记录工具函数（re-export 共享 getSubjectClass/formatTime/formatDateTime + user 独有 score/task 函数）
```

### @shared 引用（共享组件，路径 `src/ruoyu.common/frontend/shared/`）

> The app uses the shared `PortalShell` layout.
>
> 完整清单与抽取历史见 [`src/ruoyu.common/docs/bff-shared/FrontendShared.md`](../../../ruoyu.common/docs/bff-shared/FrontendShared.md)

| 类别 | 组件 / 文件 | 引用路径 |
|------|------------|---------|
| 设计系统 | `styles/ink-paper.css` | `@shared/styles/ink-paper.css`（在 `main.ts` 中先于本地 `global.css` 引入） |
| layout | `PortalShell.vue` / `ProfilePanel.vue` / `LoginLanding.vue` | `@shared/components/layout/*` |
| common 组件 | `LoginDialog.vue` | `@shared/components/common/LoginDialog.vue`（传 `role="student"`） |
| common 组件 | `ConfirmDialog.vue` / `CloseButton.vue` / `ToastDisplay.vue` / `SkeletonCard.vue` / `ListPagination.vue` | `@shared/components/common/*` |
| data 组件 | `ImagePreview.vue` | `@shared/components/data/ImagePreview.vue` (paging, zoom, loading and closing: see [FrontendShared](../../../ruoyu.common/docs/bff-shared/FrontendShared.md)) |
| data 组件 | `HomeworkAnnotationThumbnail.vue` / `HomeworkAnnotationOverlay.vue` | `@shared/components/data/*`（作业详情原图叠加教师批注；预览经 `ImagePreview` 的 `#overlay`） |
| data 组件 | `StudentSelector.vue` | `@shared/components/data/StudentSelector.vue` |
| data 组件 | `EmptyState.vue` | `@shared/components/data/EmptyState.vue` |
| data 组件 | `UploadRecordDetail.vue` | `@shared/components/data/UploadRecordDetail.vue`（upload 类型记录详情） |
| composable | `useStudentContext.ts` | `@shared/composables/useStudentContext`（由 useAuth provide） |
| composable | `useToast.ts` / `useLazyImage.ts` | `@shared/composables/*`（两端字节级一致已合并） |
| utils | `url.ts` | `@shared/utils/url`（`apiUrl` / `resolveImageUrl`；user_portal 因 `BASE_URL='/'` 不使用） |
| utils | `record.ts` | `@shared/utils/record`（`getSubjectClass` / `formatTime` / `formatDateTime`；user_portal 本地 `utils/record.ts` re-export 并保留 5 个独有函数） |

---

## 页面布局

### 整体结构（2026-10 Ink & Paper）

```
PortalShell（共享布局）
├─ Signed out: LoginLanding + LoginDialog
└─ 已登录
   ├─ 顶栏：学生切换 / 无外框的当前站点与账号菜单
   ├─ 收录 / 作业 / 日常 / 我的: one shared page heading (`.page-overline`, serif page name with a rule and English label), without an introduction or side note
   ├─ 答疑（导航首位）：AiTutor（同源认证对话、首条详细解答）
   ├─ 错题（登录后默认）：WorksheetPhotoUpload + EmendaWorkspace→ 处理中 RecordList(category="pending", embedded, compact-empty) → 已确认错题 RecordList(category="mistake", embedded, compact-empty)
   ├─ 作业：RecordList(category="homework", embedded)
   ├─ 日常：DailyModules → 背单词（VocabularyLearning / (VocabularyPlans + VocabularyNotebook) / VocabularyStats）| 听课文（TextbookAudio）
   └─ 我的：ProfilePanel（关联学生、改密、退出）
```

`RecordList` 仍保留原有分类、筛选、分页、详情、删除/补拍等全部行为；`category` 属性由父级指定并随页面挂载初始化，`embedded` 仅隐藏内部一级分类条、把宽度交给 `.ip-page` 并在桌面使用双列卡片（错题本从 640px 起按每列至少 280px 自动排列，同行卡片等高）；`compact-empty` 用于错题页“处理中”区和“错题本”归档区，列表为空时显示一行紧凑空状态（`EmptyState` 的 `compact`），首次读取时只显示读取提示；归档区的提示引导先核对上传结果。The first read starts before the first render. While the re-practice book makes its first read, the 错题本 section shows only a skeleton, for at most 3 seconds, so the page does not change layout when the book arrives; the plain archive described here appears when the book is unavailable or slower than that. The archive counts as loading while it reads the open subjects, so it shows 「正在读取错题…」 and “共 — 条记录” rather than an empty archive and a zero total. A failed read, of the subjects or of the records, shows the list error with a retry and nothing else: no empty line or empty state, and the total stays “共 — 条记录”. 考试档案 loads its first page into `homework-rows` placeholders. The upload panel is available during that read. “处理中”区不显示“共 N 条记录”统计行，条数显示在区块标题旁（App 读取 RecordList 暴露的 `totalCount`）。移动端使用底部五项导航，桌面（≥1024px）使用左侧 rail。

The student switcher selects a linked student. On the shared account page the current student's name, grade and 更换 action form one compact context block; the linked-student count belongs to the list below. Administrative ownership is explained once, and sign-out stays secondary. All existing student-selection, password, guide and sign-out events remain unchanged; see the [shared profile contract](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#布局组件componentslayout). The shared mistake book displays that student's upload panel, upload records and confirmed archive. Active upload records refresh automatically.

学生端没有单独的“记录”页：图片上传只服务错题（作业在作业页按任务提交，见 [ADR-0005](../../../../docs/adr/0005-homework-image-promotion-and-reference-ownership.md)），所以上传区、处理中的上传记录和已确认错题都放在错题页。

---

## 功能模块详细说明

### 1. 认证与登录

| 功能 | 说明 |
|------|------|
| 账号密码登录 | 每次打开默认；使用 SignaCore 账号与密码 |
| 手机号登录 | 每次打开读取本门户能力，允许时才显示切换与验证码表单 |
| 发送验证码 | 仅确认 HTTP200/布尔 success=true 后开始一个60秒倒计时；发送中禁止重复和短信提交 |
| Session 恢复 | 页面加载时从 localStorage 恢复 token 和用户数据 |
| Token 过期检测 | 解码 JWT 检查 exp，过期自动清除 |
| 401 处理 | API 返回 401 时自动清除登录状态 |
| 教师身份检测 | Login and `/me` return current teacher membership |
| SSO 跳转教师门户 | Automatic authenticated JSON POST to the teacher portal |

**状态管理**（`useAuth` composable）：

| 状态 | 类型 | 说明 |
|------|------|------|
| `isLoggedIn` | `ref<boolean>` | 是否已登录 |
| `userInfo` | `ref<UserInfo \| null>` | 用户信息 |
| `authToken` | `ref<string \| null>` | JWT Token |
| `students` | `ref<Student[]>` | 关联学生列表 |
| `selectedStudent` | `ref<Student \| null>` | 当前选中学生 |
| `isTeacher` | `ref<boolean>` | 是否有教师权限 |
| `showLoginDialog` | `ref<boolean>` | 登录弹窗显示状态 |
| `showStudentSelector` | `ref<boolean>` | 学生选择器显示状态 |

**持久化**：
- `authToken` → `localStorage('authToken')`
- `refreshToken` → `localStorage('userRefreshToken')`
- 用户数据 → `localStorage('userData')`
- 最后选中学生 → `localStorage('lastSelectedStudentId')`

共享 [LoginDialog](../../../ruoyu.common/docs/bff-shared/FrontendShared.md) 负责方式切换、当前表单校验与敏感值生命周期。两种方式只分流本门户认证请求，完整成功后复用原唯一 Token/用户/学生/科目初始化；关闭或卸载取消在途认证，迟到结果不保存状态。学生端走根路径，教职端沿用相对路径，支持子目录部署。账户凭据由 SignaCore 配置。

每次打开重新发现，加载/失败/停用时密码仍可用且不显示短信控件或说明；无能力缓存。当前短信操作遇到严格识别的停用403时返回密码并显示固定说明。发送成功才计时，输入/方式变化和关闭/成功/卸载清空并取消；迟到 fetch/JSON/finally 不能影响新弹窗或账户。完整请求归属、失败与非保证边界只在共享 [LoginDialog 合同](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#logindialog-设计说明)维护。先部署兼容 SignaCore 和三个后端，再部署前端；没有真实短信或部署验收的推定。

本功能隔离回归：仓库根执行 `node --test tests/frontend/portal-login.test.cjs`（先在学生端运行 `npm ci`）；两端各自执行 `npm run build`。浏览器受控验收入口见[测试说明](../../../../tests/frontend/README.md)。

**登录前后的页面**：
- The welcome page identifies the student portal even on phones. The sign-in button stays above the landscape in portrait. A shared guide link keeps the destination title in place of the general introduction. See the [shared dialog](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#logindialog-设计说明) for keyboard and password controls.
- 未登录时不显示一级导航，只能通过 `LoginLanding` 的登录按钮打开登录窗口；`setTab` 在未登录时只调用 `showLogin()`，不记录目标页。
- `restoreSession` 用本地 refresh token 换票期间，`isRestoringSession` 为 true，`LoginLanding` 禁用登录按钮并显示“正在恢复登录…”；换票成功直接进入登录态，被拒绝或暂时失败则恢复普通登录按钮。本地 access token 仍有效时不经过该状态。没有本地资料缓存时，`/me` 成功后同样进入登录态并写回缓存；`/me` 进行中退出登录或换账号登录，其迟到结果会被丢弃；`/me` 10 秒未响应即中止，保留已从缓存恢复的状态。
- 登录成功后进入默认一级页“错题”，页内的处理中列表与已确认错题列表挂载并加载数据；退出登录或登录过期（401）后回到 `LoginLanding`，再次登录仍从“错题”开始；答疑在没有上一页时也退回“错题”。答疑虽排在导航首位，登录后默认页仍是“错题”。
- A sign-in requested for upload opens the Mistakes page with a fresh photo selection.

### 2. Worksheet photo upload

The picker supports multi-select, drag and drop, preview, reorder, remove and clear. It reports progress and confirms how many photos were saved. A historical failed or returned upload can open the picker for a fresh group.

### 3. 记录列表（RecordList，嵌在错题 / 作业页）

| 功能 | 说明 |
|------|------|
| 分类来源 | 一级页由 PortalShell 切换；`category` 传入 RecordList，内部一级分类条在嵌入式模式下隐藏 |
| 学科筛选 | 按学生已开通的学科标签按钮筛选错题记录（仅当学生已开通 ≥2 个学科时显示选择器；只有 1 个学科时不显示，查询时自动使用该唯一学科） |
| 记录卡片 | 处理中用 `UploadRecordCard`（见下）；已确认错题用 `RecordCard` 的错题版式：题干文字 + 错因 + 年级 + 时间（见下） |
| Failure reminder | Only failed historical Student uploads count. |
| 查看详情 | 抽屉展示完整信息和图片 |
| Failure recovery | Historical Student failures allow a new upload. Analysis failures require no learner action. |
| 删除 | 退回记录在详情抽屉中删除；卡片上不提供删除 |
| 批量状态检查 | 加载待处理列表后，批量调用 POST /api/pending/batch-status 检查所有非退回记录状态，只把已不存在的记录（老师处理完后记录被删除）从 UI 局部移除；`completed`（待老师确认）记录保留并同步最新状态 |
| 试卷打印 | 错题本支持跨分页读取全部已确认错题，选择题目后按 A4 试卷版式重新排版；题图、题干和带横线答题空隙进入浏览器打印预览，可选择保存为 PDF。 |
| 详情页校验 | 打开详情前调用 GET /api/upload-record/{id}，若 success=false 则 toast 提示"该记录已被处理完成"并移除 |
| Returned upload | The detail drawer opens the complete-set photo picker. |

**Historical upload cards** continue to show Student processing, review, failure and return states. New Emenda photo groups render in WorksheetArchive.

**Confirmed mistake cards** lead with the question, not the photo crop. A crop includes the learner's own working, which for a worked problem is long and noisy. The card shows the statement (`questionText`) clamped to three lines. It then shows the cause (`description`) after a **错因** label, clamped to two lines. A footer holds the grade, the collection time and a chevron. An item without a statement shows only the top 62px of its crop, fading out, with a **原图** tag. Its description then appears without the 错因 label, because older descriptions are not necessarily a reviewed cause. Subject pills are omitted because the list is already filtered by subject. The detail drawer still shows the full crop, both answers and the explanation. The task-card layout below applies to non-mistake records.

**RecordCard 布局（任务卡片）**：

```
┌──────────────────────────────────────────────────────────┐
│  .record-card                                              │
│  ┌──────────────┐  ┌───────────────────────────────────┐  │
│  │ .card-image   │  │ .card-info                        │  │
│  │ 96x96px       │  │                                   │  │
│  │ 缩略图        │  │ ┌─ .info-header ────────────────┐ │  │
│  │               │  │ │ [status-tag]       [upload-time]│ │  │
│  │               │  │ └───────────────────────────────┘ │  │
│  │               │  │                                   │  │
│  │               │  │ ┌─ .info-tags-row ──────────────┐ │  │
│  │               │  │ │ [学科●彩色]  [年级]            │ │  │
│  │               │  │ └───────────────────────────────┘ │  │
│  │               │  │                                   │  │
│  │               │  │ ┌─ .info-body ──────────────────┐ │  │
│  │               │  │ │ 描述文本（2行截断）            │ │  │
│  │               │  │ └───────────────────────────────┘ │  │
│  │               │  │                                   │  │
│  │               │  │ ┌─ .card-actions ───────────────┐ │  │
│  │               │  │ │ [重新上传] [查看详情] [删除]   │ │  │
│  │               │  │ └───────────────────────────────┘ │  │
│  └──────────────┘  └───────────────────────────────────┘  │
└──────────────────────────────────────────────────────────┘
```

- 有状态标签时（待处理/处理中/已完成/处理失败/已退回）：学科和年级在独立行显示
- 无状态标签时：学科和年级上移至 `info-header` 行（与导入时间同行），学科按学科类型着色，导入时间右对齐
- Confirmed mistake cards do not repeat an “已确认” status. Their quiet timestamp has no background and a trailing chevron indicates the detail action. Record skeletons use a compact subject/time header and a two-line body.
- Subject labels use the shared [subject colours](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#ink--paper-设计系统2026-10); an unknown subject stays neutral grey.
- 年级标签始终使用默认灰色样式
- 描述文本（`.info-body`）展示优先级（与 RecordDetail 一致）：
  1. `status === 'returned'` 且 `returnReason` 非空 → 展示 `returnReason`（教师填写的退回原因）
  2. `comments` 非空 → 展示 `comments`
  3. 兜底 → `getRecordDesc(record)`（按状态返回默认文案，returned 兜底为"教师已退回此记录，请重新上传"）

Returned upload details offer deletion or a new complete-set extraction.

**作业列表（HomeworkList / HomeworkCard，作业页）**：按“待提交 / 已提交 / 已批阅”分组（分组名与后端状态一致，组名后接数量和细分隔线），桌面（≥1024px）每组两列。卡片左缘 3px 色条，头部为学科、类型或批阅方式标签和时间；Normal 作业的状态只在卡片底栏出现一次：

列表上方只保留布置时间范围、“最近 2 周 / 最近一月”快捷按钮和作业类型切换（全部作业 / 普通作业 / 错题重练），默认包含今天的 14 个自然日，选定有效日期后自动更新，最多 90 天。没有学科筛选、错题页学科联动、独立查询按钮或重复日期/总数汇总行；状态按钮数量来自整个日期范围，分组数量来自当前页。A group that continues on another page shows “本页 N · 共 M” in its header.筛选、授权、分页和过期请求隔离的完整契约见[查看与提交](../../docs/modules/Homework/ViewAndSubmit.md)。

The filters take two lines. The first holds the date range (the 布置时间 label, a rounded range field with the two native date inputs and the two shortcuts) and ends with the type switch. The second is the status filter, shared underline tabs (`.ip-tabs`) with their counts; the 待提交 count is amber. The toolbar follows its own width through a container query. Below 960px the 90-day limit is read only by screen readers. Below 812px (a tablet, or a small window beside the rail) the two date fields fold behind a button that shows the range they hold, such as 12/13 – 12/26; pressing it opens the fields and the limit, and a refused range keeps them open. Below 600px the type switch takes its own full-width line above the range. Group headings use the shared `.ip-group-title` with a dot in their status color.

“作业”一级导航显示待提交数字角标：数量是当前查询窗口内 `statusCounts[1]`（与页内“待提交”筛选计数同源同义，含尚未首次打卡的打卡任务）。角标随已有的列表往返合并刷新：挂载的作业页在列表响应后发布计数，提交或刷新后免费更新；登录或切换学生发生在其他一级页时，才用 `GET /api/homework?status=1&page=1&size=1`（默认两周窗口）补一次计数查询。退出登录立即归零；读取失败或为 0 时隐藏角标，旧服务无 `statusCounts` 时保持原值。

- The meta line of normal homework starts with what matters now: the deadline while the work is pending (amber within 36 hours, red with an 已过截止 tag once passed), or “N 张图片” after submission. The grading method follows as plain text, “N 分制” (including the maximum), “正确率” or “不计分”, and wraps together with the assignment date. Reviewed cards show the actual numeric result and review date when available; CommentOnly never invents a score. The group heading shows the status; the row repeats 待提交, 已提交 or 已批阅 only for screen readers. Its action is a filled 去提交 pill for pending work and a 查看详情 link otherwise. Missing legacy grading fields default to 100-point grading.
- Check-in tasks show assignment time in the header and the task window on a separate
  line. They retain the “今天待打卡 / 今天已打卡” hint, the seven-day calendar ending
  today, completion counts and the “查看日历” action.

列表接口不含提交图片、评分和打卡日历，`useHomeworkList` 在列表返回后于后台读取：打卡任务读 `GET /api/student/homework/{id}/calendar`，已提交和已批阅的普通作业读 `GET /api/homework/{id}`。这些请求互不阻塞列表，失败只让该卡片少显示对应内容；切换学生、退出、刷新或卸载时取消并拒绝迟到响应。列表本身读取失败时显示一条带“重试作业”按钮的错误条，不再同时显示空状态插图。

### 4. 学生选择器

界面、桌面/手机呈现与键盘行为见共享组件的[学生选择器](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#学生选择器)。

| 功能 | 说明 |
|------|------|
| 多学生切换 | 一个 Identity 账户可关联多个学生 |
| 默认学生 | 自动选择 `isDefault=true` 的学生 |
| 记忆选择 | localStorage 记住最后选中的学生 |
| Save default | Wait for `/api/student/set-default` to succeed before applying the default and switching. On failure keep the candidate for retry or switching without saving. See [student selector](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#学生选择器). |

### 5. 教师门户跳转

Student login and session restoration read current teacher membership and the explicit student portal grant. Teacher-only accounts automatically enter `/teacher/`, including from reminders. A dual account with linked learners follows its saved browser default at sign-in. With no preference or when opening a student reminder, it stays in the student workspace. Its account menu can switch once or save the target as the default. The workspace stays closed during lookup or handoff.

------|------|
| 入口显示 | “我的”页保留原 `isTeacher=true` 教师入口；账号菜单另以当次新鲜检查结果过滤站点 |
| SSO 跳转 | 共享切换函数发送认证 JSON 到目标端；账号与权限通过后保存目标凭据并导航 |

---

## API 调用汇总

| API | 方法 | 说明 |
|-----|------|------|
| 登录与发送验证码 | — | 合同见[后端认证能力](../../docs/modules/Auth/Login.md) |
| `/api/auth/me` | GET | 获取当前用户信息 |
| `/api/auth/check-teacher` | GET | 检查教师身份 |
| `/api/auth/sso` | POST | 接收其他门户的认证 JSON 切换请求 |
| `/api/student/set-default` | POST | 设置默认学生 |
| `/api/student/open-subjects` | GET | 获取当前学生已开通的学科列表 |
| `/api/image/upload-part` | POST | 分片上传图片 |
| `/api/students/{student}/worksheets/{id}` | PUT, GET | Save or read one ordered group |
| `/api/students/{student}/worksheets` | GET | Browse saved groups |
| `/api/image/?path=...` | GET | 获取图片 |
| `/api/pending/list` | GET | 获取待处理上传记录列表（按状态排序） |
| `/api/pending/batch-status` | POST | 批量查询上传记录状态（body: { ids: string[] }） |
| `/api/upload-record/{id}` | GET | 获取上传记录详情 |
| `/api/upload-record/{id}` | DELETE | 删除上传记录 |
| `/api/upload-record/{id}/image/{imageIndex}` | DELETE | 删除上传记录中单张图片 |

---

## 核心类型定义

```typescript
interface Student {
  id: string; name: string; grade?: string; gradeName?: string;
  school?: string; isDefault: boolean;
}

// Auth types are defined in src/types/index.ts;
// LoginCredentials re-exports the shared password/sms discriminated union.

interface RecordItem {
  id: string; recordType?: string; type?: string; status: string;
  taskType?: string; thumbnailUrl?: string; imageUrl?: string;
  imageCount: number; subject?: string; grade?: string;
  gradeName?: string; comments?: string; description?: string;
  failReason?: string; pdfUrl?: string; title?: string;
  imageUrls?: string[]; thumbnailUrls?: string[];
  homeworkInfo?: { score: number; teacherComment?: string; correctedAt?: string; };
  createdAt: string; [key: string]: unknown;
}

type PendingAction = 'view-list' | 'upload' | null;
```

---

## 设计系统

### 与 Teacher Portal 的协作原则

User Portal 与 Teacher Portal 共用同一套 CSS 自定义属性命名，以保证组件结构、交互节奏和呈现细节的一致性；通过不同的色板取值区分两个门户的色调气质。

- **User Portal**：暖色调 Stone 色系，营造亲和、学习感的视觉氛围。
- **Teacher Portal**：冷色调 Slate 色系，营造专业、审慎的视觉氛围。

### Skins

Signed-in pages, the signed-out landing and the administration console can use the default **纸墨** skin, the **日知** skin, a separate 青绿山水 scheme with its own layout (a narrow 84 px icon rail, journal headings, landscape heroes and, on wide screens, a context column), or the **明窗** skin, a clean indigo workspace (a 236 px white sidebar, the page title and a one-line hint in the top bar, segmented tab rows and card grids). None is a dark mode; light and dark are left to the browser. Readers choose on the 我的 page (外观) or in the account menu. In the console, the palette button beside sign-out steps to the next skin. In 日知 the student brand is 石青 `#2f6f87`. Under 日知, 日常 adds a landscape hero for today's task and, from 1280 px, a context column with the student, a verse and 待办作业; 日常, 作业 and 我的 use the journal heading. In 明窗 the brand is indigo `#4f46e5`; 作业 shows its cards in two columns from 900 px, 收录 centres the upload card, 单元突击 is an indigo gradient card, and on a phone the tab bar has four tabs: 我的 opens from the top-right avatar (account menu → 个人中心), which is ringed while 我的 is open. The choice is stored only in this browser's `localStorage` (`portalSkin`), which is shared with the Teacher Portal on the same origin. No backend or database stores it. The rules, tokens and pre-paint script are in [Skins](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#skins).

- A colour that must read in every skin is a token. Text on a filled brand surface uses `--color-on-brand` or `--paper-high`, never `#fff`. Text on a seal or red fill uses `--color-on-accent`. A token's paper value must equal the literal it replaces, so paper does not change; if no token fits, keep the literal (it must still read in 日知 and 明窗) or override it under `:root[data-skin="rizhi"]` and `:root[data-skin="mingchuang"]`.
- A role-colour token added to `:root` in `global.css` also needs its 日知 and 明窗 values in the `:root[data-skin="rizhi"]` and `:root[data-skin="mingchuang"]` blocks. A skin rule in a scoped `<style>` is written `:root[data-skin="rizhi"] .x`, never wrapped in `:global()`.

### CSS 自定义属性

| Token | 取值 | 说明 |
|-------|------|------|
| `--color-brand` | `#44403c` | 主品牌色（按钮、激活态、强调条） |
| `--color-brand-light` | `#57534e` | 品牌色悬停态 |
| `--color-brand-lighter` | `#78716c` | 品牌色弱化态 |
| `--color-surface` | `#fafaf9` | 页面背景、输入框背景 |
| `--color-surface-elevated` | `#ffffff` | 卡片、弹窗、抽屉背景 |
| `--color-surface-subtle` | `#f5f5f4` | 次级表面、hover 背景 |
| `--color-border` | `#e7e5e4` | 常规边框 |
| `--color-border-subtle` | `#f5f5f4` | 分隔线、极弱边框 |
| `--color-border-hover` | `#d6d3d1` | 边框悬停态 |
| `--color-text-primary` | `#1c1917` | 主标题、正文 |
| `--color-text-secondary` | `#57534e` | 次级文字 |
| `--color-text-tertiary` | `#78716c` | 辅助文字 |
| `--color-text-muted` | `#8a8580` | 占位、禁用、时间戳（对比度 ≥ 4.5:1） |
| `--color-overlay` | `rgba(68, 64, 60, 0.35)` | 抽屉/弹窗遮罩背景 |
| `--color-accent-orange` | `#ea580c` | 橙色强调（退回、警告） |
| `--color-accent-orange-bg` | `#fff7ed` | 橙色背景 |
| `--color-accent-orange-border` | `#fed7aa` | 橙色边框 |
| `--color-accent-green` | `#16a34a` | 绿色强调（成功、完成） |
| `--color-accent-green-bg` | `#f0fdf4` | 绿色背景 |
| `--color-accent-green-border` | `#bbf7d0` | 绿色边框 |
| `--color-accent-red` | `#dc2626` | 红色强调（失败、删除） |
| `--color-accent-red-bg` | `#fef2f2` | 红色背景 |
| `--color-accent-red-border` | `#fecaca` | 红色边框 |
| `--color-accent-blue` | `#2563eb` | 蓝色强调（待处理、信息） |
| `--color-accent-blue-bg` | `#eff6ff` | 蓝色背景 |
| `--color-accent-blue-border` | `#bfdbfe` | 蓝色边框 |
| `--color-accent-yellow` | `#a16207` | 黄色强调（提示） |
| `--color-accent-yellow-bg` | `#fffbeb` | 黄色背景 |
| `--color-accent-yellow-border` | `#fde68a` | 黄色边框 |
| `--shadow-rest` | `0 1px 3px rgba(28,25,23,0.04), 0 1px 2px rgba(28,25,23,0.02)` | 静态阴影 |
| `--shadow-hover` | `0 8px 24px -6px rgba(28,25,23,0.08), 0 4px 8px rgba(28,25,23,0.03)` | 悬停阴影 |
| `--shadow-active` | `0 2px 6px -2px rgba(28,25,23,0.06)` | 按下阴影 |
| `--shadow-elevated` | `0 20px 48px -12px rgba(28,25,23,0.12)` | 全局提示、模态阴影 |
| `--radius-sm` | `8px` | 小圆角 |
| `--radius-md` | `12px` | 中圆角 |
| `--radius-lg` | `16px` | 大圆角 |
| `--radius-xl` | `20px` | 超大圆角 |
| `--radius-full` | `9999px` | 全圆角 |
| `--ease-out-expo` | `cubic-bezier(0.22, 1, 0.36, 1)` | 出场/展开缓动 |
| `--ease-out-quart` | `cubic-bezier(0.25, 1, 0.5, 1)` | 通用过渡缓动 |
| `--ease-in-out-quart` | `cubic-bezier(0.76, 0, 0.24, 1)` | 对称缓动 |
| `--ease-spring` | `cubic-bezier(0.34, 1.56, 0.64, 1)` | 弹性缓动（滑块、开关） |

### 统一规则

- 所有组件样式优先使用上述 CSS 变量，禁止在业务组件中直接写死色值（图片预览、视频播放器等全屏深色遮罩除外）。
- 共享组件（见 `FrontendShared.md` 清单，含 `PortalShell`/`BaseDrawer`/`CloseButton`/`ConfirmDialog`/`ImagePreview`/`LoginDialog`/`StudentSelector`/`ToastDisplay`/`UploadZone`/`EmptyState`/`UploadRecordDetail` 等）在两端门户中保持结构、间距、动画一致，仅色板取值不同。`RecordCard`/`RecordList`/`RecordDetail` 因业务差异过大保留 Portal 本地。
- 状态标签、按钮、卡片等交互元素的 hover / active / disabled 态必须使用变量，或 `rgba(..., 0.x)` / `color-mix(in srgb, var(--color-xxx) N%, transparent)` 形式，保持透明度一致。
- 动画时长统一为 `0.2s`（微交互）、`0.3s`（通用过渡）、`0.35s`（页面/列表过渡）、`0.4s`（模态/抽屉入场）、`0.5s`（抽屉展开）。
- `BaseDrawer` 的页头、正文和页脚共用 `--drawer-inset`（默认 24px）作为同一条内容边；弹窗变体只改容器上的该变量，不单独写页头或页脚的左右内边距。页头右侧取 `calc(var(--drawer-inset) - 14px)`，使 44px 关闭按钮内的图标与正文右缘对齐。
- 所有 `border-radius` 必须使用 `--radius-sm` / `--radius-md` / `--radius-lg` / `--radius-xl` / `--radius-full` 变量，禁止在业务组件中直接写死 `8px` / `12px` / `16px` / `20px`；组件级非标准圆角（如 `6px` / `10px` / `14px` / `50%` 等）可保留。
- 所有 `transition`、`animation` 的缓动函数必须使用上述 CSS 变量（如 `var(--ease-out-quart)`），禁止写死 `cubic-bezier(...)`。
- 组件局部阴影优先复用 `--shadow-rest` / `--shadow-hover` / `--shadow-active` / `--shadow-elevated`；若需品牌色投影，使用 `color-mix(in srgb, var(--color-brand) N%, transparent)` 或对应文本色的 `color-mix`，保持透明度与另一端一致。
- A page or panel read that fails shows the shared `.ip-alert` from `ink-paper.css`: an icon, the message, and the retry button at the end of the line. It does not use a local red box. Nothing next to the alert may contradict it. No empty state or empty line is shown, totals read “–” rather than 0 (class `.ip-unknown`, or the count pill without its fill), and no line still says it is loading. The icon, message and buttons keep one row at every width; a long message wraps inside its own column. If an earlier page stays on screen, the message says that it was not refreshed. Form validation, chat and console messages keep their own styles.
- A read in progress is shown in one of two ways. A line of text (正在读取…) carries the shared `.ip-loading` ring, with `.ip-loading--center` in a centred place. A whole page or card shows a skeleton with the proportions of what it replaces: `SkeletonCard`, or `.ip-bone` blocks inside the component's own layout (as in the 今日任务 card and the first question of the study layer). Skeletons built from bones are `aria-hidden`, next to a visually hidden `role="status"` line, and stop shimmering under reduced motion.
- A tile that shows an image from the server marks its `<img>` with `v-image-state` (`@shared/utils/imageState`). While the file loads, the tile shimmers like a skeleton. If the file can't be shown, the tile shows an icon and 图片加载失败 instead of the browser's broken-image icon and alt text; badges and buttons in the tile stay. Local previews of files being chosen don't need it.
- A question before an action is asked in the shared `ConfirmDialog` with `managed-focus`, never in the browser's `window.confirm`. This includes leaving an unsaved exam form to open its source paper.
- Dates and times on student and staff pages come from `@shared/utils/dateTime`. They count calendar days in local time: 今天, 明天, 昨天, otherwise 12月9日, and the year only outside the current year (2025年12月9日). Times are 24-hour without seconds (今天 15:38). A `<time>` showing a short label gets the full moment as its `title` (`exactLabel`: 2026年12月11日 周五 15:38). Pages do not call `toLocaleString` on dates, so the browser language never changes the format. Console tables keep their `YYYY-MM-DD HH:mm` columns.
- A button or line that is busy ends with the typographic ellipsis: 提交中…, not 提交中....

---

## 设计规范

- **UI 风格**：移动端优先，纯手写 CSS，无第三方 UI 库
- **背景**：Ink & Paper 纸面底色（共享 `@shared/styles/ink-paper.css` + 本地角色色），不再使用 `FloatingParticles`
- **交互**：一级页由 PortalShell 导航（桌面 rail / 移动底部 tabbar）直接切换；Toast 与弹层沿用共享动画
- **Toast**：自定义 `ToastDisplay` 组件，替代 alert
- **抽屉**：`RecordDetail` 使用自定义抽屉展示
- **响应式**：适配移动端和桌面端
- **认证**：JWT Token 存 localStorage，所有 API 请求通过 `apiFetch` 自动附加 Authorization Header

---

## UI 优化记录

### 2026-06-25 对比度修正

`--color-text-muted` 从 `#a8a29e` 调整为 `#8a8580`，在 `#fafaf9` 背景上对比度从 ~2.8:1 提升至 ~4.6:1，满足 WCAG AA 标准。

### 2026-06-25 Tab 图标 SVG 化

Tab 切换栏的 emoji 图标（📤⚠️✅📝）替换为内联 SVG 图标，确保跨平台渲染一致性。SVG 图标尺寸 16x16，`stroke-width: 2`，使用 `currentColor` 继承文字色。

### 2026-06-25 RecordCard 信息层级优化

- 时间戳（`.upload-time`）从 `--color-text-muted` 调整为使用 `--color-text-muted`（已修正对比度），字号保持 11px，增加 `letter-spacing: 0.01em` 提升可读性
- 描述文本（`.record-comments`）字号从 13px 调整为 13.5px，`line-height` 从 1.6 调整为 1.65，增强正文可读性
- 学科标签（`.ip-subject`）和状态标签（`.ip-tag`）保持现有对比度，作为卡片主信息层级

### 2026-06-28 RecordCard 退回记录展示修复

- 修复退回状态（`returned`）记录在卡片中展示 `comments`（值为 `"Rejected"`）而非 `returnReason`（教师填写的退回原因）的问题
- 根因：`info-body` 模板原先 `v-if="record.comments"` 优先级最高，退回记录的 `comments` 被 mistake 服务硬编码为 `"Rejected"`，导致 `returnReason` 永远不会展示
- 修复：与 `RecordDetail.vue` 对齐优先级 —— 先检查 `returned && returnReason`，再 `comments`，最后 `getRecordDesc` 兜底

### EmptyState 组件

空状态组件，用于列表无数据时展示引导信息。

**Props**：

| Prop | 类型 | 说明 |
|------|------|------|
| `icon` | `string` | 可选，SVG 图标类型（`inbox` / `upload` / `search` / `paper` / `book` / `chart` / `people` / `calendar` / `check`），默认 `inbox` |
| `title` | `string` | 标题文本 |
| `description` | `string` | 可选，描述文本 |
| `actionText` | `string` | 可选，操作按钮文本 |
| `compact` | `boolean` | Optional. One row for a small section with other content below it |
| `plain` | `boolean` | Optional. No dashed slip, for a list inside a card |

**Events**：

| Event | 说明 |
|------|------|
| `action` | 点击操作按钮触发 |

**样式规范**：
- 容器居中，padding `64px 20px`
- 图标圆形背景 80x80，使用 `--color-surface-subtle`
- SVG 图标 40x40，使用 `--color-border-hover`
- 标题 15px，`--color-text-tertiary`，font-weight 500
- 描述 13px，`--color-text-muted`
- 操作按钮使用 `--color-brand` 填充，圆角 `--radius-md`

### SkeletonCard 组件

骨架屏，用于列表和详情抽屉加载时提供与真实内容同形的视觉占位。

**Props**：

| Prop | 类型 | 说明 |
|------|------|------|
| `count` | `number` | 可选，骨架卡片数量（`detail` 为文字分组数），默认 3 |
| `variant` | `'record' \| 'homework-rows' \| 'detail'` | 可选，默认 `record`；作业列表用 `homework-rows` |
| `media` | `boolean` | 仅 `detail`：顶部先放一张图片占位 |

The homework and mistake detail drawers load with `variant="detail"` (mistakes add `media`) instead of a spinner. The skeleton keeps the drawer at its loaded size; see the [Teacher spec](../../../teacher_portal/frontend/docs/frontend-spec.md#skeletoncard-组件) for the layout. The homework detail heading is vertically centred on its close button, as in the Teacher task drawers.

**样式规范**：
- 与 RecordCard 相同的外部尺寸和布局（flex row，gap 14px，padding 14px）
- 左侧占位块 96x96，圆角 14px
- 右侧为学科/时间头部占位与两行描述占位，描述行宽度为 100%/80%
- 占位色使用 `--color-surface-subtle`
- shimmer 动画：`background: linear-gradient(90deg, var(--color-surface-subtle) 25%, var(--color-border-subtle) 50%, var(--color-surface-subtle) 75%)`，`background-size: 200% 100%`，动画 1.5s 无限循环


## 词汇计划入口

App 一级导航依次为答疑 / 错题 / 作业 / 日常 / 我的。“日常”页（tab id `daily`）shows the shared “每日学习 DAILY” heading without an introduction，标题下方由 `DailyModules` 列出日常学习模块：背单词与听课文是按钮，当前模块标记 `aria-current`，点击切换其下内容（默认背单词，不引入路由）；每日知识点显示“即将上线”、不可操作。On phones a module card’s subtitle that does not fit wraps between phrases (每日新词 / 与复习) instead of ending in an ellipsis, and every card keeps its icon and name aligned at the top. 桌面答题时眉题与模块卡片一起让位；切到听课文会结束答题布局，背单词内“今日 / 学习计划 / 统计”使用纸面下划线式 tab（与设计参考一致），切换时回到词汇页顶部，不引入路由。计划管理使用 VocabularyPlans 组件与 useVocabularyPlans。页面提供按学习顺序的多本书与有序单元、持续学习设置创建与修改，不显示旧计划卡片；词书部分使用与教师端共用的 `@shared` `VocabularyScopeBooks`：平时只列在学的书，点“调整单元”才展开该书单元，点“＋ 添加词书 / 换书”才出现书名搜索、词库原文分类 / 学段 / 年级筛选和只显示书名的书单。教师控制计划只能追加词书或单元（老师安排的书与单元锁定）、提高每日数量，不能结束；409 刷新后重新核对。新词学完后计划不结束，学习页在当天没有任务时提示去追加范围。切换学生、退出或卸载会取消请求并拒绝迟到响应。“今日”任务卡之后的打卡摘要条与可展开月历使用 VocabularyCheckIns/useVocabularyCheckIns，见[打卡日历](../../docs/modules/Vocabulary/CheckIns.md)。Today and the study layer share one daily word counter. The card lists only the actions that are available. 开始学习 / 继续学习 continues directly into assigned reviews. 再来一组 / 继续这一组 opens an eligible extra batch. Without a plan, 开始复习 opens free review and 去设置词书 opens 学习计划. See [daily learning](../../docs/modules/Vocabulary/DailyLearning.md#页面) and [free review](../../docs/modules/Vocabulary/FreeReview.md). 三种题型保留手动英音/美音：英译中题干旁随时可听，中译英与填字母判分后显示正确答案读音。当前题目收到判分后、进度刷新前静默尝试一次美音 en-US；成功手动播放过则跳过，在途手动请求优先，手动点击可取代自动请求。自动失败不改变提示或其约3秒计时，快照重试与下一题失败不重播。发音请求独立，切题/切学生/退出/离开时取消并释放播放器；手动缺失或失败提示约3秒，不缓存或记录签名链接。自由复习同样适用。状态与重试边界见[每日学习能力](../../docs/modules/Vocabulary/DailyLearning.md)。“我的统计”使用 VocabularyStats/useVocabularyStats，实际作业列表通过 useHomeworkList 消费批量计划进度；历史覆盖、空比例与学生隔离见[统计与作业进度](../../docs/modules/Vocabulary/Statistics.md)。

FillLetters questions display the Chinese prompt and the server's `pattern` as visible scalar text and one input per null slot, without a visible instruction or word-count label. Visible whitespace separates whole-word groups; punctuation stays in its word and original pattern positions and blank order remain intact. Phrases prefer one centered word per row when the entire prompt, audio and answer feedback fit vertically; shorter visual viewports use compact rows without splitting a word. Long words reduce letter size to fit. Compact spacing follows visual height even when layout-viewport media queries do not change; unused pre-answer gaps collapse, and the active blank is kept visible by scrolling only the question area, whose beginning remains reachable. Resize observation is disconnected on unmount. Accessible labels identify the word and blank. Choice `options` is optional; scored fill answers have a nullable `correctOptionId` and `correctWord`. English text in the study layer (English prompts, fill letters and the scored correct word) uses Inter through the component's `--font-latin` token instead of the monospaced or serif display stacks. Known and entered letters share that typeface, size and baseline; known letters keep their natural width, while each blank is a fixed-width rounded tile separated from its neighbours, so consecutive blanks stay countable. Each word sits on its own chip; compact visual heights reduce only the chip's vertical padding. Empty tiles are neutral, filled tiles are tinted with brand-colored letters, the focused tile has a brand ring, and scoring tints each tile green or red. Each inline input accepts one Unicode letter scalar without changing case, autocomplete, capitalization, correction or spellcheck. Focus starts at the first blank; typing advances, typing into a filled blank replaces it with the new letter, empty Backspace clears and returns to the previous blank, and paste distributes only letters over the following blanks. A page cannot switch the input method. IME composition (including a Latin keystroke a Chinese IME is still composing) is committed only at compositionend, which then advances, and suppresses submission/shortcuts until then; focus never moves mid-composition, because WeChat's WebView then also commits the pending keystroke into the next blank. Students who want one-key advance use an English keyboard. Supplementary letters are not split by UTF-16 limits. The [focus study layer](../../docs/modules/Vocabulary/DailyLearning.md#专注答题层) follows the visual viewport, so the fixed “提交” button stays above the on-screen keyboard. A full-screen backdrop beneath the layer hides the page while the visual viewport moves ahead of the layer.

“提交” and Enter submit only a complete set of letters; “不认识” sends the existing unknown action. Number shortcuts do nothing on fill questions. The letter action contains only `letters` in blank order and the existing elapsed/local-date/time-zone fields. Submission locks the inputs and preserves that exact payload for retry; scoring marks each blank by simple invariant scalar uppercase (without multi-character expansions), displays the server's complete correct word unless the tiles already spell it exactly, and unlocks manual audio. A scored Enter advances as before. New questions, student changes, logout and unmount clear letters/composition; obsolete input events and responses cannot restore them. Letters remain in memory, with no storage, console or analytics writes. These rules apply to both daily and free review; the Student rollout switch and real phone/deployment acceptance remain governed by ADR-0019.

`VocabularyStats` (日常 → 背单词 → 统计) shows the learned words with the due-review count, then the error-prone meanings: a tile per question type that filters the list, and one row per meaning that opens its record. Layout, wording and coverage rules are in the [Statistics capability](../../docs/modules/Vocabulary/Statistics.md). The page emits `learn`, and `App.vue` opens 今日. Counts and correctRate come straight from the BFF; only the per-type tiles add up the counts of the meanings read. No answer text or pattern is consumed, and independent retries and student/logout/unmount cancellation remain unchanged.

BFF 路径、权限与错误处理见[计划能力文档](../../docs/modules/Vocabulary/Plans.md)。前端专项：`node --test tests/frontend/vocabulary-plans.test.cjs`（仓库根，先学生端 npm ci）；受控浏览器说明见[测试入口](../../../../tests/frontend/README.md)。

## 自助修改密码

“我的”页仅在 `isLoggedIn && userInfo?.authMethod === 'Password'` 时显示“修改密码”（区分大小写），并保留 `aria-label`。恢复后的 `/me` 更新入口资格。两端共用 [ChangePasswordDialog](../../../ruoyu.common/docs/bff-shared/FrontendShared.md)，调用本站 `apiFetch` 与既有 token/路径前缀，成功后只清除本站登录状态并打开登录框。Login and change-password fields reuse the shared `PasswordField`: users can temporarily reveal or conceal a password without changing its label, autocomplete or exact submitted value. Clearing, closing, disabling or switching fields restores masking. Inputs use the portal-brand focus ring. The concise policy hint lists the eight-character, uppercase/lowercase and numeric requirements and is associated with the new-password field.

当前、新、确认密码只在交互内存中；原样提交当前/新密码，确认不出站，不复制密码策略作阻断。空项/不一致本地提示；请求期间禁止重复提交和关闭（包括移动拖拽）。已知业务失败清空三项后可重新填写；401 沿用本站处理；未知结果提示可能已生效。退出、token/账户/资格变化及卸载取消请求并清空，迟到结果不能影响新会话。完整交互和安全结果识别见共享组件说明，后端权限与结果合同见 [PortalAuthBff](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#self-service-password-change)。

回归：仓库根 `node --test tests/frontend/portal-change-password.test.cjs` 与既有登录专项；本端 `npm ci && npm run build`。手机/桌面受控验证见[测试入口](../../../../tests/frontend/README.md)。后端先部署；真实 SignaCore 改密及跨设备会话撤销仍需部署验收，其他站点本地 token 不在本站退出范围。

## 答疑

The tutor docks a collapsible conversation history list beside the conversation from 1280px and opens it from the toolbar on narrower windows. See [history and display](../../docs/modules/AiTutor/Conversation.md#input-history-and-display) for its controls and timestamp format.

主导航首位“答疑”使用 `AiTutor` / `useAiTutor`。手机与平板（< 1024px）进入全屏层，门户外壳 inert；桌面保留左侧导航，对话在页面内展示。沿用共享 `useMediaQuery(DESKTOP_QUERY)` 断点。顶部提供对话标题、对话历史与新对话；宽屏停靠历史时，“新对话”位于历史栏顶部；手机另有退出操作。退出或 Esc 保留原有确认与返回行为。

对话历史面板使用现有色彩、字体和按钮样式，列出当前学生的会话，支持打开历史及查看未完成内容。运行中执行提供更新状态和停止，未完成执行可以明确恢复；Enter 与发送按钮遵守同一运行状态约束。SSE 以 `done` 确认本轮完成，停止恰逢服务端已保存时同步历史并保留新草稿。

Within the same tab, a running reply and its thinking summary follow the signed-in student across portal pages. Leaving clears unsent drafts and staged photos.

原有图片选择与压缩、详细答案、思路摘要、等待计时、流式光标、Markdown/公式安全渲染、跳转最新内容及无障碍交互继续沿用。记忆处理异常提示不影响已保存回答；记忆不写浏览器存储或日志。[AI 辅导对话](../../docs/modules/AiTutor/Conversation.md) 定义页面行为，[Agent 接入合同](../../docs/Integration/AiTutorAgent.md#9-当前实现合同) 定义身份、持久化与流式协议。Portal 不新增数据库，发音能力保持独立。

## Textbook audio

The 听课文 daily module hosts `TextbookAudio` and `useTextbookAudio`,
independently of vocabulary plans. An associated student browses, read-only,
every document that has recordings: choose a document (server title order),
then a text in its structure outline. The outline is the server's pruned tree
in depth-first order; every node is selectable and shows its subtree count.
The playback queue is always the enclosing top-level Unit, in directory order:
the Unit's own recordings, then its descendants', so the playlist shows the
whole Unit queue whichever node started it and descendant rows label their
node. With “自动连播” (default on) a Unit card starts the Unit's first
recording, a Section chip starts that Section's first recording, and a
recording click starts that recording; playback then walks the Unit queue and
wraps from the last recording to the first, looping until pause/stop/leave.
Off, a node only lists the queue and each recording plays alone; the
single-track loop option repeats the current recording instead of advancing.
Recordings keep server order and show the file name without its extension;
duration comes from media metadata (`--:--` before it arrives). Books are
radio cards and Units are cards with Section chips; after a choice the picker
folds into a book and lesson path with 更换. 收起目录 closes the reopened
picker without changing playback. At viewport widths of 768 px and above,
the player sits left of the playlist when the module is at least 640 px wide.
On phones a compact player docks above the tab bar. The central 播放/暂停
button sits between 上一首 and 下一首, flanked by ten-second seek buttons.
Speed is in the header and 停止 sits with the playback switches.
There is no page title under the 听课文 module card.
Reopening the picker keeps it open through playback advances, and it marks
the node of the currently playing recording. The last choice is
remembered per student in `localStorage` (IDs only); re-entry opens that
book/node, and with continuous playback on resumes at that node's first
recording and loops the Unit; `unlockTextbookAudio()` runs inside the tap that
opens 听课文. With continuous playback on, while a recording plays the browser
prepares the next Unit recording: it fetches the next link (including the wrap
target) and, for recordings up to 12 MiB each when data saver is off and the
Blob/object-URL APIs exist, downloads the audio into page memory and switches
the same element to a local `blob:` object URL, so the switch needs no network
and keeps a locked Android phone's media notification alive. Downloads use the
anonymous same-origin content capability with `credentials: 'omit'` and
`cache: 'no-store'` and persist nothing; their object URLs are revoked after
the next recording replaces them or when playback is stopped, left or
unmounted. Without buffered bytes the
switch uses the prepared link; if no usable link is ready, the element is not
paused or cleared while link fetches retry with backoff. While the page keeps
running a prepared link within 60 s of expiry is refreshed and a missing
buffer retried (at most every 30 s); a suspended page relies on the deployment
link lifetime for streamed or fallback playback, not for buffered switches.
Automatic switches keep the Media Session playback state on the playing
intent (no paused flicker) and update position state; unexpected background
pauses retry and re-align on `pageshow`, visibility or Page Lifecycle
`resume`. Media Session drives the lock-screen controls, whose previous/next
also wrap inside the Unit. The composable
measures played content independently per playback pass and reports to
`PUT /api/textbook-audio/listening-passes/{id}`, with the top-level Unit as
each pass's scope node. Each pass registers zero progress on play; progress,
pause/end/switch and keepalive on leaving update the same pass. Loops register
independent passes, seeks add no skipped content, and failures never interrupt
playback. The server owns Beijing dates, effectiveness and strict ten-minute
check-ins. The five main destinations are
retained; 背单词 keeps 今日 / 学习计划 / 统计. Switching modules unmounts the
player and cancels its requests.

Native media controls provide play/pause/stop, seek, five speeds, single-track
loop (off by default) and explicit previous/next that walk the Unit queue and
wrap at both ends, disabled only when the queue has at most one recording and
never crossing into another Unit. One shared media element is unlocked with generated
silence inside each choosing tap, so phones allow delayed and continued playback. The playback `url` for a streamed
recording must be the same-origin relative content path for that node and
recording with one base64url token; it is set directly as the media source
without CORS mode. A buffered recording is set as a local `blob:` object URL
instead. One renewal per attempt preserves the latest seek and paused/playing
intent; refusal and directory/authorization/dependency failures
(401/403/404/503) stay visible and retryable.
Document/node/student/logout/unmount invalidate callbacks before media
release. Links and buffered audio stay in page memory.
The [capability](../../docs/modules/TextbookAudio.md) owns the full event and
privacy contract and the deployment/device boundaries.

Run `node --test tests/frontend/textbook-audio.test.cjs` from the repository
root after frontend `npm ci`, and build with `npm run build`. The real
production-build Chromium check is `node tests/frontend/textbook-audio.browser.cjs`,
using the existing external Playwright runtime. Controlled HTTP/native MP3
evidence is distinct from real Doctheca/storage and physical-phone
acceptance; see the [testing entry](../../../../tests/frontend/README.md#textbook-audio).

连续切换使用现有登录表单和各门户独立凭据；完整接口、权限和兼容规则见[同域连续切换](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#同域连续切换契约)。

## 继续学习批次

**再来一组** opens or resumes a review-only batch targeting the full daily count, with its own progress. The study layer uses the issued and scored batch snapshots. Its own history entry and the repeated-tap guard apply to unit practice and book screening as well ([DailyLearning](../../docs/modules/Vocabulary/DailyLearning.md#专注答题层)). A transient progress-read failure after grading shows “答案已保存，进度暂时没有更新”. The layer displays its server word count, and the last word leads to the batch summary. See [extra learning](../../docs/modules/Vocabulary/DailyLearning.md#有限继续学习批次).

批次请求ID与听课记录复用 UUID 工具，兼容没有 crypto.randomUUID 的普通 HTTP 环境；该ID仅用于幂等，不是身份凭证。

## Homework assignment attachments

The [report exercise](../../../ruoyu.common/docs/bff-shared/AnalysisArchive.md#assigning-an-exercise) appears as a protected PDF download in the homework drawer. The report remains read-only.

`HomeworkDetail` uses a 680px desktop drawer and a full-width mobile sheet. The
fixed header shows the title as a serif display heading above the subject, status
and compact grading badge; Normal grading has no separate content section. The body
opens with a key-dates row: “布置” (assignedAt, else createdAt, as “12月10日 周三”),
“截止” (the deadline, or “不限”) and, once handed in, “提交” with the submission time.
Desktop shows the dates as columns; phones show label-value rows. The teacher review
(reviewed work only), “作业要求”, teacher material and “我的提交” follow; a check-in task
puts its calendar before “作业要求”. The review leads so a phone shows the result without scrolling. It is a grade
slip: a numeric result shows the number large beside the comment, while its text still
reads “得分：92 / 100 分” or “正确率：80%”. The deadline cell adds a countdown for
pending work (“还剩 N 天”, “明天截止”, “今天截止”) and “已过截止” for overdue
unreviewed work, matching the list card. Submission thumbnails show the whole page, with a number and any “批注” badge below the picture.
Preview text and strokes scale with the page. “本页批注” opens a scrollable list of the current page’s text
when there are text marks. The student's note appears under “我的留言”. Submission, append and today's check-in
actions remain in the footer while the body scrolls: first submission is the filled
“提交作业” button; appending is an outlined “继续上传” beside “已上传 N / 30 张”.
CommentOnly reviews show the comment directly; missing numeric results stay empty
and an actual zero is retained. No review panel appears without a comment or
numeric result. Existing image limits and check-in rules apply; the seven calendar
columns fit narrow screens without widening the drawer.

The check-in calendar (`CalendarGrid`, which reads the calendar and draws it with the
shared `CheckInCalendar` that the Teacher check-in drawer also uses) opens with a
progress ring (“6/14” days checked in) beside today's state: “今天还没打卡”, “今天已打卡”, “打卡已结束”, “全部打卡完成”
or “12月25日开始打卡”. Chips follow: the current run (“连续 N 天”, counted up to
today or, while today is open, up to yesterday), “漏打 N 天” for past days without
photos, and “还剩 N 天” or “今天是最后一天”. A finished window shows “完成率 N%”
instead. Days are Monday-first cells: a day with photos is tinted and shows
“N 张”, and consecutive ones in a week row join into one band. A past day without
photos shows a short red dash. Days still to come are outlined, and the 1st of a
new month carries a small month tag. Today reads “今” inside a brand ring and pulses
while it is still open. Days of the window that the read leaves out count as not
checked in. Only days with photos and today are buttons: a day with
photos opens its photos, and today opens the check-in panel. Each day's label
gives the date, the weekday and its state. The calendar loads as a placeholder
ring and grid; a failed read shows an inline alert with “重试” and no empty grid, and
an answer for a task shown earlier never replaces the current one.
A legend (已打卡 / 漏打 / 今天 / 未开始) closes the calendar, with
“点已打卡的日子查看照片” on wider screens once there are photos.

Submitting never opens a second drawer. “提交作业”, “继续上传”, “今日签到” and a
click on today in the calendar expand a panel inside the detail drawer, under
the key-dates row and above the review and requirements. The panel fades in and
is scrolled into view only when needed. While it is open, the footer shows a
one-line summary above “取消” and the submit or “签到” button. The summary says
what is missing, what will be sent, or how many pictures failed. Cancelling,
closing the drawer, or switching panels asks before discarding chosen pictures
or a note. Closing is locked while a submission is in flight. While pictures are
sent, a thin bar on the footer's top edge shows the progress. After success the
panel collapses, the detail is re-read in place without its skeleton, and a green
receipt at the top says what was sent (“作业已交给老师”, “补充内容已交给老师” or
“今日签到完成”). The receipt stays until the next upload starts or the drawer closes.

The homework panel is titled “提交作业” for first submissions and “继续上传” when
appending. Appending names how many pictures are already in and that a review
stays. “给老师留言” shows a 500-character count. The check-in panel shows the date, and
its photos upload as soon as they are chosen. `PhotoCount` in both headers shows the
chosen count against the limit.

Both panels choose pictures through `PhotoPicker`. With none chosen, a mouse gets one
dropzone (“选择图片，或拖到这里”) and a touch screen gets “拍照” and “从相册选” side by
side. Files may be dropped anywhere on the page while a panel is open, so a missed drop
never replaces the portal with the picture, and pictures can be pasted. `UploadThumbGrid`
shows each picture uncropped at 3:4 with its number underneath, between a “前移” and a
“后移” button; a mouse can also drag a tile. Tiles slide to their new place, and focus
follows the moved tile. Numbers continue after the pictures already submitted, so they
match the detail. Tapping a tile opens the shared `ImagePreview`, whose toolbar adds
“换一张” (keeps the place) and “移除”. There the first tap on “移除” only turns it into
“确认移除” for four seconds, because the button sits beside the zoom controls. Each tile shows its upload state: a spinner while
sending, a check when sent, or a red “上传失败 · 点按重试” cover that re-sends only that
picture. Its remove button is 24px with a 40px touch target. Order, removal and
replacement are off while a submission is in flight. The submit button reads
“上传中 N/M” while homework pictures are sent, “重试并提交” after a failure, and stays
disabled while a retry or check-in upload is running.

Shared `HomeworkAttachments` labels images “附件” and links “相关链接”, with counts,
contained image thumbnails, keyboard-accessible full-image preview, and labelled
link rows. Named links show their host below the name. Unnamed links lead with
the host and show up to two lines of URL details. The full destination remains
in the link and title. See [shared assignment materials](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#assignment-materials)
for PDF actions and thumbnail layout. Empty groups are hidden, including old
responses without attachments. Teacher material stays separate from student
submissions and safe HTTP(S) links open in a new tab. See
[Homework details](../../docs/modules/Homework/ViewAndSubmit.md#teacher-assignment-attachments).

## Unit practice

From the 单元突击 card on 今日, students can choose a single textbook unit and a question mode, then complete its words in one session. The mode picker sits above the start button and selects 选择 whenever the picker opens, except that 练下一单元 on a finished summary keeps the session's mode and preselects the following unit. `UnitPracticePanel.vue` lists units under the textbook picker as a table of contents, in two columns from a 560 px container and in one column below it. Each row is labelled by a radio that covers it, so arrow keys and the focus ring still work. Reading units shows a skeleton of the list. A failed read puts the `.ip-alert` in the list's place instead of the action area. All actions share one busy flag, and only the pressed control shows a spinner. The resume entry carries a progress bar and the summary score a ring. Missed meanings are grouped under 待订正 and 已订正. The add state's check mark is drawn in CSS, so the button's accessible name stays 已加入. Daily study and unit practice use the same responsive focus layer. Spelling questions render a full English spelling input, optional server hint and round progress. `VocabularyLearning.vue` maps generated choice and fill-in-letter questions to the daily question shape and renders them with the daily markup, keyboard shortcuts, letter inputs, pronunciation controls and scored feedback. Full-word spelling also unlocks target audio after grading. See [Unit practice](../../docs/modules/Vocabulary/UnitPractice.md) for modes, compatibility, resumption, summary and retry behavior.

## Mobile pull to refresh

Homework and the mistake book support the gesture. The mistake book refreshes upload history (including the loaded pages), recognition progress and the confirmed archive while preserving selected photos. Start a single-finger downward drag at the top of the main scroll area and release after the prompt changes to 松手刷新. The page continues to follow the finger with increasing resistance past the release threshold. Moving back below it cancels the refresh. On release the page settles to the loading indicator or returns to rest. Reduced-motion mode skips the settling animation. A refresh keeps the current filters and selection. A second pull during the same refresh, scrolling back to the top, and gestures inside a dialog or drawer do not trigger another read.

## Agent questions

The eligible learner's 收录 page exposes 学习问答. The dialog uses the portal session, current learner and, for teachers, an assigned subject. It supports history, scoped search, attachments, cancellation and explicit recovery. A change of selection invalidates pending responses. See [ADR 0047](../../../../docs/adr/0047-scoped-agent-questions.md).

## Exam report reading

Classified papers in 考试档案 use the [shared report reader](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#exam-report-reader). 试卷分析 shows authorized published versions and labels changes since publication. 关联错题 shows confirmed corrections from this paper. Families retain the existing results and mistake detail actions under 原卷与批注. Draft and publication actions are unavailable to families.

## Optional exam permissions on MCP consent

For eligible teachers the [exam consent policy](../../docs/Integration/Mcp.md#exam-operation-consent-and-delegation-v1) supplies separate read and write choices. All exam permissions start unchecked. 允许全部错题 in the read-only group only toggles the four original scopes. The visible summary identifies the student scope and every selected operation. Reconnection retains both.
