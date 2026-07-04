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
| `BrandHeader.vue` | `common/BrandHeader.vue` | `title: string`（默认"若愚智库"）、`subtitle?: string` | 顶部品牌头部；teacher 传 `· 教师`，assistant 传 `· 助教` |
| `LoginDialog.vue` | `common/LoginDialog.vue` | `role: 'student' \| 'teacher' \| 'assistant'` | 登录对话框；内部根据 role 计算文案映射表 |

### data/（B 级，功能开关 props）

| 组件 | 路径 | props/slots | 用途 |
|------|------|-------------|------|
| `ImagePreview.vue` | `data/ImagePreview.vue` | `imageUrls: string[]`、`thumbnailUrls?: string[]`、`initialIndex?: number` | 图片预览（全屏）；`thumbnailUrls` 缺省时降级为单图模式 |
| `EmptyState.vue` | `data/EmptyState.vue` | `title: string`、`description?: string`、`illustration?: 'default' \| 'empty-list' \| 'error'` + slot `#action` | 空状态占位 |
| `StudentSelector.vue` | `data/StudentSelector.vue` | `mode: 'select' \| 'input'` | 学生选择器；user/teacher 用 select，assistant 用 input（targetStudentId） |
| `BaseDrawer.vue` | `data/BaseDrawer.vue` | `visible: boolean`、`maxWidth?: string`、`drawerClass?: string` + slots `#header` / `#default` | 抽屉容器 |
| `RecordCard.vue` | `data/RecordCard.vue` | `record: Record`、`showTaskBadge?: boolean`、`showUploadStatus?: boolean` | 错题/上传记录卡片 |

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
```

> 注：从各 Portal 的 `frontend/` 目录（即 `vite.config.ts` / `tsconfig.app.json` 所在目录）到 `src/frontend/shared` 的相对路径是 `../../frontend/shared`（不是 `../../../frontend/shared`，后者会错误地指向仓库根的 `frontend/shared`）。

### 跨目录 npm 包解析（user_portal 特例）

共享目录 `src/frontend/shared/` 不在任何 Portal 的 `node_modules` 向上查找路径上。当某个共享组件直接 `import ... from 'vue'`（目前仅 `FloatingParticles.vue`）且被某 Portal 引用时，`vue-tsc` 会因找不到 `vue` 类型声明而报 `TS2307`。

- user_portal 引用了 `FloatingParticles.vue`，需在其 `tsconfig.app.json` 的 `paths` 中追加 `"vue": ["./node_modules/vue"]`，将 `vue` 显式映射到本地 `node_modules`。
- teacher_portal / assistant_portal 当前未引用 `FloatingParticles.vue`，无需此映射。若未来引用，同样需追加。

## 抽取原则

1. **S 级（已完成）**：字节级相同组件已抽取至 `common/`，各 Portal 重复文件已删除，三端通过 `@shared` 别名引用，构建通过。
2. **A 级 props 化文案**：将 Portal 特有文案（如"教师"/"助教"/"学生"）通过 props 注入。
3. **B 级功能开关**：通过 `showXxx?: boolean` props 控制功能分支。
4. **保留 Portal 特有组件**：仅 Portal 独有的组件（如 user_portal 的 `UploadSuccess.vue`）不抽取。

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
