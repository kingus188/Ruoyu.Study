# Teacher Portal 前端 Spec

历史识题版本展示版本变更记录（操作者、原因、模型、请求编号、时间），不读取已退役的题目快照或裁图。历史状态不可修改、审核或确认；返回当前版本后读取当前题目与审核状态。口径见共享 [版本变更记录](../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md#version-change-records)。本文既有“历史图片”验收描述由此规则取代。

Confirmed mistake cards open the record drawer by click, Enter or Space. The thumbnail opens the image preview directly. From 768px the content-sized drawer places the image on the left and the cause and tags on the right. On narrower screens the image comes first. The shared photo gallery keeps thumbnails, arrows and the page count below the preview. The preview frame is sized by the layout. Each image fits in full, so switching between landscape and portrait keeps the controls and record details in place.

## Independent Emenda review

See the [shared question-editing and confirmation capabilities](../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md#per-question-review-capabilities) for manual crop, AI proposals, per-item image supplements, and unavailable-service behavior.

Saving a crop, an AI-assisted edit, or a manually added missing question returns to its card in the same upload. Each pending card has one confirmation button. Any authorized learner, teacher or assistant can complete that transition. See the shared contract for subject access, caller revisions and optional regional AI analysis.

The existing Review page retains the original cross-student Mistake queue and adds a separate shared `EmendaWorkspace` for the selected linked student. This is an additive data source, not a replacement queue/archive or a navigation change. The component discovers the Portal's Emenda options; disabled capability hides the entire section. Its `reviewer` mode uses the existing `apiFetch` with relative `api/emenda/*` paths, so `/teacher/` is applied exactly once by the Portal fetcher. Upstream hosts, API keys and object paths are never browser configuration.

The BFF filters questions and historical snapshots by authorized subject and linked student. The workspace displays ordered authenticated crops, printed question numbers as safe text (including duplicates and HTML-looking labels), result evidence, versioned history, and separately fetched current item status/root cause/practices. Current-version confirmation is an explicit per-question write; refresh the item after success. Do not return the whole upload. History remains read-only.

Review controls exist only for a pending item in the current positive version. Writes carry the displayed `expectedVersion`; upstream serializes its check with content revisions and returns a conflict rather than approving unseen content. Confirmation is terminal until an explicit content revision returns the item to pending. Per-question read sequences invalidate pre-write item/history refreshes so late responses cannot overwrite the saved state or current root-cause draft.

Session/account/token/student changes and unmount cancel requests and polling, invalidate late fetch/JSON/blob/finally completions, clear forms and revoke object URLs. Closing details independently cancels its reads/writes and releases images. Selected queued/running jobs poll read-only at four-second intervals for at most 30 reads; pagination stops at page 100. No failed write is automatically replayed. Existing queue counts remain independent.

Behavioral tests, multi-Portal loopback fixture commands, prerequisites and evidence limitations are specified in the [student frontend Emenda section](../../../user_portal/frontend/docs/frontend-spec.md#independent-emenda-workspace). Build this Portal before opening the fixture's `/teacher/` route; check desktop and 375px layouts, student switching during delayed requests, per-question confirmation, history images and disabled options. Browser fixture data is synthetic and cannot establish deployed subject authorization or real extraction accuracy.


Daily learning dates use the server Beijing calendar ([ADR-0025](../../../../docs/adr/0025-server-learning-calendar.md)). Shared `ListeningCalendar` shows month totals/check-ins and separate effective passes on date selection; student entry is 日常 → 听课文, teacher entry is a student's detail drawer on the 日常 → 听课文 class roster. Earlier dates have no statistics. Device clock/timezone does not select the learning day.

## Continuous daily vocabulary (current)

[ADR-0024](../../../../docs/adr/0024-vocabulary-continuous-daily-routine.md) supersedes earlier vocabulary plan lifecycle and Homework-card descriptions in this spec. Vocabulary is available through Daily (student) and Daily (teacher); both homework query screens exclude all historical vocabulary rows through server counts/pagination. Settings need at least one book ([ADR-0026](../../../../docs/adr/0026-vocabulary-plan-requires-book.md)) plus an even daily total split equally between learning and assigned review; there is no review-only option, and an empty catalog shows that no plan can be set yet. The long-term routine has no end action; historic learning/check-ins remain visible. Empty scope hides scope-progress percentages. Teacher creation starts from the Daily class roster (the row's “管理” button), never the homework type selector.

Retired plan cards and VocabularyPlan homework rendering/enrichment are removed. Current settings use active only; cached clients temporarily receive latestFinished: null and explicit 409/410 rejection routes. Historical check-in/archive readers and migrations remain.

## Student reminders (催一下)

`NudgeButton.vue` (a `chip` on roster rows and cards, a `task` button in drawers) and the single
`NudgeSheet.vue` mounted in `App.vue` share `composables/useNudge.ts`. Texts come from
`utils/nudge.ts`; environment detection, copying and app jumps from `@shared/utils/shareText` and
`@shared/utils/shareActions`; links from `@shared/utils/studentLink`. A normal homework card is a
`.homework-card-shell` holding the card button and, as a sibling, its 催一下 chip, because a button cannot
contain another button. Behavior: [Student reminders](../../docs/modules/StudentNudge.md).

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
├── App.vue                          # 主应用：PortalShell + 双语眉题 + 五个一级页
├── main.ts                          # 入口
├── components/                      # Portal 独有组件（共享组件见下方引用）
│   ├── RecordCard.vue               # 错题本卡片（teacher_portal 独有：依赖 useReanalyzePolling）
│   ├── HomeworkCard.vue             # 作业页任务卡片（通用作业、打卡任务）
│   ├── ReviewQueueCard.vue          # 待审核队列卡片（学生、学科、年级、AI 错因、“审核”入口）
│   └── RecordList.vue               # 审核/错题/作业/日常页共用列表（嵌入时隐藏内部分类条，teacher_portal 独有逻辑）
├── composables/
│   ├── useAuth.ts                   # 认证与用户状态（provide StudentContext）
│   ├── useEnumOptions.ts            # 枚举选项加载
│   ├── useModalManager.ts           # 模态层管理
│   └── useReanalyzePolling.ts       # AI 重新分析 Job 轮询
├── styles/
│   └── global.css                   # 全局样式（CSS 自定义属性）
└── types/
    └── index.ts                     # 类型定义
```

### @shared 引用（共享组件，路径 `src/ruoyu.common/frontend/shared/`）

> 2026-10 起 App 使用共享 `PortalShell`；`BrandHeader` / `FloatingParticles` 仍保留在共享库但不再由 App 引入。
>
> 完整清单与抽取历史见 [`src/ruoyu.common/docs/bff-shared/FrontendShared.md`](../../../ruoyu.common/docs/bff-shared/FrontendShared.md)

| 类别 | 组件 / 文件 | 引用路径 |
|------|------------|---------|
| 设计系统 | `styles/ink-paper.css` | `@shared/styles/ink-paper.css`（在 `main.ts` 中先于本地 `global.css` 引入） |
| layout | `PortalShell.vue` / `ProfilePanel.vue` / `LoginLanding.vue` | `@shared/components/layout/*` |
| common 组件 | `LoginDialog.vue` | `@shared/components/common/LoginDialog.vue`（传 `role="teacher"`） |
| common 组件 | `ConfirmDialog.vue` / `CloseButton.vue` / `ToastDisplay.vue` / `SkeletonCard.vue` | `@shared/components/common/*` |
| data 组件 | `BaseDrawer.vue` | `@shared/components/data/BaseDrawer.vue` |
| data 组件 | `ImagePreview.vue` | `@shared/components/data/ImagePreview.vue` |
| data 组件 | `HomeworkAnnotationThumbnail.vue` | `@shared/components/data/HomeworkAnnotationThumbnail.vue`（批注渲染规则在 `@shared/utils/homeworkAnnotation`，与学生端共用） |
| data 组件 | `StudentSelector.vue` | `@shared/components/data/StudentSelector.vue` |
| data 组件 | `EmptyState.vue` | `@shared/components/data/EmptyState.vue` |
| data 组件 | `ReviewDetail.vue` | `@shared/components/data/ReviewDetail.vue`（教师审核详情） |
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
├─ 未登录：LoginLanding（纸面欢迎页） + LoginDialog
└─ 已登录
   ├─ 顶栏：学生切换（日常页不显示）/ 无外框的当前站点与账号菜单（按权限显示切站目标）
   ├─ 审核：双语眉题 + RecordList(category="pending", embedded)
   ├─ 错题：双语眉题 + RecordList(category="mistake", embedded)
   ├─ 作业：双语眉题 + RecordList(category="homework", embedded)
   ├─ 日常 → DailyBoard (vocabulary and listening rosters, inline check-in calendars, student plan and learning-status drawers)
   └─ 我的：双语眉题 + ProfilePanel（关联学生、改密、退出）
```

`RecordList` 仍是唯一的错题/作业数据入口，原有分页、详情、创建任务和打卡进度均保留；审核、错题页按学科筛选，作业页按状态筛选。`embedded` 隐藏内部一级分类条并适配 `.ip-page`。背单词概览（`VocabularyOverview`）目前不在任何页面挂载。日常页由 `DailyBoard` 呈现全部管辖学生，规则与接口见 [教师日常：全班看板](../../docs/modules/DailyRoster.md)。桌面 ≥1024px 使用左侧 rail，移动端使用底部五项导航。

各一级页仅保留带短横线的中英文眉题，省略重复的大标题、介绍说明与页头旁注。作业页保留眉题右侧的“新建任务”，沿用原有创建入口。

### 账号菜单

顶栏头像与侧栏账号打开共享账号菜单。当前站点始终显示；本站 `/me` 新鲜确认当前账号的有效学生关联后展示学生端。个人中心进入“我的”，退出沿用本站处理。桌面弹出、手机底部展开，完整权限/取消/焦点与验证合同见 [共享账号菜单](../../../ruoyu.common/docs/bff-shared/FrontendShared.md#账号菜单与站点权限)。未登录时不显示账号菜单。

### 未登录状态

未登录时 `PortalShell` 隐藏左侧 rail 与底部导航，只显示精简顶栏和 `LoginLanding` 纸面欢迎页（小标 `TEACHER PORTAL · 纸间`、标题、说明与登录按钮）。点击登录按钮打开共享 `LoginDialog`（`role="teacher"`）；不再有 BrandHeader 和独立登录提示卡片。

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
- 登录成功后进入默认一级页“审核”，嵌入的 `RecordList(category="pending")` 挂载并加载待审核数据；退出登录回到 `LoginLanding`，再次登录仍从“审核”开始。

### 2. 一级页布局

| 一级页 | 说明 |
|-------|------|
| 审核 | 待审核队列，跨学生、按授权科目筛选，点击进入逐条审核 |
| 错题 | 保留“错题归档 MISTAKES”眉题；当前学生的已确认错题与 AI 重新分析 |
| 作业 | 当前学生的普通作业与周期性打卡任务，按状态分组；“新建任务”在双语眉题右侧（手机与桌面均显示），调用 `RecordList` 暴露的 `openCreateTask()` |
| 日常 | Filter the attention-ranked vocabulary and listening rosters for all managed students. Tap a seven-day check-in to expand the calendar beneath the card or table row. 管理 opens the selected student’s 学习计划, with scope and notebook actions together. Listening rows open the listening calendar. The Daily header omits the student switcher. |
| 我的 | 教师账号、关联学生、改密与退出 |

**导航角标**：“审核”显示待审核总数（跨学生、跨授权学科）；“作业”显示当前学生待批阅的普通作业数（`statusCounts[2]`，打卡批次无状态不计入）。角标随已有的列表往返合并刷新：审核队列响应的 `allSubjectsTotal` 与作业任务列表响应的 `statusCounts` 直接发布对应角标，登录、切换学生或完成批阅后随列表重载免费更新，不再单独发起 `pending-items?page=1&pageSize=1` 或 `status=2&page=1&size=1` 计数请求；仅当对应页面未挂载（如在其他一级页切换学生）时，`useNavBadges` 才为未挂载页面的角标补一次计数查询。切到对应一级页时挂载的列表会加载并顺带刷新角标；新一轮刷新取消旧请求；读取失败或为 0 时不显示角标，列表响应缺失计数时角标保持原值。

### 2.1 作业批改入口（2026-10 UI 调整）

作业详情弹窗底部固定「完成批阅 / 更新批阅」，正文滚动时仍可见；不再提供独立的「在线批改」按钮——有管理权（`canManage`）且存在提交图片时，点击任一提交缩略图即进入该图片的 `HomeworkAnnotationEditor`（缩略图为原生按钮，aria-label 为“在线批改第 N 张”）。进入 `HomeworkAnnotationEditor` 后，如果原图读取失败，编辑器保留在页面上并展示「原图加载失败」重试/关闭状态，不再静默自动关闭。

编辑器内每个批改动作（新增、移动、缩放、删除、撤销）完成后立即自动保存批注；顶栏以只读状态显示「自动保存 / 保存中 / 已自动保存 / 未保存」，没有保存按钮，切换图片或关闭编辑器也不再弹出未保存确认（仅在自动保存失败后的切换/关闭前重试一次保存，成功才继续）。

批注的批次/图形 ID 统一由 `newAnnotationId()` 生成；非 HTTPS/localhost 等没有 `crypto.randomUUID` 的测试环境会回退到 `crypto.getRandomValues`（再回退到时间随机数），避免进入批改界面时在 setup 阶段抛错。

### 3. 单条错题审核（核心流程）

| 功能 | 说明 |
|------|------|
| 队列汇总 | 列表上方的深色汇总条显示全部待审核条数（跨学生、跨授权科目，不受当前学科筛选影响）与“逐条确认，不批量处理”说明；条数未知时显示“—” |
| 待审核列表 | `ReviewQueueCard`：缩略图（右下角图片张数）；首行学生头像与姓名、学科、年级、时间（今天/昨天 HH:mm，更早只显示日期）；其下“AI”标记加根因摘要（2 行截断），没有摘要时显示“逐条核对原图与 AI 错因”；底部“逐条审核”与“审核 ›”，AI 重新分析进行中或失败时底部左侧改为对应状态 |
| 点击进入详情 | 点击卡片打开 ReviewDetail 弹窗（点击缩略图只预览图片） |
| 查看完整图片 | 详情页显示大图，支持缩放/拖拽/多图切换 |
| 查看根因分析 | 显示 AI 生成的错误根因（纯文本），教师可编辑 |
| 编辑学科/年级 | 详情页可修改学科和年级 |
| 确认错题 | 点击"确认"按钮，调用 `POST /api/mistake/review-item` |
| 退回错题 | 点击"退回"按钮，弹出退回原因模态框，填写后调用 `POST /api/mistake/review-item`（status=3，含 returnReason） |
| 科目筛选 | 按教师负责的科目筛选待审核错题；多科目教师的“全部”和每个科目后显示待审核条数。条数直接使用列表响应中的 `allSubjectsTotal` 与 `subjectCounts`，只涵盖教师授权学科；不再为每个学科另发计数请求；计数缺失时只隐藏数字，不影响列表 |

**审核详情页布局（ReviewDetail）**：
```
┌─────────────────────────────────────────────────────────┐
│  [关闭按钮]                                              │
│                                                          │
│  ┌──────────────────────────────────────────────────┐   │
│  │  [大图区域]                                        │   │
│  │  ← 上一张 / 下一张 →                               │   │
│  │  [缩略图条]                                        │   │
│  └──────────────────────────────────────────────────┘   │
│                                                          │
│  学科: [▼ 语文 ▼]    年级: [▼ 七年级 ▼]                │
│                                                          │
│  ┌──────────────────────────────────────────────────┐   │
│  │  错误根因（AI 分析）                               │   │
│  │  ┌────────────────────────────────────────────┐  │   │
│  │  │  [可编辑文本框]                              │  │   │
│  │  │  概念混淆：混淆了通分和约分规则...            │  │   │
│  │  └────────────────────────────────────────────┘  │   │
│  └──────────────────────────────────────────────────┘   │
│                                                          │
│  ┌──────────────┐  ┌──────────────┐                     │
│  │  [退回]       │  │  [确认]       │                     │
│  └──────────────┘  └──────────────┘                     │
└─────────────────────────────────────────────────────────┘
```

### 4. 错题本

| 功能 | 说明 |
|------|------|
| 一级页 | “错题”“作业”分别是 PortalShell 一级页；嵌入的 RecordList 不显示内部分类条 |
| 科目筛选 | 按教师负责的科目筛选，保留“全部”；多科目教师的“全部”和每个科目后显示当前学生的错题数，用 `mistake/list?page=1&pageSize=1&studentId=`（分别不带和带 `subject`）的 `total` 读取，与列表并行请求；读取失败只隐藏数字 |
| 学科小标题 | 列表上方显示当前筛选的学科名（未选学科时为“全部学科”）与“共 N 道 · 学生姓名”；不显示“共 N 条记录”统计行 |
| 错题列表 | 使用紧凑的 RecordCard 展示错题记录（与学生端已确认错题一致），学科以不同颜色区分 |
| 只读说明 | 列表下方提示错题本为已确认错题、教师不能在此删除，可在详情中“AI 重新分析根因”且不改变审核状态 |
| 图片预览 | 点击卡片图片弹出 ImagePreview |
| 分页 | 数字页码导航 |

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
- 待审核记录改用 `ReviewQueueCard`（见“3. 单条错题审核”），不再显示重复的“待审核”状态标签和“共 N 条记录”统计行；AI 重新分析完成后就地更新摘要；学科按学科类型着色：数学(蓝)、语文(黄)、英语(绿)、物理(橙)、化学(紫)、生物(绿)、历史(红)、地理(蓝)、政治(紫)，未知学科使用默认灰色
- 年级标签始终使用默认灰色样式

### 4.1 作业本任务卡片

作业页不再显示学科筛选和“共 N 条记录”统计行，请求作业列表时不带学科参数（审核、错题页选中的学科不影响作业页）。

| 功能 | 说明 |
|------|------|
| 状态筛选 | “全部 / 待批阅 / 进行中 / 已批阅”，数量按当前已加载的一页统计；切换学生或退出后回到“全部” |
| 分组 | 待批阅：已提交的通用作业（status=2）；进行中：待学生提交的通用作业（status=1）、打卡任务；已批阅：已批阅的通用作业（status=3）。组标题带细分隔线和条数，桌面两列、手机一列 |
| Card | `HomeworkCard` matches the student cards: a status color strip, subject/status labels and the latest assignment date (`assignedAt ?? createdAt`). |
| 通用作业 | 截止时间（“今天 / 明天 / 昨天 / M月D日 HH:mm”，无截止为“不限截止”）与批阅方式；待学生提交且已过截止时显示“已过截止”；已批阅显示分数（正确率为“N%”，分数制为“N / 满分”，仅评语不显示分数）与批阅日期；底部“已提交 N 张图片 · 有学生备注 / 尚未提交”与“去批阅 / 查看批阅 / 查看详情” |
| Check-in task | Latest assignment date in the header, start date on a separate line, student count and daily frequency, the current student's completion ratio and progress bar, duration and calendar/progress actions. |
| 后台补充 | 列表不含提交图片、分数和逐人打卡进度：列表返回后，对已提交 / 已批阅的通用作业逐条读取 `GET /api/homework/{id}`，对打卡任务读取当前学生的 `students-progress`。请求随列表的取消信号与请求代次失效，切换学生、退出、换页或刷新后迟到的结果不回写；失败只让该卡片少显示这些信息 |

- 学科标签必须显示枚举名称，不直接显示 `subject` 数字值。
- 点击卡片：通用作业进入批阅详情，打卡任务进入进度详情。

### 4.1.1 Homework assignment form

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
`homework-form-drawer`. Both use a 620px desktop drawer, a full-width mobile sheet,
fixed title/context and footer actions, and a separately scrolling form body.
The title is followed by the deadline or check-in window, then instructions,
images and links. Creation keeps grading options below the content. Fields use
associated labels, visible keyboard focus and 16px mobile input text. Check-in
dates stack on very narrow screens; controls must not overflow at 320px width.
Editing uses `HomeworkContextTags` beneath its heading to identify the student,
subject, submission status and grading scheme. Normal badges use compact labels
such as `100 分制`, `正确率` and `仅评语`; check-in editing shows `打卡任务`
without a grading badge. Unknown student names are omitted. These tags describe
the loaded assignment and do not add student or grading selection controls.
Daily vocabulary drawers keep their own layout.

The creation grading selector is a native radio group with arrow-key navigation.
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
never shifts the action area. Close controls remain in the fixed header with 40px
desktop and 44px mobile targets.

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

- Normal detail uses a single-column drawer (760px maximum on desktop, full-width on mobile). The title leads into compact student/subject/status/grading tags, followed by a deadline only when present, requirements, attachments, student submission and review. It has no separate metadata grid or repeated grading explanation. Labels wrap at narrow widths and long names/titles cannot create horizontal overflow.
- Submission content preserves both current and legacy comments and image annotations. A valid submission timestamp appears beside the submission heading only after submission; missing/invalid dates and zero-image counts are omitted. Image counts appear once beside the submitted thumbnails. A pending task shows its status tag without an empty submission/review section. Empty review comments/results have no placeholder text; a genuine score of zero remains visible.
- 有管理权（`canManage`）时点缩略图进入该图片的在线批改；没有管理权时点缩略图用 `ImagePreview` 查看原图。批阅编辑器定位到所点的图片，编辑器内切换图片时同步当前索引。
- Fixed review actions remain permission-driven. Pending tasks and read-only viewers have no review submit button; missing review permission is still explained. Annotation saving is automatic after each grading action and remains independent of submitting the review, with one short inline hint when submission images exist.

### 4.3 日常背单词设置

The Daily roster opens a drawer titled with the selected student’s name. 学习计划 contains the scope summary and notebook. 学习情况 opens learning history. The scope editor uses `VocabScopeEditor` and the shared `VocabularyScopeBooks` for ordered book and unit selection. It loads the current scope when editing. Adjusting a book reveals its ordered units. Adding or replacing a book opens the searchable, filterable catalog. Each book must be selected and changed units loaded before saving with the current plan version. A separate 每日学习量 control shows the daily total and saves half that value as the per-group count with the current version. 撤销指派 requires confirmation and returns control to the student. See [teacher vocabulary plans](../../docs/modules/Vocabulary/TeacherVocabularyPlans.md).

### 4.4 学生背单词概览

已移除：日常学生抽屉不再提供学习概览，概览组件、`useVocabularyOverview`/`useVocabularyPlanStats`/`useVocabularyPlanCatalog` 与 BFF 的概览、单学生计划统计接口均已删除。已掌握、待复习、易错词数与范围进度显示在[全班看板](../../docs/modules/DailyRoster.md)的名单上，打卡月历在名单卡片内展开。

The three learning numbers on a roster card open the drawer's 学习情况 tab (`VocabularyLearningStatus`) at that list. It has three pinned sub-tabs: 已掌握 and 待复习 use `VocabularyWordList` with `useVocabularyWords` (search, rows that expand to per-meaning facts, 30 rows per 加载更多), and 易错词 uses `VocabularyErrorProne` with the drawer's student. Phone-first rules (44px targets, 16px search text, no horizontal scroll) and the contract are in [teacher word lists](../../docs/modules/Vocabulary/TeacherVocabularyWords.md).

### 4.5 学生易错词

紧凑卡片默认展示单词与词义、“错 N / M”与错误率、英译中、中译英和“填字母”三行短正确率条（含百分比和可访问标签）与理由标签。“详细记录”保留各题型作答/错误次数、遗忘、覆盖和最近作答，页级“判定依据与数据覆盖”保留窗口、阈值和全局历史；全局历史不足仍直接提示。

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
| 设为默认 | 可将选中学生设为默认 |
| 影响范围 | 切换学生后刷新列表 |

---

## API 调用汇总

| API | 方法 | 说明 |
|-----|------|------|
| 登录与发送验证码 | — | 合同见[后端认证能力](../../docs/modules/Auth/Login.md) |
| `/api/auth/sso` | POST | SSO 登录（接收 refreshToken） |
| `/api/auth/me` | GET | 获取当前用户信息 |
| `/api/mistake/pending-items` | GET | 获取待审核错题条目列表 |
| `/api/mistake/review-item` | POST | 单条审核（确认/退回，含 root_cause；退回时必填 returnReason） |
| `/api/mistake/{id}/reanalyze` | POST | AI 重新分析根因（body: teacherDescription，query: studentId） |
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
- 所有 `border-radius` 必须使用 `--radius-sm` / `--radius-md` / `--radius-lg` / `--radius-xl` / `--radius-full` 变量，禁止在业务组件中直接写死 `8px` / `12px` / `16px` / `20px`；组件级非标准圆角（如 `6px` / `10px` / `14px` / `50%` 等）可保留。
- 所有 `transition`、`animation` 的缓动函数必须使用上述 CSS 变量（如 `var(--ease-out-quart)`），禁止写死 `cubic-bezier(...)`。
- 组件局部阴影优先复用 `--shadow-rest` / `--shadow-hover` / `--shadow-active` / `--shadow-elevated`；若需品牌色投影，使用 `color-mix(in srgb, var(--color-brand) N%, transparent)` 或对应文本色的 `color-mix`，保持透明度与另一端一致。

---

## 设计规范

- **配色**：Slate 色系（`#1e293b` 主色），CSS 自定义属性
- **布局**：Tab 基础布局，移动端优先
- **抽屉**：BaseDrawer 通用组件，支持拖拽关闭、模态层管理
- **图片预览**：ImagePreview 组件，支持缩放/拖拽/多图切换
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
- 学科药丸（`.subject-pill`）和状态标签（`.status-tag`）保持现有对比度，作为卡片主信息层级

### EmptyState 组件

空状态组件，用于列表无数据时展示引导信息。

**Props**：

| Prop | 类型 | 说明 |
|------|------|------|
| `icon` | `string` | 可选，SVG 图标类型（`inbox` / `search`），默认 `inbox` |
| `title` | `string` | 标题文本 |
| `description` | `string` | 可选，描述文本 |

**样式规范**：
- 容器居中，padding `64px 20px`
- 图标圆形背景 80x80，使用 `--color-surface-subtle`
- SVG 图标 40x40，使用 `--color-border-hover`
- 标题 15px，`--color-text-tertiary`，font-weight 500
- 描述 13px，`--color-text-muted`

### RecordDetail 组件

错题详情抽屉，展示错题图片、根因分析、学科/年级标签，并支持 AI 重新分析根因。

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
| ``reanalyzed`` | payload: { itemId: string; newRootCause: string } | AI 重新分析成功后，传递新根因给父组件就地更新 |

**AI 重新分析根因流程**：

1. 教师点击"AI 重新分析根因"按钮，弹出确认模态框
2. 可选输入补充描述，点击"开始分析"
3. 前端调用 POST /api/mistake/{id}/reanalyze，后端返回 202 + jobId
4. 模态框立即关闭，卡片角标显示"AI 重新分析中"
5. 前端每 5s 轮询 GET /api/mistake/reanalyze/jobs?ids=...
6. Job 完成时，通过 onJobDone 回调 emit ``reanalyzed`` 事件通知父组件就地更新
7. **不**触发整个列表重新加载（避免列表顺序跳动和加载闪烁）

> **实现约束**：子组件不得直接修改 prop（Vue 反模式），必须通过事件通知父组件更新。`RecordDetail` 通过 `useReanalyzePolling` 跟踪异步 Job 状态，完成后 emit ``reanalyzed``；`RecordList.handleReanalyzed` 仅更新 `recordList`、`selectedRecord`、`detailData` 中对应项，并将该项移至列表顶部。
> **2026-06-26 bug fix**：`applyToItem` 必须同时设置 `rootCause` 和 `description`，因为 `RecordCard` 展示的是 `description` 字段。Job 完成后不改变列表项顺序，仅就地更新数据字段。

### SkeletonCard 组件

记录卡片骨架屏，用于列表加载时提供视觉占位。

**Props**：

| Prop | 类型 | 说明 |
|------|------|------|
| `count` | `number` | 可选，骨架卡片数量，默认 3 |

**样式规范**：
- 与 RecordCard 相同的外部尺寸和布局（flex row，gap 14px，padding 14px）
- 左侧占位块 96x96，圆角 14px
- 右侧三行占位条：标题行 60% 宽、标签行 40% 宽、描述行两行 100%/80% 宽
- 占位色使用 `--color-surface-subtle`
- shimmer 动画：`background: linear-gradient(90deg, var(--color-surface-subtle) 25%, var(--color-border-subtle) 50%, var(--color-surface-subtle) 75%)`，`background-size: 200% 100%`，动画 1.5s 无限循环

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

### 2026-06-27 待审核列表卡片 AI 分析角标

- `RecordCard` 的 reanalyze-badge 角标不再限定 `record.type === 'mistake'`，待审核条目（`type === 'pending'`）同样显示
- 角标状态来自 `useReanalyzePolling.getStatusForItem(record.id)`，与卡片类型无关（单例按 item ID 查询）
- 显示规则：`pending`/`running` → "AI 分析中" + spinner（蓝色）；`failed` → "AI 重新分析失败"（红色）；`done` 或无 Job → 不显示
- 样式与错题本卡片完全一致（共用同一 `.reanalyze-badge` CSS）
- 待审核列表 `RecordList.onMounted` 调用 `loadActiveOnMount()` 恢复活跃 Job，刷新页面后角标可恢复

## 自助修改密码

“我的”页仅在 `isLoggedIn && userInfo?.authMethod === 'Password'` 时显示“修改密码”（区分大小写），并保留 `aria-label`。恢复后的 `/me` 更新入口资格。两端共用 [ChangePasswordDialog](../../../ruoyu.common/docs/bff-shared/FrontendShared.md)，调用本站 `apiFetch` 与既有 token/路径前缀，成功后只清除本站登录状态并打开登录框。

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
