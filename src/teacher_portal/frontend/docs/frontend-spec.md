# Teacher Portal 前端 Spec

The teacher portal and its administration console share the [frontend release notice](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#frontend-release-notice).

The signed-in pages load as a [separate chunk](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#sign-in-page-loading). Add new ones to `src/workspace.ts`, not as direct imports in `App.vue`.

The normal homework form keeps the question selection scoped to the chosen student and subject. Catalog and selected-list views share selection by question ID. The PDF preview displays the stored A4 pages and enables publication after rendering. See [teacher homework](../../docs/modules/H/Homework.md).

Confirmed mistake cards open the record drawer by click, Enter or Space. The thumbnail opens the image preview directly. From 768px the content-sized drawer places the image on the left and the cause and tags on the right. On narrower screens the image comes first. The shared photo gallery keeps thumbnails, arrows and the page count below the preview. The preview frame is sized by the layout. Each image fits in full, so switching between landscape and portrait keeps the controls and record details in place.

## Collection

Student-visible exercises can be [assigned as ordinary homework](../../../ruoyu.common/docs/bff-shared/AnalysisArchive.md#assigning-an-exercise) after confirmation. The original report links to the current homework detail or review drawer. A pending reservation offers 继续布置.

**学情分析** opens [read-only learning reports](../../../ruoyu.common/docs/bff-shared/AnalysisArchive.md) for the selected learner and one assigned subject. Teachers can switch revisions and download permitted PDFs.

收录 opens 错题本 and offers 考试档案 alongside it. Teachers can read confirmed mistakes and subject-assigned exams for linked students within their assigned subjects. The mistake list omits the explanatory deletion notice. The teacher portal exposes no worksheet upload, review, source-image or task detail routes. Learners and their linked family accounts manage recognition and confirmation in the User Portal.

Within an authorized exam, 填写成绩, 在线批改 and 导出带批注 PDF share one row of actions above the pages. 填写成绩 opens its form above that row and updates an overall score or separate A and B sections. 导出带批注 PDF downloads the saved pages and marks. See [exam scores and PDF export](../../../user_portal/docs/modules/ExamArchive.md#overall-and-section-scores).

## Continuous daily vocabulary (current)

[ADR-0024](../../../../docs/adr/0024-vocabulary-continuous-daily-routine.md) supersedes earlier vocabulary plan lifecycle and Homework-card descriptions in this spec. Vocabulary is available through Daily (student) and Daily (teacher); both homework query screens exclude all historical vocabulary rows through server counts/pagination. Settings need at least one book ([ADR-0026](../../../../docs/adr/0026-vocabulary-plan-requires-book.md)) plus an even daily total split equally between learning and assigned review; there is no review-only option, and an empty catalog shows that no plan can be set yet. The long-term routine has no end action; historic learning/check-ins remain visible. Empty scope hides scope-progress percentages. Teacher creation starts from the Daily class roster (the row's “管理” button), never the homework type selector.

Retired plan cards and VocabularyPlan homework rendering/enrichment are removed. Current settings use active only; cached clients temporarily receive latestFinished: null and explicit 409/410 rejection routes. Historical check-in/archive readers and migrations remain.

## Student reminders (催一下)

`NudgeButton.vue` (a `chip` on roster rows and cards, a `task` button in drawers) and the single
`NudgeSheet.vue` mounted in `App.vue` share `composables/useNudge.ts`. Texts come from
`utils/nudge.ts`; environment detection, copying and app jumps from `@shared/utils/shareText` and
`@shared/utils/shareActions`; links from `@shared/utils/studentLink`. A normal homework row is a
`.homework-card-shell` holding the row button and, as a sibling, its 催一下 chip, because a button cannot
contain another button. The chip overlays a slot the row reserves left of 查看详情. Behavior: [Student reminders](../../docs/modules/StudentNudge.md).

## Administration console

The console is a second Vite entry: `console/index.html` → `src/console/main.ts` → `src/console/ConsoleApp.vue`, built to `dist/console/` and served at `/teacher/console/`. It renders the shared `ConsoleShell` with `api-base="/teacher"` and shares no state, storage or code path with the teacher app. Behavior and deployment: [Administration console](../../docs/modules/AdminConsole.md).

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
src/teacher_portal/frontend/src/
├── App.vue                          # 主应用：PortalShell + 页面标题 + 五个一级页
├── main.ts                          # 入口
├── components/                      # Portal 独有组件（共享组件见下方引用）
│   ├── RecordCard.vue               # 错题本卡片（teacher_portal 独有）
│   ├── HomeworkCard.vue             # 作业页任务卡片（通用作业、打卡任务）
│   └── RecordList.vue               # 审核/错题/作业/日常页共用列表（嵌入时隐藏内部分类条，teacher_portal 独有逻辑）
├── composables/
│   ├── useAuth.ts                   # 认证与用户状态（provide StudentContext）
│   ├── useEnumOptions.ts            # 枚举选项加载
│   └── useModalManager.ts           # 模态层管理
├── styles/
│   └── global.css                   # 全局样式（CSS 自定义属性）
└── types/
    └── index.ts                     # 类型定义
```

### @shared 引用（共享组件，路径 `src/ruoyu.common/frontend/shared/`）

> The app uses the shared `PortalShell` layout.
>
> 完整清单与抽取历史见 [`src/ruoyu.common/docs/bff-shared/FrontendShared.md`](../../../ruoyu.common/docs/bff-shared/FrontendShared.md)

| 类别 | 组件 / 文件 | 引用路径 |
|------|------------|---------|
| 设计系统 | `styles/ink-paper.css` | `@shared/styles/ink-paper.css`（在 `main.ts` 中先于本地 `global.css` 引入） |
| layout | `PortalShell.vue` / `ProfilePanel.vue` / `LoginLanding.vue` | `@shared/components/layout/*` |
| common 组件 | `LoginDialog.vue` | `@shared/components/common/LoginDialog.vue`（传 `role="teacher"`） |
| common 组件 | `ConfirmDialog.vue` / `CloseButton.vue` / `ToastDisplay.vue` / `SkeletonCard.vue` / `ListPagination.vue` | `@shared/components/common/*` |
| data 组件 | `BaseDrawer.vue` | `@shared/components/data/BaseDrawer.vue` |
| data 组件 | `ImagePreview.vue` | `@shared/components/data/ImagePreview.vue` |
| data 组件 | `HomeworkAnnotationThumbnail.vue` | `@shared/components/data/HomeworkAnnotationThumbnail.vue`（批注渲染规则在 `@shared/utils/homeworkAnnotation`，与学生端共用） |
| data 组件 | `StudentSelector.vue` | `@shared/components/data/StudentSelector.vue` |
| data 组件 | `EmptyState.vue` | `@shared/components/data/EmptyState.vue` |
| data 组件 | `RecordDetail.vue` | `@shared/components/data/RecordDetail.vue`（错题详情，teacher 共用版本） |
| composable | `useStudentContext.ts` | `@shared/composables/useStudentContext`（由 useAuth provide） |
| composable | `useToast.ts` / `useLazyImage.ts` | `@shared/composables/*`（两端字节级一致已合并） |
| utils | `url.ts` | `@shared/utils/url`（`apiUrl` / `resolveImageUrl`） |
| utils | `record.ts` | `@shared/utils/record`（`getSubjectClass` / `formatTime` / `formatDateTime`） |

---

## 页面布局

### 整体结构（2026-10 Ink & Paper）

```
PortalShell（共享布局）
├─ Signed out: LoginLanding + LoginDialog
└─ 已登录
   ├─ 顶栏：学生切换（日常页不显示）/ 无外框的当前站点与账号菜单
   ├─ Mistakes: shared MistakeBook (confirmed archive)
   ├─ 作业：页面标题 + RecordList(category="homework", embedded)
   ├─ 日常 → DailyBoard (vocabulary and listening rosters, inline check-in calendars, student plan and learning-status drawers)
   └─ 我的：页面标题 + ProfilePanel（关联学生、改密、退出）
```

The shared mistake book uses the teacher palette. The confirmed archive and homework still use the local embedded `RecordList`. Daily uses `DailyBoard`. Desktop uses the navigation rail and mobile uses the bottom navigation.

Every primary page has one shared heading (`.page-overline`: the serif page name with a rule and its English label) and no introduction or side note. The homework page keeps 新建任务 at the end of the heading's line; below 390px the English label gives way to it.

### 账号菜单

The teacher's name and assigned subjects appear in the account button above 600px. One or two subjects appear in full. For three or more, larger screens show the first two and the total. At 600px and below with the student switch visible, the compact account entry shows its avatar and menu affordance; pages without the switch retain the full identity. The menu retains the full name and every assigned subject and identifies the current site. The sidebar and profile use the same name. Accounts without a registered display name fall back to the login name, or the last four digits for a phone login.

The shared account menu opens the profile and provides sign-out. It offers the student portal to a teacher with an explicit student portal grant and a confirmed learner mapping. Dual accounts can switch once or save the destination as their default for later sign-ins in this browser. Selecting a student inside the teacher workspace keeps teacher-mode subject restrictions.

### 未登录状态

When signed out, `PortalShell` hides the rail and bottom navigation. The header identifies the teacher portal even on phones. `LoginLanding` places the quote and sign-in button above the landscape in portrait. The button opens the [shared dialog](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#logindialog-设计说明) with `role="teacher"`.

---

## 功能模块详细说明

### 1. 认证与登录

| 功能 | 说明 |
|------|------|
| 账号密码登录 | 每次打开默认；使用 SignaCore 账号与密码 |
| 手机号登录 | 每次打开读取本门户能力，允许时才显示切换与验证码表单 |
| SSO 登录 | 从任一有权限门户切换，认证 JSON POST 至 `/api/auth/sso` |
| Session 恢复 | 页面加载时从 localStorage 恢复 token 和用户数据 |
| Token 过期检测 | 解码 JWT 检查 exp |
| 教师身份验证 | 登录后验证 `isTeacher` 字段 |

共享 [LoginDialog](../../../ruoyu.common/docs/bff-shared/FrontendShared.md) 负责方式切换、当前表单校验与敏感值生命周期。两种方式只分流本门户认证请求，完整成功后复用原唯一 Token/用户/学生/科目初始化；关闭或卸载取消在途认证，迟到结果不保存状态。学生端走根路径，教职端沿用相对路径，支持子目录部署。账户凭据由 SignaCore 配置。

每次打开重新发现，加载/失败/停用时密码仍可用且不显示短信控件或说明；无能力缓存。当前短信操作遇到严格识别的停用403时返回密码并显示固定说明。发送成功才计时，输入/方式变化和关闭/成功/卸载清空并取消；迟到 fetch/JSON/finally 不能影响新弹窗或账户。完整请求归属、失败与非保证边界只在共享 [LoginDialog 合同](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#logindialog-设计说明)维护。先部署兼容 SignaCore 和三个后端，再部署前端；没有真实短信或部署验收的推定。

本功能隔离回归：仓库根执行 `node --test tests/frontend/portal-login.test.cjs`（先在学生端运行 `npm ci`）；两端各自执行 `npm run build`。浏览器受控验收入口见[测试说明](../../../../tests/frontend/README.md)。

**登录前后的页面**：
- 未登录时不显示一级导航，只能通过 `LoginLanding` 的登录按钮打开登录窗口；`setTab` 在未登录时只调用 `showLogin()`，不记录目标页。
- `restoreSession` 用本地 refresh token 换票期间，`isRestoringSession` 为 true，`LoginLanding` 禁用登录按钮并显示“正在恢复登录…”；换票成功直接进入登录态，被拒绝或暂时失败则恢复普通登录按钮。本地 access token 仍有效时不经过该状态。没有本地资料缓存时，`/me` 成功后同样进入登录态并写回缓存；`/me` 进行中退出登录或换账号登录，其迟到结果会被丢弃；`/me` 10 秒未响应即中止，保留已从缓存恢复的状态。
- Sign-in opens Mistakes. Logging out returns to the landing page.

### 2. 一级页布局

| 一级页 | 说明 |
|-------|------|
| 收录 | Confirmed mistakes, exam papers and learning reports for the selected student. |
| 作业 | 当前学生的普通作业与周期性打卡任务，按状态分组；“新建任务”在页面标题右侧（手机与桌面均显示），调用 `RecordList` 暴露的 `openCreateTask()` |
| 日常 | Filter the attention-ranked vocabulary and listening rosters for all managed students. Tap a seven-day check-in to expand the calendar beneath the card or table row. 管理 opens the selected student’s 学习计划, with scope and notebook actions together. Listening rows open the listening calendar. The Daily header omits the student switcher. Summary-card explanatory notes wrap on phones instead of being truncated. A roster card's plan line (每日 30 词 · 教师安排) wraps between its parts instead of ending in an ellipsis; a part that moves to a new line starts flush, without the “·”. On a phone the filters wrap onto a second line rather than scrolling past the screen edge. On touch screens the module tabs, filters, check-in expansion and 管理 keep at least a 40px target; the seven-day target extends into the existing spacing rather than stretching the card. |
| 我的 | 教师账号、关联学生、改密与退出 |

The Homework badge uses `statusCounts[2]` for the selected student.

### 2.1 作业批改入口（2026-10 UI 调整）

作业详情弹窗底部固定「完成批阅 / 更新批阅」，正文滚动时仍可见；不再提供独立的「在线批改」按钮——有管理权（`canManage`）且存在提交图片时，点击任一提交缩略图即进入该图片的 `ImageAnnotationEditor`（缩略图为原生按钮，aria-label 为“在线批改第 N 张”）。进入 `ImageAnnotationEditor` 后，如果原图读取失败，编辑器保留在页面上并展示「原图加载失败」重试/关闭状态，不再静默自动关闭。

作业和试卷共用批改工具栏。原图解码后才能操作批注，加载失败时仍可切换图片。样式面板提供预设色、自定义颜色、粗细与预览。首次点击面板外的画布只收起面板。

Text scales with the displayed image width for homework and exams. Homework strokes scale with the same width. The editor measures rendered text and converts vertical extents to image-height units for selection. 本页批注 lists the current page’s text at reading size, including local edits.

在图上直接输入文字，回车提交，中文输入法选词时不提交。切换工具、换页或点击关闭时提交非空草稿。Esc 依次取消当前确认、收起面板、取消草稿或取消选择，无待处理操作时关闭编辑器。Tab 在编辑器内循环，关闭时焦点返回入口。

在输入框外可用 H/V/P/C/T 切换拖动、选择、画笔、打勾和文字。Ctrl/⌘+Z 撤销，Delete 或 Backspace 删除选中批注，左右方向键翻页，+、-、0 分别放大、缩小和还原。

每次批改后自动保存，顶栏显示状态。普通失败可手动重试，换页或关闭时也会重试一次，成功后才离开。版本冲突时禁止用旧令牌重试，只有明确确认放弃本地修改后才重新加载该页。

批注的批次/图形 ID 统一由 `newAnnotationId()` 生成；非 HTTPS/localhost 等没有 `crypto.randomUUID` 的测试环境会回退到 `crypto.getRandomValues`（再回退到时间随机数），避免进入批改界面时在 setup 阶段抛错。

### 3. Exam archive

The shared `ExamBrowser` shows papers for one assigned subject at a time. Switching students clears the open paper and its image URLs. A denied request or unavailable open paper clears the cached list and preview before offering a retry. A missing cover removes only the affected row. Use the same month groups, cover thumbnails, scores, page strip, zoom and explicit original-image action as the student archive. Opening a paper replaces the collection switch with a compact navigation row. The title and earned score sit above a fit-to-frame preview with a paper margin. The sticky 返回试卷列表 button returns to the current subject and list position. 在线批改 opens the same `ImageAnnotationEditor` as homework. Each page loads the stored original and the latest shared document. Each action saves automatically. Pen strokes stay within the page bounds. Renewing the same account’s access token keeps the editor open. Failed writes block navigation until saved. A conflict offers an explicit, confirmed discard and reload. Upload, analysis and exam metadata controls remain unavailable. See the [teacher exam contract](../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md#teacher-exam-archive).

### 4. 错题本

| 功能 | 说明 |
|------|------|
| Navigation | 收录 and 作业 are primary tabs. The embedded record list hides its own category switch. |
| Subject filter | Teachers with multiple assigned subjects can filter the confirmed archive within their authorized subjects. |
| Grade filter | Opening the archive or switching students selects the learner’s current profile grade. On desktop and mobile, the selector initially shows the selected grade and the next two lower grades in descending order. Near 小一 it shows the lowest three grades. A slim scroll indicator shows the position within the grade list. Teachers can scroll or use the arrow keys to reach any of the twelve grades. If the profile has no valid grade, the teacher selects a grade before the archive loads. Changing the grade returns to page one. The list, total and subject counts all use the selected grade, including after a pull-to-refresh. |
| Loading | While the re-practice book (`PracticeBook`) makes its first read, the page shows only a skeleton, for at most 3 seconds; the plain archive appears when the book is unavailable or slower than that. The archive opens on its skeleton: the first read starts before the first render, so 「暂无错题记录」 never shows before the read. Until the first page arrives, or when the first read fails, the total reads “共 — 道”. The confirmed archive displays the current page and its total as soon as the list request completes. Filter counts load in the background. A failed count request leaves the cards visible, and late counts from an earlier selection are ignored. |
| 列表读取失败 | 就地显示「列表暂不可用，请重试」与「重试」按钮（无障碍名称「重试列表」），并且不显示「暂无错题记录」空状态（读取失败不等于没有错题）；已有记录时保留当前页，错误行改为「列表没有刷新，请重试」 |
| 学科小标题 | 列表上方显示当前筛选的学科名（未选学科时为“全部学科”）与“共 N 道 · 学生姓名”；不显示“共 N 条记录”统计行 |
| 错题列表 | 使用紧凑的 RecordCard 展示错题记录（与学生端已确认错题一致），学科以不同颜色区分 |
| 图片预览 | 点击卡片图片弹出 ImagePreview |
| 分页 | 数字页码导航 |
| 试卷打印 | 错题本支持跨分页读取当前筛选下的已确认错题，选择题目后按 A4 试卷版式重新排版；题图、题干和带横线答题空隙进入浏览器打印预览，可选择保存为 PDF。 |

**RecordCard 布局（单条记录卡片）**：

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
│  └──────────────┘  └───────────────────────────────────┘  │
└──────────────────────────────────────────────────────────┘
```

- 错题本记录不显示状态标签，学科和年级标签上移至 `info-header` 行（与导入时间同行），导入时间右对齐
- Confirmed cards keep the description as their primary content, with a quiet background-free timestamp, a trailing detail chevron and content centred against the thumbnail. Record skeletons use the same compact subject/time header and two-line body.
- 年级标签始终使用默认灰色样式

### 4.1 作业本任务卡片

Teachers with multiple assigned subjects select a subject on the homework or confirmed mistakes page. Lists, totals and pending review counts are scoped to the selected subject.

| 功能 | 说明 |
|------|------|
| First line | The subject chips, then a one-line summary, and the type switch at the end. “{student}的作业” is a heading for screen readers only, since the top bar names the student. The summary reads “N 份待批阅” (or “没有待批阅的作业”), plus “N 份已过截止未提交” when ordinary homework still waiting for the student is past its deadline. Overdue work is found row by row, so that part is left out while the board is longer than one page. The summary is hidden while loading and when the list is empty. |
| 作业类型 | `PracticeTypeSwitch`, a segmented control (全部作业 / 普通作业 / 错题重练) at the end of the first line; full width on its own line on phones. |
| 状态筛选 | The shared status tabs (`.ip-tabs`, the same as in the student portal; buttons `.status-filter-btn` with `aria-pressed`) directly above the list: “全部 / 待批阅 / 进行中 / 已批阅” with counts. A board of one page (20 rows) counts and filters what is loaded. A longer board counts every page from the response's `statusCounts` and total, and 待批阅 and 已批阅 ask the server for their own pages (`status=2` / `status=3`), so work on a later page is never missed. Check-ins have no status on the server, so 进行中 still sorts the loaded page and an empty one says 「进行中的任务在其他页，可以翻页查看。」. 进行中 always starts from the first page. Creating a task from 待批阅 or 已批阅 of a longer board returns to “全部”. 「当前学生暂无作业」 is only for a student without any task; a failed read shows only its error, and with rows already on the page 「列表没有刷新，请重试」; an empty tab says 「都批完了」 for 待批阅 once everything is reviewed and 「当前筛选下没有任务」 otherwise. A page change scrolls to the head of the list; one that cannot be read leaves the pager on the page shown, and 重试 asks for the other again. On a phone the summary line keeps its height while it has nothing to say, also on an empty or failed list, so the filters below it do not move, and a reviewed row leaves its date out when it does not fit whole. Until the first page arrives, or when the first read fails, the count pills stay blank rather than showing 0, and the board opens on its skeleton, not on 「当前学生暂无作业」. The 待批阅 count is blue while it is above zero. Switching student or logging out returns to “全部”. |
| 分组 | 待批阅：已提交的通用作业（status=2）；进行中：待学生提交的通用作业（status=1）、打卡任务；已批阅：已批阅的通用作业（status=3）。Group headers use the shared `.ip-group-title`: a status-colored dot, the group name, its count and a hairline. The count reads “本页 N，共 M” when the group goes on over other pages. Each group is one surface of list rows separated by hairlines; the loading placeholder is the shared `homework-rows` skeleton. |
| Row | `HomeworkCard` matches the student homework rows. A lead icon seal shows the state: a document in amber while the student has yet to submit (red once overdue), a pen in blue for review, a check in green once reviewed and a calendar for check-ins. Next comes the title over one meta line: deadline, grading method and latest assignment date (`assignedAt ?? createdAt`). When the meta line wraps, the last fact goes down together with the assignment date, so the date never stands alone on a line. The trail holds the score, submission facts and the action. The submission facts keep one minimum width, so scores and actions line up down the list. The subject label appears only when the board is not already scoped to one subject (the teacher has several subjects and none is selected). When the row itself is narrower than 640px (a phone), the trail moves under the title and the submission facts run on one line. Re-practice papers use the shared `PracticeCard` with the same measurements, seal and tags. A check-in row names its start day the way other dates read (12月17日开始). |
| 列表读取失败 | 与错题本一致：显示错误行与「重试」，不显示「当前学生暂无作业」空状态，也不显示「当前筛选下没有任务」；已有记录时保留当前页，此时筛选为空仍显示该提示。The 错题重练 type reads its own feed: while that is on its way the board shows its skeleton, and when it fails the counts read “–” with one alert and 重试 for that feed, never a zero or an empty state |
| 通用作业 | The row does not repeat 待批阅 or 已批阅 from its group heading; only work in 进行中 that is not late carries a 待学生提交 tag. Deadline (“今天 / 明天 / 昨天 / M月D日 HH:mm”, or “不限截止”), then the grading method. For work still waiting for the student, a deadline later today is amber; a passed deadline is red with an “已过截止” tag beside it. A waiting submission (status=2) quotes the student's note under the meta line, and its “去批阅” action is a filled button. Reviewed work drops the deadline. It shows the score (“N%” for percentage, “N / 满分” for points) in place of the grading method, and “已提交 N 张图片” over the review date. Comment-only work quotes “评语：…” instead of a score. Waiting submissions show “已提交 N 张图片” over “{date time} 提交”; one that holds words alone reads “已提交文字” with a note icon. A waiting submission with at least one mark on its pictures has a blue 已开始批改 tag, so a half-finished review can be found again. Work the student has not submitted shows no submission line. Actions read “去批阅 / 查看批阅 / 查看详情”. Below 480px the submission time is dropped, and so is the image count next to a score, so neither runs into the action. |
| Check-in task | The meta line holds the start date, duration, student count, daily frequency and latest assignment date. The trail shows the current student's completion ratio over a progress bar, then 查看进度. |
| Card summaries | Use the current page’s `submissionSummary` or `submittedDays`, including zero. If a summary is missing or a pending picture submission lacks annotation state, fetch the corresponding detail or student progress in the background with at most four concurrent requests per list. Stop on navigation and discard late results. A failed read affects only its own card. |

- 学科标签必须显示枚举名称，不直接显示 `subject` 数字值。
- 点击卡片：通用作业进入批阅详情，打卡任务进入进度详情。

### 4.1.1 Homework assignment form

The worksheet picker and math renderer load when the Normal assignment form opens with a selected student. A failed chunk load shows a reload instruction. The other assignment fields remain available.

Normal homework and check-in tasks use the current page student automatically.
The subtitle names that student; the drawer has no student selection control.
Without a current managed student, submission is disabled. Switching students
clears the old draft, cancels its uploads and isolates late create responses.
Each submit sends one request for the student captured at that moment. Success
clears and closes the form; failure keeps the same student's draft for retry.
Daily vocabulary settings keep separate targets. Historical multi-student batches
remain readable. Form and API rules are maintained in
[Teacher homework](../../docs/modules/H/Homework.md).

Creation and editing share `styles/homework-form.css`, scoped to
`homework-form-drawer`. Both use a full-width mobile sheet, fixed title/context and
footer actions, and a separately scrolling form body. Editing is a 620px desktop
drawer. Creation is 620px from 768px and 960px from 1024px, where a 300px preview column
sits beside the form.

The creation subtitle names the page student and grade (布置给 …). Two type cards
(通用作业 / 打卡任务, each with a one-line description) replace the segmented switch.
The form is numbered: 01 基本信息 (subject when needed, title with a 0/100 count, then
the deadline or check-in window), 02 内容与材料 (instructions, question-bank worksheet,
images and links) and, for normal homework, 03 批阅方式. The deadline input is followed
by quick picks 明天, 本周日, 下周一, 一周后 and 不限. Picks that fall on the same day collapse
into one. A note below spells out the chosen day, the 23:59 cutoff and the days left,
and warns about a past date. Check-ins offer 今天, 明天 and 下周一 starts, a −/+ day stepper with
7/14/21/30-day picks and the resulting date range. On phones the quick picks form one
even row under the full-width input.

The preview column shows a card for the task as it is being written: type, subject,
title, timing, instructions, materials and grading. Below it, a readiness list names
each requirement that still blocks 创建任务. Each item that belongs to a field moves
focus to that field. From 768px the footer repeats the first missing item, or
whom the task goes to, beside the actions. Fields use associated labels, visible
keyboard focus and 16px mobile input text. Type cards drop their icons below 360px;
controls must not overflow at 320px width.
Editing uses `HomeworkContextTags` beneath its heading to identify the student,
subject, submission status and grading scheme. The status tag reads
`待学生提交`, `待批阅` or `已批阅`, the same words as the homework card. Normal badges use compact labels
such as `100 分制`, `正确率` and `不计分`; check-in editing shows `打卡任务`
without a grading badge. Unknown student names are omitted. The grading tag follows the draft.
Normal homework uses the same grading fields in the edit drawer at every status.
Only an actual scheme or maximum change on reviewed work prompts for confirmation
before saving. Cancel keeps the draft. Confirm clears the previous score and
returns the submission to 待批阅 with comments and annotations intact.
Daily vocabulary drawers keep their own layout.

The shared creation and editing grading selector is a native radio group with arrow-key navigation.
Its focusable inputs stay inside the visible options. Switching among Points,
Percentage and CommentOnly preserves the form height, scroll position and other
draft fields. The shared detail area shows the maximum score or a mode explanation;
inactive details retain layout space but are hidden and cannot receive focus.
Returning to Points retains and validates its maximum; other modes omit that
maximum from submission.

### Teacher task dialog actions

Homework creation/editing, review details, check-in progress and Daily drawers use
`styles/task-dialog.css` for buttons and fixed action areas. Desktop footers align
compact actions to the right; mobile footers give the primary action the remaining
width. Action buttons keep a consistent 44px minimum height, outline secondary buttons,
solid primary buttons, visible keyboard focus and disabled/loading states. Loading
never shifts the action area. Close controls remain in the fixed header with a 44px
target at every width.

Normal and check-in details place the **作业操作** menu in the header beside close.
It contains **编辑作业** and a separated destructive **删除作业** action; deletion is
disabled with a reason after submission. The menu supports arrows, Home/End,
Escape, outside click and focus restoration. Opening editing or confirmation locks
the parent drawer's dismissal. Editing starts focus on its heading without opening
a mobile keyboard or scrolling the form. Review/annotation actions stay in the detail footer.

The daily plan drawer saves scope changes locally with 保存教材 and stays open. **撤销指派** is an
outlined danger button in a separate section below the settings, with its effect
explained beside it. Save/revoke locks the form, tabs and dismissal until settled.
Delete/revoke confirmations use the shared dialog's opt-in managed focus and cancel
lock: initial focus is on cancel, Tab stays inside, Escape closes only the top
confirmation, and neither cancellation nor repeated confirmation runs while busy.
Listening details place previous/next student actions and position in the footer.

### Assignment attachments and actions

The homework form supports up to 9 images and 10 HTTP(S) links. Both creation and
editing label the image section “图片（最多 9 张）”. Normal and check-in
details show a separate attachment section using the shared `HomeworkAttachments`
component. Only `canEdit` exposes assignment editing; `canDelete` enables the
confirmed delete action. Submitted tasks show a disabled delete item and reason in the menu.
The edit drawer retains its draft on failure, blocks saving during upload, and
locks submitted check-in date windows. See [Teacher homework](../../docs/modules/H/Homework.md#attachments-and-assignment-management).

The image editor uses a labelled, keyboard-accessible upload tile instead of the
browser's default file button. Selected images appear in a three-column thumbnail
grid with numbered previews and labelled remove controls. It shows upload progress,
selection counts and inline errors. Link rows keep the URL input and remove action
together. Upload limits, partial-success retention and submission payloads are unchanged.
Creation/edit submission and dismissal controls stay visibly disabled while busy.
Responsive and interaction verification is documented in
[frontend browser checks](../../../../tests/frontend/README.md#homework-creation-and-editing).

Normal editing shows a date-only deadline input and clear action directly after
the title. Like creation, a newly selected date ends at 23:59:59.999 in the browser's
local timezone, serialized as UTC. The form explains the 23:59 cutoff; leaving the
date untouched preserves historical deadline precision. Saved edits refresh the server's `assignedAt`; cards show
`assignedAt ?? createdAt`, keeping the check-in start date on a separate line.

### 4.2 通用作业详情

- Normal detail uses a single-column drawer (760px maximum on desktop, full-width on mobile). The drawer header carries the homework's own title, compact student/subject/status/grading tags and, only when present, the deadline; while loading it shows the title the list already knows, and 作业详情 only when that is missing. The drawer is a labelled dialog: it takes the keyboard, keeps Tab inside and returns focus to the row. A layer opened from it (the edit form, a picture preview, a confirmation) has the keyboard until it closes. A detail that cannot be read shows one alert with 重试 instead of an empty panel. The body starts with the requirements, then attachments, student submission and review. On phones the 作业操作 button folds to three dots and keeps its accessible name. It has no separate metadata grid or repeated grading explanation. Labels wrap at narrow widths and long names/titles cannot create horizontal overflow.
- Submission content preserves both current and legacy comments and image annotations. A valid submission timestamp appears beside the submission heading only after submission; missing/invalid dates and zero-image counts are omitted. When the homework has a deadline, the timestamp is followed by “按时提交” (green) or a red “逾期 N 分钟 / 小时 / 天” pill. Image counts appear once beside the submitted thumbnails. A pending task shows its status tag without an empty submission/review section; when it has no requirements or attachments either, one note says 「等学生提交后，就可以在这里批阅。」. Empty review comments/results have no placeholder text; a genuine score of zero remains visible.
- Thumbnails fill a grid of at least 148px columns (three columns on phones). Each carries a caption below the full page with a pill that says what a tap does: “批改” for managing teachers, “已批注” in red once the page has an annotation, and “查看” without manage rights. Phones show the pill's icon only. The student's note sits under the pages as a blue “学生留言” quote, matching the list card.
- 有管理权（`canManage`）时点缩略图进入该图片的在线批改；没有管理权时点缩略图用 `ImagePreview` 查看原图。批阅编辑器定位到所点的图片，编辑器内切换图片时同步当前索引。
- Fixed review actions remain permission-driven. Pending tasks and read-only viewers have no review submit button; missing review permission is still explained, and a read-only viewer of reviewed work sees 批阅结果 with its time. The grade lives in the footer beside “完成批阅 / 更新批阅”, so the score being handed in stays in view while the pages scroll. It is a stepper: minus, the value and plus, followed by “/ 满分” or “%”. Steps are 1 point, or 5% on a percentage, and stop at zero and full marks; the up and down keys step the same way and the wheel never changes the value. Focusing the field selects the grade, by key or by press and in Safari too, so typing replaces it. A rejected grade is explained beside or above the stepper without moving it. The grade opens on full marks, and while that is unchanged the button reads “按满分完成”. An out-of-range or over-precise value turns the dock red, says why (“请填 0–满分” or “最多两位小数”) and disables the submit button. Phones hide the “得分 / 满分” caption from sight, not from screen readers, but keep the reason for a rejected value on its own line. Comment-only work has no grade dock. The body keeps an optional 评语 box with a live “N / 1000” count. Annotation saving is automatic after each grading action and remains independent of submitting the review, with one short hint under the pictures for managing teachers.
- A grade or comment that has not been submitted is a draft. The close button, Escape, the backdrop and dragging the sheet down all ask 「不提交就关闭？」 first, and leaving or reloading the page asks through the browser. Saving 编辑作业 reads the homework again and keeps the draft; when the grading scheme changed, an edited grade is cleared and must be given again. The 编辑作业 form asks 「不保存就关闭？」 in the same way once something was changed. Closing a waiting submission after marking its pictures says 「批注已保存，这份作业还没完成批阅」. A failed submit says why above the grade, keeps the draft and unlocks the drawer, also when the connection dropped. When the homework changed meanwhile (`HOMEWORK_CONFLICT`), 读取最新内容 loads it again under the draft so the teacher can submit once more. If someone else has reviewed it (again) by then, a note gives the recorded result, with the comment when the draft has another one, and an untouched default grade is cleared, so full marks never replace it by accident. While a review is sent or the homework is read again, the grade, comment and pictures are locked. A request without an answer for 30 seconds (60 for a full picture) counts as failed, in the list and the edit form too. When an expired sign-in closes the panel, a toast says the review was not submitted and the draft is offered again to the same teacher on reopening the homework, until the page is reloaded.
- On these screens (the detail, 打卡详情, the edit form, the annotation editor, the picture preview, the menu and the confirmations) the browser's Back, which is also the phone's back gesture, closes the topmost layer the way its own close button does, questions included, instead of leaving the portal (shared `useBackClose`; the picture preview registers itself on every page). A drawer closes on its backdrop only when the press began there, so selecting text past the edge keeps it open.
- The edit form says in its fixed footer what became of a save and, while 保存修改 is disabled, what is missing (a title, a valid link, a maximum, dates). It stays open when the homework changed meanwhile: 读取最新内容 takes over the current version except in the fields changed here. A deleted homework says so, and leaving it reads the list again; so does leaving after a submit that got no answer, which may have been recorded.
- After a review is saved the list behind is read again without its skeleton. While other submissions of this student wait, the drawer stays: it shows 批阅完成 with the recorded grade and comment, 修改这次批阅, 返回列表 and 批下一份, which opens the waiting row after the reviewed one (then those above it, then other pages). While another page is looked up the button reads 正在打开…; leaving calls it off. A reviewed row counts as reviewed at once, also when the list cannot be read again; work put back among the waiting by another grading method counts as waiting in the same way until it is reviewed. With nothing left it closes with a 批阅完成 toast; so does a correction of a review that was already there when the drawer opened, with 批阅已更新. A panel that has just replaced the one under the finger ignores presses briefly, so a second tap on the submit button cannot skip the result or submit the next homework.

### 4.3 日常背单词设置

The Daily roster opens a drawer titled with the selected student’s name. 学习计划 contains the scope summary and notebook. 学习情况 opens learning history. The scope editor uses `VocabScopeEditor` and the shared `VocabularyScopeBooks` for ordered book and unit selection. It loads the current scope when editing. Adjusting a book reveals its ordered units. Adding or replacing a book opens the searchable, filterable catalog. Each book must be selected and changed units loaded before saving with the current plan version. A separate 每日学习量 control shows the daily total and saves half that value as the per-group count with the current version. 撤销指派 requires confirmation and returns control to the student. See [teacher vocabulary plans](../../docs/modules/Vocabulary/TeacherVocabularyPlans.md).

### 4.4 学生背单词概览

已移除：日常学生抽屉不再提供学习概览，概览组件、`useVocabularyOverview`/`useVocabularyPlanStats`/`useVocabularyPlanCatalog` 与 BFF 的概览、单学生计划统计接口均已删除。已掌握、待复习、易错词数与范围进度显示在[全班看板](../../docs/modules/DailyRoster.md)的名单上，打卡月历在名单卡片内展开。

The three learning counts on a roster card open the matching list under 学习情况 (`VocabularyLearningStatus`). Both tab rows support arrow keys, Home and End. The pinned category tabs preserve each list's search and reading position. 已掌握 and 待复习 use `VocabularyWordList` with `useVocabularyWords`. Search replaces stale matches immediately. A failed append keeps the loaded rows and retry control together. 易错词 uses `VocabularyErrorProne` with the drawer's student. See [teacher word lists](../../docs/modules/Vocabulary/TeacherVocabularyWords.md) for keyboard behavior, 44px tap targets, 16px search text and the data contract.

### 4.5 学生易错词

紧凑卡片默认展示单词与词义、“错 N / M”与错误率、英译中、中译英和“填字母”三行短正确率条（含百分比和可访问标签）与理由标签。 The bars sit under a 各题型正确率 caption and are coloured by rate (below 50% seal red, below 80% gold, otherwise green); percentages drop a trailing .0.“详细记录”保留各题型作答/错误次数、遗忘、覆盖和最近作答，页级“判定依据与数据覆盖”保留窗口、阈值和全局历史；全局历史不足仍直接提示。

易错词组件（mounted in the drawer's 学习情况 tab; it reads the `studentId` prop and falls back to the current student）显示分页、服务端理由/阈值、三种题型的真实作答与nullable比例（无作答显示“暂无作答”且不绘制比例）、全局/卡级覆盖及不足；空页保留全局提示，未知不置零。独立错误重试，同学生失败保留原页并标未刷新；切学生回第1页，退出/关闭/卸载取消并拒绝迟到。完整合同见[教师易错词能力](../../docs/modules/Vocabulary/TeacherVocabularyErrorProne.md)。

The 学习计划 tab includes 补充生词 (`VocabularyNotebook`, teacher mode) for English teachers. They can search for words, submit meanings and remove entries. Rejected items show the review reason and support inline resubmission. A revised item shows the original text and review note. See [teacher notebook](../../docs/modules/Vocabulary/TeacherVocabularyNotebook.md).

### 4.6 计划进度与打卡统计

全班看板的范围进度由名单接口一次读取，作业列表不补充背单词参数、统计或展示旧计划；单学生计划统计接口已删除。普通作业与周期打卡详情保持。

### 5. 学生选择器

界面、桌面/手机呈现与键盘行为见共享组件的[学生选择器](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#学生选择器)。

| 功能 | 说明 |
|------|------|
| 多学生切换 | 教师可关联多个学生（家长角色） |
| 默认学生 | 自动选择 `isDefault=true` 的学生 |
| Save default | Wait for `/api/student/set-default` to succeed before applying the default and switching. On failure keep the candidate for retry or switching without saving. See [student selector](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#学生选择器). |
| 影响范围 | 切换学生后刷新列表 |

---

## API 调用汇总

| API | 方法 | 说明 |
|-----|------|------|
| 登录与发送验证码 | — | 合同见[后端认证能力](../../docs/modules/Auth/Login.md) |
| `/api/auth/sso` | POST | SSO 登录（接收 refreshToken） |
| `/api/auth/me` | GET | 获取当前用户信息 |
| `/api/mistake/{id}` | GET | 获取单条错题详情（含 root_cause） |
| `/api/mistake/list` | GET | 获取学生已确认错题列表 |
| `/api/admin/vocabulary/assign` | POST | 指派背单词计划并布置作业（只给无进行中计划的学生新建；BFF 编排，逐学生结果） |
| `/api/admin/vocabulary/students/{id}/error-prone` | GET | 易错词义分页与真实历史覆盖 |
| `/api/admin/vocabulary/students/{id}/words` | GET | Mastered words (`view=mastered`) or due meanings (`view=due`), paged, optional `q` search |
| `/api/admin/vocabulary/students/{id}/plan` | GET | 查询单个学生当前计划（创建弹窗“已有计划”标记） |
| `/api/admin/vocabulary/plans/{id}` | PUT | 修改/调整计划参数（version 透传；`segments` 为完整有序书单；含学生自建计划，保存后转为教师控制） |
| `/api/admin/vocabulary/plans/{id}/end` | POST | 旧入口授权后返回409，不结束任务 |
| `/api/admin/vocabulary/plans/{id}/revoke` | POST | 撤销指派（删作业行 + 控制权归还学生） |
| `/api/admin/vocabulary/catalog/books` / `.../units` | GET | 词书与单元列表 |
| `/api/student/set-default` | POST | 设置默认学生 |
| `/api/enum-options` | GET | 获取枚举选项 |
| `/api/image/?path=...` | GET | 获取图片 |

---

## 设计系统

### 与 User Portal 的协作原则

Teacher Portal 与 User Portal 共用同一套 CSS 自定义属性命名，以保证组件结构、交互节奏和呈现细节的一致性；通过不同的色板取值区分两个门户的色调气质。

- **Teacher Portal**：冷色调 Slate 色系，营造专业、审慎的视觉氛围。
- **User Portal**：暖色调 Stone 色系，营造亲和、学习感的视觉氛围。

### Skins

Signed-in pages, the signed-out landing and the administration console can use the default **纸墨** skin, the **日知** skin, a separate 青绿山水 scheme with its own layout (a narrow 84 px icon rail, journal headings, landscape heroes and, on wide screens, a context column), or the **明窗** skin, a clean indigo workspace (a 236 px white sidebar, the page title and a one-line hint in the top bar, segmented tab rows and card grids). None is a dark mode; light and dark are left to the browser. Readers choose on the 我的 page (外观) or in the account menu. In the console, the palette button beside sign-out steps to the next skin. In 日知 the teacher brand is 黛蓝 `#2e4a6b`. Under 日知, 日常 keeps student cards at every width (no table), marks cards that need attention with a coloured top bar and, from 1280 px, moves yesterday's summary into a right column; 日常 and 我的 use the journal heading. In 明窗 the brand is indigo `#4f46e5`, and 日常 sets yesterday's count and the week's bars on a full-width indigo banner with the three filtering numbers as separate cards below it. The choice is stored only in this browser's `localStorage` (`portalSkin`), which is shared with the User Portal on the same origin. No backend or database stores it. The rules, tokens and pre-paint script are in [Skins](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#skins).

- A colour that must read in every skin is a token. Text on a filled brand surface uses `--color-on-brand` or `--paper-high`, never `#fff`. Text on a seal or red fill uses `--color-on-accent`. A token's paper value must equal the literal it replaces, so paper does not change; if no token fits, keep the literal (it must still read in 日知 and 明窗) or override it under `:root[data-skin="rizhi"]` and `:root[data-skin="mingchuang"]`.
- A role-colour token added to `:root` in `global.css` also needs its 日知 and 明窗 values in the `:root[data-skin="rizhi"]` and `:root[data-skin="mingchuang"]` blocks. A skin rule in a scoped `<style>` is written `:root[data-skin="rizhi"] .x`, never wrapped in `:global()`.

### CSS 自定义属性

| Token | 取值 | 说明 |
|-------|------|------|
| `--color-brand` | `#1e293b` | 主品牌色（按钮、激活态、强调条） |
| `--color-brand-light` | `#334155` | 品牌色悬停态 |
| `--color-brand-lighter` | `#64748b` | 品牌色弱化态 |
| `--color-surface` | `#f8fafc` | 页面背景、输入框背景 |
| `--color-surface-elevated` | `#ffffff` | 卡片、弹窗、抽屉背景 |
| `--color-surface-subtle` | `#f1f5f9` | 次级表面、hover 背景 |
| `--color-border` | `#e2e8f0` | 常规边框 |
| `--color-border-subtle` | `#f1f5f9` | 分隔线、极弱边框 |
| `--color-border-hover` | `#94a3b8` | 边框悬停态 |
| `--color-text-primary` | `#0f172a` | 主标题、正文 |
| `--color-text-secondary` | `#334155` | 次级文字 |
| `--color-text-tertiary` | `#64748b` | 辅助文字 |
| `--color-text-muted` | `#7a8ba0` | 占位、禁用、时间戳（对比度 ≥ 4.5:1） |
| `--color-overlay` | `rgba(30, 41, 59, 0.35)` | 抽屉/弹窗遮罩背景 |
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
| `--shadow-rest` | `0 1px 3px rgba(15,23,42,0.04), 0 1px 2px rgba(15,23,42,0.02)` | 静态阴影 |
| `--shadow-hover` | `0 8px 24px -6px rgba(15,23,42,0.08), 0 4px 8px rgba(15,23,42,0.03)` | 悬停阴影 |
| `--shadow-active` | `0 2px 6px -2px rgba(15,23,42,0.06)` | 按下阴影 |
| `--shadow-elevated` | `0 20px 48px -12px rgba(15,23,42,0.12)` | 全局提示、模态阴影 |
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
- 共享组件（见 `FrontendShared.md` 清单，含 `PortalShell`/`BaseDrawer`/`CloseButton`/`ConfirmDialog`/`ImagePreview`/`LoginDialog`/`StudentSelector`/`ToastDisplay`/`ReviewDetail`/`RecordDetail`/`EmptyState`/`SkeletonCard` 等）在两端门户中保持结构、间距、动画一致，仅色板取值不同。`RecordCard`/`RecordList` 因业务差异过大保留 Portal 本地。
- 状态标签、按钮、卡片等交互元素的 hover / active / disabled 态必须使用变量，或 `rgba(..., 0.x)` / `color-mix(in srgb, var(--color-xxx) N%, transparent)` 形式，保持透明度一致。
- 动画时长统一为 `0.2s`（微交互）、`0.3s`（通用过渡）、`0.35s`（页面/列表过渡）、`0.4s`（模态/抽屉入场）、`0.5s`（抽屉展开）。
- `BaseDrawer` 的页头、正文和页脚共用 `--drawer-inset`（默认 24px）作为同一条内容边；弹窗变体只改容器上的该变量，不单独写页头或页脚的左右内边距。页头右侧取 `calc(var(--drawer-inset) - 14px)`，使 44px 关闭按钮内的图标与正文右缘对齐。
- 所有 `border-radius` 必须使用 `--radius-sm` / `--radius-md` / `--radius-lg` / `--radius-xl` / `--radius-full` 变量，禁止在业务组件中直接写死 `8px` / `12px` / `16px` / `20px`；组件级非标准圆角（如 `6px` / `10px` / `14px` / `50%` 等）可保留。
- 所有 `transition`、`animation` 的缓动函数必须使用上述 CSS 变量（如 `var(--ease-out-quart)`），禁止写死 `cubic-bezier(...)`。
- 组件局部阴影优先复用 `--shadow-rest` / `--shadow-hover` / `--shadow-active` / `--shadow-elevated`；若需品牌色投影，使用 `color-mix(in srgb, var(--color-brand) N%, transparent)` 或对应文本色的 `color-mix`，保持透明度与另一端一致。
- A page or panel read that fails shows the shared `.ip-alert` from `ink-paper.css`: an icon, the message, and the retry button at the end of the line. It does not use a local red box. Nothing next to the alert may contradict it. No empty state or empty line is shown, totals read “–” rather than 0 (class `.ip-unknown`, or the count pill without its fill), and no line still says it is loading. The icon, message and buttons keep one row at every width; a long message wraps inside its own column. If an earlier page stays on screen, the message says that it was not refreshed. Form validation, chat and console messages keep their own styles.
- A read in progress is shown in one of two ways. A line of text (正在读取…) carries the shared `.ip-loading` ring, with `.ip-loading--center` in a centred place. A whole page or card shows a skeleton with the proportions of what it replaces: `SkeletonCard`, or `.ip-bone` blocks inside the component's own layout (as in the class 日常 board). Skeletons built from bones are `aria-hidden`, next to a visually hidden `role="status"` line, and stop shimmering under reduced motion.
- A tile that shows an image from the server marks its `<img>` with `v-image-state` (`@shared/utils/imageState`). While the file loads, the tile shimmers like a skeleton. If the file can't be shown, the tile shows an icon and 图片加载失败 instead of the browser's broken-image icon and alt text; badges and buttons in the tile stay. Local previews of files being chosen don't need it.
- A question before an action is asked in the shared `ConfirmDialog` with `managed-focus`, never in the browser's `window.confirm`.
- Dates and times on student and staff pages come from `@shared/utils/dateTime`. They count calendar days in local time: 今天, 明天, 昨天, otherwise 12月9日, and the year only outside the current year (2025年12月9日). Times are 24-hour without seconds (今天 15:38). A `<time>` showing a short label gets the full moment as its `title` (`exactLabel`: 2026年12月11日 周五 15:38). Pages do not call `toLocaleString` on dates, so the browser language never changes the format. Console tables keep their `YYYY-MM-DD HH:mm` columns.
- A button or line that is busy ends with the typographic ellipsis: 提交中…, not 提交中....

---

## 设计规范

- **配色**：Slate 色系（`#1e293b` 主色），CSS 自定义属性
- **布局**：Tab 基础布局，移动端优先
- **抽屉**：BaseDrawer 通用组件，支持拖拽关闭、模态层管理
- **图片预览**：ImagePreview 组件，支持缩放/拖拽/多图切换 (the pictures follow the finger, the mouse or the ← → keys; after closing, the page is at the last picture viewed)
- **Toast**：全局 ToastDisplay 组件
- **认证**：JWT Token 存 localStorage，fetch 请求自动附加 Authorization Header

---

## UI 优化记录

### 2026-06-25 对比度修正

`--color-text-muted` 从 `#94a3b8` 调整为 `#7a8ba0`，在 `#f8fafc` 背景上对比度从 ~3.0:1 提升至 ~4.6:1，满足 WCAG AA 标准。

### 2026-06-25 Tab 图标 SVG 化

Tab 切换栏的 emoji 图标（⏳✅📝）替换为内联 SVG 图标，确保跨平台渲染一致性。SVG 图标尺寸 16x16，`stroke-width: 2`，使用 `currentColor` 继承文字色。

### 2026-06-25 RecordCard 信息层级优化

- 时间戳（`.upload-time`）从 `--color-text-muted` 调整为使用 `--color-text-muted`（已修正对比度），字号保持 11px，增加 `letter-spacing: 0.01em` 提升可读性
- 描述文本（`.record-comments`）字号从 13px 调整为 13.5px，`line-height` 从 1.6 调整为 1.65，增强正文可读性
- 学科标签（`.ip-subject`）和状态标签（`.ip-tag`）保持现有对比度，作为卡片主信息层级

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

**样式规范**：
- 容器居中，padding `64px 20px`
- 图标圆形背景 80x80，使用 `--color-surface-subtle`
- SVG 图标 40x40，使用 `--color-border-hover`
- 标题 15px，`--color-text-tertiary`，font-weight 500
- 描述 13px，`--color-text-muted`

### RecordDetail 组件

错题详情抽屉，展示错题图片、根因分析与学科/年级标签。

**Props**：

| Prop | 类型 | 说明 |
|------|------|------|
| ``visible`` | ``boolean`` | 控制抽屉显示 |
| ``record`` | RecordItem \| null | 列表项引用（fallback） |
| ``detailData`` | RecordItem \| null | 详情 API 返回的完整数据 |
| ``loading`` | ``boolean`` | 详情加载中状态 |

**Events**：

| Event | 参数 | 说明 |
|-------|------|------|
| ``close`` | - | 关闭抽屉 |
| ``open-preview`` | urls: string[], index: number | 打开图片预览 |
| ``retry`` | - | 详情读取失败后重新读取 |

旧版"AI 重新分析根因"按钮、Job 轮询与 `reanalyzed` 事件已于 2026-11-30 移除。

### SkeletonCard 组件

Loading placeholder for lists and detail drawers. It mirrors the content that replaces it, so the page or drawer does not shift when data arrives.

**Props**：

| Prop | 类型 | 说明 |
|------|------|------|
| `count` | `number` | Optional number of placeholder cards (or text sections for `detail`), default 3 |
| `variant` | `'record' \| 'homework-rows' \| 'detail'` | Optional, default `record`. The homework board passes `homework-rows` |
| `media` | `boolean` | `detail` only: lead with a photo block |

**样式规范**：
- `record`: the same outer size and layout as RecordCard (flex row, gap 14px, padding 14px), a 96x96 thumbnail, a compact subject/time header and two description bars.
- `homework-rows`: a status group header, then one grouped surface of list rows separated by hairlines, each row with a subject mark, title and subtitle bars and an action pill. Both Portals' homework lists use it.
- `detail`: the loading body of a detail drawer, announced as `role="status"` 正在加载. Each section is a short label bar and two text bars. With `media`, a photo block leads (1.9:1 on phones, the mistake photo frame; the legacy upload detail puts it after its details, as it renders on phones); from 768px the photo and text sit side by side on the even split of the mistake detail, and the drawer opens at its 1100px gallery width. Both Portals' homework, check-in and mistake detail drawers use it instead of a spinner or a 加载中 line.
- Bones use `--color-surface-subtle` with one soft highlight sweep (1.6s, staggered per card); the sweep stops under `prefers-reduced-motion`.

### 2026-06-26 科目筛选修复

待审核 Tab 的科目筛选使用 != null 替换 truthy 检查，避免 selectedSubject 为 0 时参数漏传。后端 PendingItems 增加教师科目为空的早期返回到保护，防止无科目时返回全量数据。

### 2026-06-27 科目筛选"全部"选项 + 缩略图懒加载

**科目筛选"全部"选项**：
- 科目筛选标签条增加"全部"按钮（value=null），位于各科目按钮之前
- 点击"全部"时 `selectedSubject` 设为 null，前端不传 subjects/subject 参数，后端返回教师所有授权科目的数据
- 错题本列表后端 MistakeController.List 不再在无 subject 参数时默认使用 `teacherSubjects.First()`，改为不按科目过滤（返回所有授权科目）
- 科目筛选标签条仅在 `teacherSubjects.length > 1` 时显示；教师仅 1 个授权科目时不显示选择器，`selectedSubject` 自动设为该唯一科目，查询时携带 `subject` 参数（与学生端单科目行为一致）

**缩略图懒加载**：
- 两端 RecordCard 的 `<img>` 使用 `useLazyImage` composable 实现 IntersectionObserver 懒加载
- 卡片不在可见区域时不加载缩略图，进入可见区域时才发起请求
- 加载中显示统一的 loading spinner（旋转动画），图片加载完成（@load）或失败（@error）后隐藏
- 复用已有的 `placeholderImage`（内联 SVG）作为 @error 回退

## 自助修改密码

“我的”页仅在 `isLoggedIn && userInfo?.authMethod === 'Password'` 时显示“修改密码”（区分大小写），并保留 `aria-label`。恢复后的 `/me` 更新入口资格。两端共用 [ChangePasswordDialog](../../../ruoyu.common/docs/bff-shared/FrontendShared.md)，调用本站 `apiFetch` 与既有 token/路径前缀，成功后只清除本站登录状态并打开登录框。Login and change-password fields reuse the shared `PasswordField`: users can temporarily reveal or conceal a password without changing its label, autocomplete or exact submitted value. Clearing, closing, disabling or switching fields restores masking. Inputs use the portal-brand focus ring. The concise policy hint lists the eight-character, uppercase/lowercase and numeric requirements and is associated with the new-password field.

当前、新、确认密码只在交互内存中；原样提交当前/新密码，确认不出站，不复制密码策略作阻断。空项/不一致本地提示；请求期间禁止重复提交和关闭（包括移动拖拽）。已知业务失败清空三项后可重新填写；401 沿用本站处理；未知结果提示可能已生效。退出、token/账户/资格变化及卸载取消请求并清空，迟到结果不能影响新会话。完整交互和安全结果识别见共享组件说明，后端权限与结果合同见 [PortalAuthBff](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#self-service-password-change)。

回归：仓库根 `node --test tests/frontend/portal-change-password.test.cjs` 与既有登录专项；本端 `npm ci && npm run build`。手机/桌面受控验证见[测试入口](../../../../tests/frontend/README.md)。后端先部署；真实 SignaCore 改密及跨设备会话撤销仍需部署验收，其他站点本地 token 不在本站退出范围。

连续切换使用现有登录表单和各门户独立凭据；完整接口、权限和兼容规则见[同域连续切换](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#同域连续切换契约)。

## Daily and review request budgets

Daily loads only the visible vocabulary/listening roster. Closing a read-only student drawer
does not reload the class; successful settings writes still refresh it. An unavailable vocabulary
overview does not hide independently available check-ins. Navigation badges refresh on login,
student changes and completed reviews, not each tab switch; superseded badge requests are aborted.
Pending-review list responses carry all authorized subject counts, so that list does not issue
additional per-subject page-size-one queries.

Teachers see crops for questions in their assigned subjects. The original worksheet image is available when it belongs to visible questions and contains no questions classified in an unassigned subject. Whole-task reanalysis requires access to every question.

## Mobile pull to refresh

Homework, the confirmed mistake archive and the daily class board support the gesture. The board reloads only the selected vocabulary or listening module. Start a single-finger downward drag at the top of the main scroll area and release after the prompt changes to 松手刷新. The page continues to follow the finger with increasing resistance past the release threshold. Moving back below it cancels the refresh. On release the page settles to the loading indicator or returns to rest. Reduced-motion mode skips the settling animation. A refresh keeps the current filters and selection. A second pull during the same refresh, scrolling back to the top, and gestures inside a dialog or drawer do not trigger another read.

## Agent questions

The eligible learner's 收录 page exposes 学习问答. The dialog uses the portal session, current learner and, for teachers, an assigned subject. It supports history, scoped search, attachments, cancellation and explicit recovery. A change of selection invalidates pending responses. See [ADR 0047](../../../../docs/adr/0047-scoped-agent-questions.md).

## Exam report editing

On classified exam details, the [shared report reader](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#exam-report-reader) sits beside the original and correction tabs. 编辑分析 loads the current teacher draft. Insert a reference at the selection, enter Markdown and a reason, then 保存草稿. Ctrl+Enter also saves. A conflicting save keeps the local text and displays the latest stored body for comparison. Choose a base explicitly before saving again. 预览已保存草稿 rechecks the version and evidence. Only 发布给学生 submits a publication request. The standard annotated PDF remains in the original view.
