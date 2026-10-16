# Teacher Portal 前端 Spec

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
├── App.vue                          # 主应用，Tab 布局（待审核 / 查看）
├── main.ts                          # 入口
├── components/                      # Portal 独有组件（共享组件见下方引用）
│   ├── RecordCard.vue               # 错题记录卡片（teacher_portal 独有：依赖 useReanalyzePolling）
│   └── RecordList.vue               # 错题本列表（含分类 Tab，teacher_portal 独有逻辑）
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

> 完整清单与抽取历史见 [`src/ruoyu.common/docs/bff-shared/FrontendShared.md`](../../../ruoyu.common/docs/bff-shared/FrontendShared.md)

| 类别 | 组件 / 文件 | 引用路径 |
|------|------------|---------|
| common 组件 | `BrandHeader.vue` | `@shared/components/common/BrandHeader.vue`（传 `title="若愚智库 · 教师"`） |
| common 组件 | `LoginDialog.vue` | `@shared/components/common/LoginDialog.vue`（传 `role="teacher"`） |
| common 组件 | `ConfirmDialog.vue` / `CloseButton.vue` / `ToastDisplay.vue` / `SkeletonCard.vue` / `FloatingParticles.vue` | `@shared/components/common/*` |
| data 组件 | `BaseDrawer.vue` | `@shared/components/data/BaseDrawer.vue` |
| data 组件 | `ImagePreview.vue` | `@shared/components/data/ImagePreview.vue` |
| data 组件 | `StudentSelector.vue` | `@shared/components/data/StudentSelector.vue` |
| data 组件 | `EmptyState.vue` | `@shared/components/data/EmptyState.vue` |
| data 组件 | `ReviewDetail.vue` | `@shared/components/data/ReviewDetail.vue`（教师审核详情） |
| data 组件 | `RecordDetail.vue` | `@shared/components/data/RecordDetail.vue`（错题详情，teacher + assistant 共用版本） |
| composable | `useStudentContext.ts` | `@shared/composables/useStudentContext`（由 useAuth provide） |
| composable | `useToast.ts` / `useLazyImage.ts` | `@shared/composables/*`（三端字节级一致已合并） |
| utils | `url.ts` | `@shared/utils/url`（`apiUrl` / `resolveImageUrl`） |
| utils | `record.ts` | `@shared/utils/record`（`getSubjectClass` / `formatTime` / `formatDateTime`） |

---

## 页面布局

### BrandHeader

**设计**：与 `user_portal/frontend/src/components/BrandHeader.vue` 结构完全一致（同样的 `.brand-header` / `.brand-name` / `.brand-title` / `.brand-subtitle` 样式 + 完全相同的 H1 + 副标题布局），仅 H1 文字在 4 字品牌名后追加 `· 教师` 角色标识。

```
┌──────────────────────────────────────┐
│         若愚智库 · 教师               │  ← H1 文字（与 user_portal 同字体/字号/字距）
│         RuoYu ZhiKu                  │  ← 副标题（与 user_portal 完全相同）
└──────────────────────────────────────┘
```

- H1 文字：`若愚智库 · 教师`（中点 `·` 起到 tab 文本式分隔作用）
- 副标题：`RuoYu ZhiKu`（与 user_portal 一致）
- 字体、字号、字距、颜色等所有样式**与 user_portal 完全对齐**，不引入自定义样式
- 视口 ≥ 768px 时 H1 字号 18px；否则 16px（继承 user_portal 响应式规则）

**实现位置**：`src/components/BrandHeader.vue`（CSS 与 `user_portal/frontend/src/components/BrandHeader.vue` 对齐）

### 整体结构（Tab 布局）

```
┌──────────────────────────────────────────────────────────┐
│  BrandHeader（Logo + 标题）                               │
│  TopBar（学生名称 + 退出登录按钮）                         │
│  PageTabs（待审核 / 查看）                                │
├──────────────────────────────────────────────────────────┤
│                                                          │
│  Tab 1: 待审核                                            │
│  └── RecordList（待审核错题列表）                         │
│      ├── 科目筛选标签                                     │
│      ├── RecordCard 列表（点击进入详情）                   │
│      └── 分页                                             │
│                                                          │
│  Tab 2: 查看                                              │
│  └── RecordList（错题本 / 作业本）                        │
│      ├── 分类 Tab（错题本 / 作业本）                      │
│      ├── 科目筛选标签（教师科目）                         │
│      ├── RecordCard 列表                                  │
│      └── 分页                                             │
│                                                          │
│  全局覆盖层：                                             │
│  ├── LoginDialog（BaseDrawer）                            │
│  ├── StudentSelector（BaseDrawer）                        │
│  ├── ReviewDetail（BaseDrawer，单条审核）                  │
│  ├── ToastDisplay                                         │
│  └── ImagePreview（图片预览）                             │
└──────────────────────────────────────────────────────────┘
```

### 未登录状态

```
┌──────────────────────────────────────────────────────────┐
│  BrandHeader                                             │
├──────────────────────────────────────────────────────────┤
│                                                          │
│  登录提示卡片                                             │
│  ┌────────────────────────────────────────┐              │
│  │  图标                                   │              │
│  │  教师登录                               │              │
│  │  登录后访问教师专属功能                  │              │
│  │  [登录] 按钮                            │              │
│  └────────────────────────────────────────┘              │
│                                                          │
└──────────────────────────────────────────────────────────┘
```

---

## 功能模块详细说明

### 1. 认证与登录

| 功能 | 说明 |
|------|------|
| 账号密码登录 | 每次打开默认；使用 SignaCore 账号与密码 |
| 手机号登录 | 切换后输入手机号与验证码 |
| SSO 登录 | 从 User Portal 跳转，POST refreshToken 到 `/api/auth/sso` |
| Session 恢复 | 页面加载时从 localStorage 恢复 token 和用户数据 |
| Token 过期检测 | 解码 JWT 检查 exp |
| 教师身份验证 | 登录后验证 `isTeacher` 字段 |

共享 [LoginDialog](../../../ruoyu.common/docs/bff-shared/FrontendShared.md) 负责方式切换、当前表单校验与敏感值生命周期。两种方式只分流本门户认证请求，完整成功后复用原唯一 Token/用户/学生/科目初始化；关闭或卸载取消在途认证，迟到结果不保存状态。学生端走根路径，教职端沿用相对路径，支持子目录部署。账户凭据由 SignaCore 配置。

本功能隔离回归：仓库根执行 `node --test tests/frontend/portal-login.test.cjs`（先在学生端运行 `npm ci`）；三端各自执行 `npm run build`。浏览器受控验收入口见[测试说明](../../../../tests/frontend/README.md)。

**登录后分类跳转**：
- 未登录时点击任意功能按钮（待审核/错题本/作业本），`activeCategory` 立即切换到对应分类，然后弹出登录窗口。
- 登录成功后 `isLoggedIn` watcher 自动触发 `loadRecords()`，加载对应用户点击的分类数据。

### 2. Tab 布局

| Tab | 说明 |
|-----|------|
| 待审核 | 显示待审核错题列表，点击进入单条审核详情 |
| 查看 | 显示 RecordList，浏览学生错题本和作业本 |

### 3. 单条错题审核（核心流程）

| 功能 | 说明 |
|------|------|
| 待审核列表 | 展示待审核的错题条目（含科目、年级、缩略图、根因摘要） |
| 点击进入详情 | 点击 RecordCard 打开 ReviewDetail 抽屉 |
| 查看完整图片 | 详情页显示大图，支持缩放/拖拽/多图切换 |
| 查看根因分析 | 显示 AI 生成的错误根因（纯文本），教师可编辑 |
| 编辑学科/年级 | 详情页可修改学科和年级 |
| 确认错题 | 点击"确认"按钮，调用 `POST /api/mistake/review-item` |
| 退回错题 | 点击"退回"按钮，弹出退回原因模态框，填写后调用 `POST /api/mistake/review-item`（status=3，含 returnReason） |
| 科目筛选 | 按教师负责的科目筛选待审核错题 |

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
| 分类 Tab | 错题本 / 作业本 |
| 科目筛选 | 按教师负责的科目筛选 |
| 错题列表 | 使用 RecordCard 展示错题记录，学科以不同颜色区分 |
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
- 待审核记录统一显示"待处理"蓝色标签，学科按学科类型着色：数学(蓝)、语文(黄)、英语(绿)、物理(橙)、化学(紫)、生物(绿)、历史(红)、地理(蓝)、政治(紫)，未知学科使用默认灰色
- 年级标签始终使用默认灰色样式

### 4.1 作业本任务卡片

- 通用作业与打卡任务使用相同的标题字号、字重和位置，标题下方再展示各自的状态或周期信息。
- 学科标签必须显示枚举名称，不直接显示 `subject` 数字值。
- 仅当列表项返回 `thumbnailImagePath` 时显示左侧首图缩略图；没有学生上传图片时卡片内容占满整行，不渲染空白图片框。
- 点击作业缩略图与点击卡片行为一致：通用作业进入批阅详情，打卡任务进入进度详情，背单词进入计划详情。

### 4.2 通用作业详情

- 详情抽屉一次只展示当前选中的一张中等压缩图片（`size=medium`），多图提交通过图片上的前后按钮或底部缩略图条切换，不平铺所有图片。
- 详情图片本身是进入批阅模式的唯一图片入口，不为每张图片重复显示“在线批改”按钮；批阅模式再读取原图。
- 从详情页当前选中的图片进入批阅时，批阅编辑器必须定位到同一图片；编辑器内切换图片时同步详情页的当前索引。

### 4.3 背单词任务（IKKT4Z）

作业本显示绑定当前学生的背单词概览摘要卡入口，错题本不显示。详情以单元名称和本地开始日期显示，调整为主按钮，结束为次按钮，撤销为危险按钮。编辑单元卡片标记选择顺序，支持清空学整本书、所选范围约数总词数、每日数量加减与快捷值；新建任务也按学习安排分区。

**创建（CreateTaskModal「背单词」类型）**

- 任务类型切换增加「背单词」；学科固定为英语（3），不显示学科选择器；教师无英语学科授权时显示提示并禁用提交。
- 参数：词书（必选，`GET /api/admin/vocabulary/catalog/books`）、单元（可选多选，选书后加载，不选 = 整本书）、每日新词数量（1–200）。
- 已有计划规则（IKLY0R）：学生已有进行中计划时教师不能再指派，只能在背单词概览中调整。切到背单词、学生列表变化或重新打开弹窗时读取列表中每名学生的计划状态（`fetchStudentPlan`，最多 4 个并发，代次 + AbortController 丢弃迟到结果；离开背单词、关闭或卸载即取消并清空）。有进行中计划的学生显示“已有计划”且不能选中，学生列表下方（参数之前）提示“可在背单词概览中直接调整”；已选中的这类学生自动取消选择并提示一次；读取失败的学生显示“计划状态未获取”，仍可选，以 BFF 结果为准。
- 提交 `POST /api/admin/vocabulary/assign`，逐学生显示结果：已新建计划 / 已有计划，未指派 / 已指派（作业已存在）/ 失败原因。全部是“已有计划”时面板以提示样式显示“已有计划，未指派”，不关闭弹窗。
- 失败重试沿用同一 `operationId`（BFF 续做本教师中断的指派、Homework 按 operationId 重放）；教师修改参数后前端自动更换 operationId。

**列表卡片（RecordCard）**

- VocabularyPlan 作业行带 `planId`；RecordList 加载后按 planId 批量查询计划参数（`POST /api/admin/vocabulary/plans/batch-get`）就地写入卡片。
- 卡片显示「背单词」标签、范围（整本书/N 个单元）、每日词数/总词数、计划状态与控制方；学习进度、打卡率及跨计划已学词数读取[计划统计能力](../../docs/modules/Vocabulary/TeacherVocabularyPlanStatistics.md)，不存在/失败明确提示与重试，不填零或夹到100%。
- 点击卡片打开 `VocabPlanDetailModal.vue`：查看计划概览、修改参数（version 透传，409 提示刷新并重取）、结束计划、撤销指派（删除作业行并释放控制权，二次确认）。
- 详情按控制方显示操作，从作业卡片或概览进入一致：教师控制的计划可修改、结束、撤销指派；学生控制的计划可“调整计划”和结束，并说明“这是学生自己建的计划，调整后仍由学生管理，学生也可以再改”，不显示撤销指派。传入 `startEditing` 时（概览入口）计划加载后直接进入编辑。

**composable**：`src/composables/useVocabulary.ts`（计划查询、词库、指派、修改、结束、撤销与 VOCAB_* 错误码中文映射；指派状态 `created | hasActivePlan | alreadyAssigned | failed`）。

### 4.4 学生背单词概览

词汇量与到期复习用大数字，四阶段用按数量比例的分段条与图例；口径收进“数据说明”。计划显示目录书名、按计划顺序的单元名、本地日期与快照时间，目录失败保留已有名称并注明编号回退，可独立重试。

- RecordList 作业本的“背单词概览”摘要卡打开面板，无新路由；沿用当前学生。无英语权限/未选学生显示提示并不读取。
- 显示系统内词汇量、New/Learning/Familiar/Mastered、全部到期卡、当前 Active 参数与控制方；最近 Completed/Ended 复用现有计划端点。无计划/无卡明确显示，不造进度或打卡率零值。
- 有进行中计划时显示“调整计划”，RecordList 打开 `VocabPlanDetailModal` 并直接进入编辑，保存后刷新概览；没有计划时显示“去新建任务”，打开 `CreateTaskModal` 并切到背单词（IKLY0R）。
- New 仅当前范围，其他阶段全历史；四阶段相加不代表计划总词数。概览与最近计划独立错误/重试，同学生503保留快照并标“未刷新”，403/404清空。
- 切学生/退出/失去英语授权/关闭/卸载取消清空并拒绝迟到响应。`VocabularyOverview.vue`、`useVocabularyOverview.ts` 使用原 apiFetch 与 Teacher tokens，支持 `/teacher/` 部署前缀。
- 权限、字段与统计口径见[教师概览能力](../../docs/modules/Vocabulary/TeacherVocabularyOverview.md)。

### 4.5 学生易错词

卡片默认展示词义、理由标签和英译中、中译英和“填字母”三行正确率条（含可访问标签）。“详细记录”保留遗忘、覆盖和最近作答，页级“判定依据与数据覆盖”保留窗口、阈值和全局历史；全局历史不足仍直接提示。

背单词概览中的独立易错词区域显示分页、服务端理由/阈值、三种题型的真实作答与nullable比例（无作答显示“暂无作答”且不绘制比例）、全局/卡级覆盖及不足；空页保留全局提示，未知不置零。独立错误重试，同学生失败保留原页并标未刷新；切学生回第1页，退出/关闭/卸载取消并拒绝迟到。完整合同见[教师易错词能力](../../docs/modules/Vocabulary/TeacherVocabularyErrorProne.md)。

### 4.6 计划进度与打卡统计

作业本当前页按planId一次批量stats，详情与概览当前计划区独立读取相同统计。RecordList从Homework外层到计划参数/stats全链signal与请求代次保护；切学生/退出关闭旧词汇详情且清空，迟到不回写；pending/mistake/homework注销不发无token请求、不产生未处理错误，未知失败明确重试。修改/结束/撤销/指派后刷新卡片与打开的概览，普通/周期详情保留。完整HTTP权限、两阶段归属及页面合同见[计划统计能力](../../docs/modules/Vocabulary/TeacherVocabularyPlanStatistics.md)。

### 5. 学生选择器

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
| `/api/admin/vocabulary/students/{id}/overview` | GET | 学生词汇量、记忆阶段、全部到期与当前计划概览 |
| `/api/admin/vocabulary/students/{id}/plan` | GET | 查询单个学生当前计划（创建弹窗“已有计划”标记） |
| `/api/admin/vocabulary/plans/stats?studentId=…` | POST | 选中学生的批量计划进度/打卡统计（先完整计划归属校验） |
| `/api/admin/vocabulary/plans/batch-get` | POST | 按 planId 批量查询计划参数（卡片显示） |
| `/api/admin/vocabulary/plans/{id}` | PUT | 修改/调整计划参数（version 透传；含学生自建计划，控制方不变） |
| `/api/admin/vocabulary/plans/{id}/end` | POST | 结束计划 |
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
- 共享组件（见 `FrontendShared.md` 清单，含 `BrandHeader`/`BaseDrawer`/`CloseButton`/`ConfirmDialog`/`ImagePreview`/`LoginDialog`/`StudentSelector`/`ToastDisplay`/`ReviewDetail`/`RecordDetail`/`EmptyState`/`SkeletonCard` 等）在三端门户中保持结构、间距、动画一致，仅色板取值不同。`RecordCard`/`RecordList` 因业务差异过大保留 Portal 本地。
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

顶栏“退出”前仅在 `isLoggedIn && userInfo?.authMethod === 'Password'` 时显示“修改密码”（区分大小写）；手机隐藏文字时保留 `aria-label`。恢复后的 `/me` 更新入口资格。三端共用 [ChangePasswordDialog](../../../ruoyu.common/docs/bff-shared/FrontendShared.md)，调用本站 `apiFetch` 与既有 token/路径前缀，成功后只清除本站登录状态并打开登录框。

当前、新、确认密码只在交互内存中；原样提交当前/新密码，确认不出站，不复制密码策略作阻断。空项/不一致本地提示；请求期间禁止重复提交和关闭（包括移动拖拽）。已知业务失败清空三项后可重新填写；401 沿用本站处理；未知结果提示可能已生效。退出、token/账户/资格变化及卸载取消请求并清空，迟到结果不能影响新会话。完整交互和安全结果识别见共享组件说明，后端权限与结果合同见 [PortalAuthBff](../../../ruoyu.common/docs/bff-shared/PortalAuthBff.md#self-service-password-change)。

回归：仓库根 `node --test tests/frontend/portal-change-password.test.cjs` 与既有登录专项；本端 `npm ci && npm run build`。手机/桌面受控验证见[测试入口](../../../../tests/frontend/README.md)。后端先部署；真实 SignaCore 改密及跨设备会话撤销仍需部署验收，其他站点本地 token 不在本站退出范围。
