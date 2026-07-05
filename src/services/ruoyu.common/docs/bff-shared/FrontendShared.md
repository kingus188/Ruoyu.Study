# 前端共享组件

路径：`src/frontend/shared/`

引用方：user_portal、teacher_portal、assistant_portal（admin_portal 使用 Element Plus，不参与手写 CSS 共享）

## 共享组件清单

### common/（S 级，字节级相同，零风险抽取）

| 组件 | 路径 | 用途 |
|------|------|------|
| `CloseButton.vue` | `common/CloseButton.vue` | 通用关闭按钮（× 图标） |
| `ConfirmDialog.vue` | `common/ConfirmDialog.vue` | 通用确认对话框（含遮罩、标题、消息、确认/取消） |
| `ToastDisplay.vue` | `common/ToastDisplay.vue` | 通用 Toast 提示（自动消失） |
| `SkeletonCard.vue` | `common/SkeletonCard.vue` | 列表骨架屏（加载中占位） |
| `FloatingParticles.vue` | `common/FloatingParticles.vue` | 登录页背景粒子动画 |

### common/（A 级，props 化文案差异）

| 组件 | 路径 | props | 用途 |
|------|------|-------|------|
| `BrandHeader.vue` | `common/BrandHeader.vue` | `title?: string`（默认 `"若愚智库"`）、`subtitle?: string` | 顶部品牌头部；user 传 `title="若愚智库"`（或省略），teacher 传 `title="若愚智库 · 教师"`，assistant 传 `title="若愚智库 · 助教"` |
| `LoginDialog.vue` | `common/LoginDialog.vue` | `role?: 'student' \| 'teacher' \| 'assistant'`（默认 `'student'`） | 登录对话框；内部根据 role 计算文案映射表（标题/副标题/提示/按钮/页脚） |

#### LoginDialog 设计说明

- **BaseDrawer 依赖**：BaseDrawer 已抽取为 B 级共享组件（`@shared/components/data/BaseDrawer.vue`）。共享 LoginDialog 通过 `@shared/components/data/BaseDrawer.vue` 引用，不再依赖各 Portal 本地副本。
- **useAuth 差异**：三端 `useAuth()` 签名不同——仅 user_portal 返回 `pendingAction`（`Ref<PendingAction | null>`，`PendingAction = 'view-list' | 'upload' | null`）。共享组件仅在 `role === 'student'` 时读取 `pendingAction` 驱动动态副标题/提示文案；teacher/assistant 使用 roleConfig 静态文案。通过 `as unknown as` 安全访问可选属性，避免 teacher/assistant 构建时的 TS 类型错误。
- **fetch URL**：统一使用 `apiUrlFn('api/auth/send-sms-code')`（基于 `import.meta.env.BASE_URL` 拼接），兼容 user_portal（`BASE_URL = '/'`，结果同直连 `/api/...`）与 teacher/assistant（`BASE_URL = './'`）。
- **页脚差异**：student 显示"未注册手机号将自动创建账户 + 用户协议/隐私政策链接"；teacher/assistant 显示"X 师账号需由管理员开通权限 + 未注册手机号将自动创建账户"，通过 `v-if/v-else` 按 role 渲染。
- **CSS 合并**：`.context-tip` 统一使用 `var(--radius-sm)`（user_portal 原值）；`.login-footer-text a` 链接样式保留（仅 student 页脚含 `<a>`，对 teacher/assistant 无影响）。

### data/（B 级，功能开关 props）

> 三端实现调研结论：teacher_portal 与 assistant_portal 在所有 B 级组件上字节级相同；差异完全来自 user_portal 端的扩展功能。

| 组件 | 路径 | props/slots | 用途 | 抽取优先级 |
|------|------|-------------|------|-----------|
| `ImagePreview.vue` | `data/ImagePreview.vue` | `visible: boolean`、`imageUrls: string[]`、`thumbnailUrls?: string[]`、`initialIndex?: number`；emits `update:visible`、`update:index` | 图片预览（全屏）；`thumbnailUrls` 缺省时降级为单图模式，传入时启用缩略图渐进加载 | 高（可直接抽取） |
| `EmptyState.vue` | `data/EmptyState.vue` | `icon?: 'inbox' \| 'upload' \| 'search'`、`title: string`、`description?: string`、`actionText?: string`；emits `action` | 空状态占位；`actionText` 非空时显示按钮；`icon: 'upload'` 仅 user_portal 使用 | 高（可直接抽取） |
| `BaseDrawer.vue` | `data/BaseDrawer.vue` | `visible: boolean`、`maxWidth?: string`、`drawerClass?: string` + slots `#header` / `#default`；emits `close` | 抽屉容器；采用 teacher_portal/assistant_portal 版本（含 `immediate: true` watch + `onUnmounted` `closeModal` 健壮性补丁） | 高（可直接抽取） |
| `StudentSelector.vue` | — | 三端模板字节级相同，仅 1 处计算属性差异（user_portal 依赖 `defaultStudentId`，teacher/assistant 依赖 `selectedStudent.value?.isDefault`） | 学生选择器 | 中（需先抽 `useStudentContext` composable，与 C/D 级一并处理） |
| `RecordCard.vue` | — | user_portal 有 task 分支/processing 徽章/3 个 action 按钮；teacher/assistant 字节级相同但依赖 `useReanalyzePolling`；状态文案与 `RecordItem` 类型字段不同 | 错题/上传记录卡片 | 低（建议保留 Portal 本地，差异过大；如需收敛仅抽取 teacher/assistant 同版本） |

#### B 级第一批抽取范围

仅抽取三个高优先级组件（ImagePreview / EmptyState / BaseDrawer）：
- **基准版本**：ImagePreview 与 EmptyState 以 user_portal 为基准（功能最全，向后兼容）；BaseDrawer 以 teacher_portal/assistant_portal 为基准（更健壮，对 user_portal 形成隐含 bug 修复）。
- **降级策略**：ImagePreview 通过 `thumbnailUrls.length > 0` 自动分支；EmptyState 通过 `v-if="actionText"` 控制按钮渲染；BaseDrawer 无开关。
- **StudentSelector 推迟**：依赖 `useStudentContext` composable，与 C/D 级组件（ReviewDetail / AppendImages / UploadZone / RecordDetail / RecordList）一并处理。
- **RecordCard 不抽取**：业务逻辑差异显著（task 类型 vs reanalyze 徽章），强行抽取会引入 4-5 个 `showXxx` 开关与类型复杂度，收益有限。

## 引用方式

各 Portal 需配置两处 alias（vite 构建解析 + tsconfig 类型检查解析）：

1. **`vite.config.ts`** 配置 alias `@shared` → `../../frontend/shared`（从各 Portal 的 `frontend/` 目录上溯 2 级到 `src/`，再进入 `frontend/shared`，最终解析为 `src/frontend/shared`）。
2. **`tsconfig.app.json`** 的 `compilerOptions.paths` 同步配置 `@shared/*`，否则 `vue-tsc -b` 类型检查会报 `Cannot find module '@shared/...'`：

```jsonc
"paths": {
  "@/*": ["./src/*"],
  "@shared/*": ["../../frontend/shared/*"]
}
```

引用示例：

```ts
import CloseButton from '@shared/components/common/CloseButton.vue'
import BrandHeader from '@shared/components/common/BrandHeader.vue'
import LoginDialog from '@shared/components/common/LoginDialog.vue'
```

> 注：从各 Portal 的 `frontend/` 目录（即 `vite.config.ts` / `tsconfig.app.json` 所在目录）到 `src/frontend/shared` 的相对路径是 `../../frontend/shared`（不是 `../../../frontend/shared`，后者会错误地指向仓库根的 `frontend/shared`）。

### 跨目录 npm 包解析

共享目录 `src/frontend/shared/` 不在任何 Portal 的 `node_modules` 向上查找路径上。当某个共享组件直接 `import ... from 'vue'`（目前 `FloatingParticles.vue` 与 `LoginDialog.vue`）且被某 Portal 引用时，`vue-tsc` 会因找不到 `vue` 类型声明而报 `TS2307`。

三端均引用了从 `vue` 导入的共享组件（user_portal 引用 `FloatingParticles.vue` + `LoginDialog.vue`；teacher_portal / assistant_portal 引用 `LoginDialog.vue`），因此三端的 `tsconfig.app.json` 的 `paths` 中均需追加 `"vue": ["./node_modules/vue"]`，将 `vue` 显式映射到本地 `node_modules`。

- user_portal：已配置（`FloatingParticles.vue` 抽取时添加）。
- teacher_portal / assistant_portal：随 `LoginDialog.vue` 抽取新增配置。

## 抽取原则

1. **S 级（已完成）**：字节级相同组件已抽取至 `common/`，各 Portal 重复文件已删除，三端通过 `@shared` 别名引用，构建通过。
2. **A 级 props 化文案（已完成）**：将 Portal 特有文案（如"教师"/"助教"/"学生"）通过 props 注入。BrandHeader.vue 与 LoginDialog.vue 已抽取至 `common/`，三端重复文件已删除，三端引用 `@shared` 并传 `title` / `role` props，构建通过。
3. **B 级第一批（已完成）**：ImagePreview / EmptyState / BaseDrawer 三个高优先级组件已抽取至 `data/`，通过可选 prop（`thumbnailUrls`、`actionText`）和采用更健壮基准版本（BaseDrawer）控制差异。三端通过 `@shared/components/data/<Component>.vue` 引用，三端本地副本已删除，三端构建通过（user_portal / teacher_portal / assistant_portal）。
4. **B 级第二批（已完成，随 C/D 级第一批一并落地）**：StudentSelector 依赖 `useStudentContext` composable，已随 C/D 级第一批抽取至 `data/StudentSelector.vue`，三端本地副本已删除，三端构建通过。
5. **不抽取**：RecordCard 差异过大，保留 Portal 本地；仅 Portal 独有的组件（如 user_portal 的 `UploadSuccess.vue`）不抽取。

## useStudentContext 抽象（已完成）

### 三端 useAuth 现状

| Portal | 学生 ID 字段 | 来源 | defaultStudentId | selectStudent / setDefaultStudent |
|--------|------------|------|------------------|------------------------------------|
| user_portal | `selectedStudent.value?.id` | students 列表选中 | 真实派生（4 分支：empty/single/default/lastId） | 真实实现（写 localStorage + fetch） |
| teacher_portal | `selectedStudent.value?.id` | students 列表选中 | 同 user | 同 user |
| assistant_portal | `targetStudentId.value` | 用户手动输入 | 始终 null | 空实现（注释"以兼容组件引用"） |

> 注：assistant_portal 同时导出 `selectedStudent`（始终 null）、`students`（始终 []）、`defaultStudentId`（始终 null），用于兼容仍解构这些字段的组件（如 StudentSelector）。`targetStudentId` / `setTargetStudentId` 是 assistant 独有字段。

### useStudentContext 设计方案

**模式**：provide/inject（不用单例）
- 优势：可测试性（测试时 provide mock 实例）、类型安全（`InjectionKey<T>`）、符合 Vue 3 组合式 API 习惯、未来可扩展多实例
- 各 Portal 的 useAuth 内部 provide 一次适配后的 StudentContext，组件层 inject 使用

**路径**：`src/frontend/shared/composables/useStudentContext.ts`

**导出接口**：

```ts
import type { InjectionKey, Ref, ComputedRef } from 'vue'
import type { Student } from '@/types' // 各 Portal 本地类型

export interface StudentContext {
  // 统一学生 ID（user/teacher 取 selectedStudent.value?.id，assistant 取 targetStudentId.value）
  currentStudentId: ComputedRef<string | null>
  // 当前选中学生是否为 default（统一三端语义）
  currentStudentIsDefault: ComputedRef<boolean>
  // StudentSelector 需要的完整字段
  students: Ref<Student[]>
  selectedStudent: Ref<Student | null>
  defaultStudentId: Ref<string | null>
  showStudentSelector: Ref<boolean>
  closeStudentSelector: () => void
  selectStudent: (s: Student) => void
  setDefaultStudent: (id: string | null) => Promise<void>
}

export const STUDENT_CONTEXT_KEY: InjectionKey<StudentContext> = Symbol('StudentContext')

export function useStudentContext(): StudentContext {
  const ctx = inject(STUDENT_CONTEXT_KEY)
  if (!ctx) throw new Error('useStudentContext must be used within a component that provides StudentContext')
  return ctx
}
```

### 各 Portal 适配方式

在 `useAuth()` 函数末尾 provide：

```ts
// user_portal / teacher_portal
provide(STUDENT_CONTEXT_KEY, {
  currentStudentId: computed(() => selectedStudent.value?.id ?? null),
  currentStudentIsDefault: computed(() => !!selectedStudent.value?.isDefault),
  students,
  selectedStudent,
  defaultStudentId,
  showStudentSelector,
  closeStudentSelector,
  selectStudent,
  setDefaultStudent,
} satisfies StudentContext)

// assistant_portal
provide(STUDENT_CONTEXT_KEY, {
  currentStudentId: computed(() => targetStudentId.value),
  currentStudentIsDefault: computed(() => false), // assistant 无 default 概念
  students,                  // 始终 []
  selectedStudent,           // 始终 null
  defaultStudentId,          // 始终 null
  showStudentSelector,
  closeStudentSelector,
  selectStudent,             // 空实现
  setDefaultStudent,         // 空实现
} satisfies StudentContext)
```

### StudentSelector showSetDefaultAction 统一逻辑

抽取后统一为（合并三端判断）：

```ts
const showSetDefaultAction = computed(() => {
  if (!selectedId.value) return false
  return selectedId.value !== defaultStudentId.value
    || !selectedStudent.value?.isDefault
})
```

## C/D 级组件抽取方案

### 第一批（已完成）

**落地结果**：`useStudentContext.ts` composable + 4 个组件（StudentSelector / ReviewDetail / AppendImages / RecordDetail）已抽取至 `src/frontend/shared/`，三端 useAuth 已 provide StudentContext，9 个本地副本已删除（3 × StudentSelector + 2 × ReviewDetail + 2 × AppendImages + 2 × RecordDetail），三端构建通过（user_portal / teacher_portal / assistant_portal）。

- `useStudentContext.ts` 路径：`src/frontend/shared/composables/useStudentContext.ts`
- 4 个组件路径：`src/frontend/shared/components/data/{StudentSelector,ReviewDetail,AppendImages,RecordDetail}.vue`
- user_portal RecordDetail.vue 主逻辑未抽取（业务差异过大），仅 AppendImages 引用路径改为 `@shared/components/data/AppendImages.vue`
- 三端 useAuth 通过 `as unknown as Ref<SharedStudent[]>` 类型断言桥接 Portal 本地 Student 类型与共享最小接口 SharedStudent（id/name/isDefault?）

| 组件 | 抽取范围 | 共享路径 | 差异处理 |
|------|---------|---------|---------|
| `StudentSelector.vue` | 三端合并为 1 | `data/StudentSelector.vue` | 仅 1 处 `showSetDefaultAction` 计算属性差异，统一为合并判断 |
| `ReviewDetail.vue` | teacher + assistant 合并为 1（user 无此组件） | `data/ReviewDetail.vue` | 仅 2 处 useAuth 解构差异，用 `useStudentContext().currentStudentId` 替换 |
| `AppendImages.vue` | user + assistant 合并为 1（teacher 无此组件） | `data/AppendImages.vue` | 仅 4 处 useAuth 解构差异，用 `useStudentContext().currentStudentId` 替换 |
| `RecordDetail.vue`（teacher/assistant 版本） | teacher + assistant 合并为 1（user 版本保留本地） | `data/RecordDetail.vue` | 仅 2 处 useAuth 解构差异，用 `useStudentContext().currentStudentId` 替换；保留 `useReanalyzePolling` 依赖（各 Portal 本地 composable，不抽取） |

### 第二批（中等 ROI、需谨慎，本次推进）

| 组件 | 抽取范围 | 差异处理 |
|------|---------|---------|
| `UploadZone.vue` | user + assistant 合并为 1（teacher 无此组件） | 引入 props `studentSelectionMode: 'selector' \| 'manual-input'`：selector 模式（user）保留 `need-select-student` emit + selectedStudent watch + `showLogin('upload')`；manual-input 模式（assistant）渲染 `.upload-zone-prompt` 提示，无 watch，studentId 取 `useStudentContext().currentStudentId` |

#### UploadZone 抽取细节

**模板差异**：
- manual-input 模式：顶部渲染 `<div v-if="studentSelectionMode === 'manual-input' && !currentStudentId" class="upload-zone-prompt">请先在上方输入学生 ID</div>`
- selector 模式：无此提示

**emits 差异**：
- selector 模式：`upload-success`、`need-select-student`、`view-record-list`
- manual-input 模式：`upload-success`、`view-record-list`（不 emit `need-select-student`）

**useAuth 解构差异**：
- selector 模式：`isLoggedIn, showLoginDialog, showLogin, apiFetch`（移除 students/selectedStudent/pendingAction，改用 useStudentContext）
- manual-input 模式：`isLoggedIn, showLoginDialog, showLogin, apiFetch`（移除 targetStudentId，改用 useStudentContext）

**handleFiles 逻辑差异**：
- selector 模式：检查 `students.value.length > 1 && !currentStudentId` 时 emit `need-select-student` 并暂存 pendingFiles
- manual-input 模式：直接 `processFiles(files)`

**selectedStudent watch**：仅 selector 模式保留（监听 currentStudentId 变化触发 pendingFiles 处理）

**showLogin 调用**：
- selector 模式：`showLogin('upload')`（user_portal 原 PendingAction）
- manual-input 模式：`showLogin()`（无参）

**studentId 来源**：统一用 `useStudentContext().currentStudentId`（替代 `selectedStudent.value?.id` 和 `targetStudentId.value`）

**CSS 合并**：以 assistant_portal 为基准（含 `.upload-zone-prompt` 相关样式），user_portal 缺失的样式自然不影响（v-if 不渲染时 CSS 不生效）

### 不抽取清单（差异过大或业务逻辑分化）

| 组件 | 理由 |
|------|------|
| `RecordDetail.vue`（user_portal 版本） | 业务逻辑与 teacher/assistant 完全不同：支持 task/mistake/homework/upload 多类型，含 PDF iframe、删除按钮、追加图片、作业评分、老师评语等；props/emits 不兼容（user 7 个 emit，teacher 3 个），无法用 props 控制 |
| `RecordList.vue` | 三端 tabs 不同（4/3/5）、内嵌组件差异大、useAuth 解构差异大（5/8/10 个字段）、学生科目筛选来源不同；强行抽取会引入 5+ props 和 3+ slots，违背"组件职责单一"原则 |
| `RecordCard.vue` | 前次调研已确认差异过大（user 有 task 分支/processing 徽章/3 个 action 按钮；teacher/assistant 依赖 useReanalyzePolling；状态文案与 RecordItem 类型字段不同） |
| `UploadRecordDetail.vue` | assistant 独有，无需抽取 |
| `UploadSuccess.vue` | user + assistant 本地，仅 Portal 独有逻辑 |
| `PreviewGrid.vue` | user + assistant 本地，仅 Portal 独有逻辑 |

### 风险点

1. **user_portal 单一学生场景的 defaultStudentId 语义**：原 user 在 `students.length === 1` 时自动设 default；assistant 始终 null。`StudentSelector` 的 `showSetDefaultAction` 需统一为"当前选中 ≠ default OR 当前选中非 isDefault"。
2. **assistant_portal 的 selectStudent/setDefaultStudent 空实现**：assistant 端不调用 `openStudentSelector`，StudentSelector 在 assistant 实际是 dead code（`showStudentSelector` 始终 false）。抽取后需保证空实现不触发副作用。
3. **三端 useAuth 单例 + provide 初始化时机**：useAuth 是模块级单例，第一次 `useAuth()` 调用发生在 App.vue 根 setup。provide 必须在最早调用 useAuth 的根组件中触发。
4. **teacher/assistant 的 RecordDetail.vue 合并**：两版本字节级相同，仅 2 处 useAuth 解构差异。但 `useReanalyzePolling` composable 三端都有，未抽取到 shared，未来可一并抽取。
5. **UploadZone 的差异处理**：`need-select-student` 事件 + `pendingAction` 字段是 user_portal 独有功能（多学生时触发外部学生选择器）。需通过 props 控制，并保留两条模板分支。
6. **无 UT 兜底**：三端前端均无 vitest 配置，抽取后只能靠 `tests/integration/e2e/` E2E 测试 + 手动回归验证。建议先补关键路径 UT（至少覆盖 StudentSelector 的 `showSetDefaultAction` 三端语义）再抽取。
7. **`Student` 类型在三端字段不同**：user_portal 有 `taskType`/`returnReason`/`homeworkInfo`；teacher_portal/assistant_portal 有 `subjectName`。共享组件中应仅使用学生 ID 字段（`id`、`isDefault`、`name`），不依赖其他字段。
