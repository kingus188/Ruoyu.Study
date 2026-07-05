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
4. **B 级第二批（推迟到 C/D 级前置）**：StudentSelector 依赖 `useStudentContext` composable，与 C/D 级组件一并处理。
5. **不抽取**：RecordCard 差异过大，保留 Portal 本地；仅 Portal 独有的组件（如 user_portal 的 `UploadSuccess.vue`）不抽取。

## useStudentContext 抽象（C/D 级前置）

当前 `useAuth()` 在三端签名不同：
- user_portal / teacher_portal：`{ selectedStudent: Ref<Student \| null>, students: Ref<Student[]> }`
- assistant_portal：`{ targetStudentId: Ref<string \| null> }`

C/D 级组件（ReviewDetail / AppendImages / UploadZone / RecordDetail / RecordList）抽取前，需先在 `src/frontend/shared/composables/useStudentContext.ts` 抽象：

```ts
interface StudentContext {
  currentStudentId: ComputedRef<string | null>
}
```

各 Portal 的 `useAuth` 内部适配为 `currentStudentId`，组件内统一用 `currentStudentId.value`。
