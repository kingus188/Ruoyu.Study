# Homework (Teacher Portal Frontend) — 任务拆解 (TASKS)

## 范围

教师站点"作业本" tab 新增"新建任务"入口。教师可以：

1. 给学生（单选 / 多选）指派**通用作业（Normal）**：单次提交 + 可选截止日期
2. 给学生（单选 / 多选）指派**打卡任务（PeriodicCheckIn）**：N 天窗口内每日上传图片

前端直接调 homework 服务 HTTP API（`/api/homework` 系列），复用现有 `useAuth.apiFetch`。

## 必读（按顺序 Read）

### 设计文档（本模块）
- [01-FEATURE.md](./01-FEATURE.md) — 用户故事 / FR-01~FR-15 / AC-01~AC-10
- [02-SPEC.md](./02-SPEC.md) — HTTP 端点 + DTO + 错误码表
- [03-DESIGN.md](./03-DESIGN.md) — 模态流程 + 组件结构 + 状态机

### 后端合同（已实现）
- `src/services/ruoyu.homework/docs/modules/Homework/02-SPEC.md` — homework 服务 API 规格

### 现有代码（必读，保持一致性）
- `src/teacher_portal/frontend/docs/frontend-spec.md` — 技术栈、CSS 变量、共享组件列表
- `src/teacher_portal/frontend/src/components/RecordList.vue` — 含 `homework` 分类 (L203-207) + `loadHomeworkRecords` stub (L421-423)
- `src/teacher_portal/frontend/src/composables/useAuth.ts` — 提供 `students: SharedStudent[]`、`teacherSubjects: number[]`、`api_fetch`
- `src/teacher_portal/frontend/src/composables/useModalManager.ts` — 模态开闭
- `src/ruoyu.common/frontend/shared/composables/useStudentContext.ts` — `SharedStudent = { id, name, isDefault }`
- `@shared/components/data/BaseDrawer.vue` — 抽屉组件
- `@shared/components/common/EmptyState.vue` — 空态组件
- `@shared/components/common/SkeletonCard.vue` — 骨架屏

## 关键事实

### 数据契约

```ts
// useAuth.ts 提供
const students = ref<SharedStudent[]>([])     // SharedStudent = { id, string; name: string; isDefault?: boolean }
const teacherSubjects = ref<number[]>([])      // 教师任教学科 ID 列表（多学科才显示选择器）

// apiFetch 调用
const response = await apiFetch('/api/homework/periodic', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify({
    student_ids: ['uuid1', 'uuid2'],
    subject: 1,
    title: '10天单词挑战',
    period_mode: 'window_grace',
    period_days: 10,
    window_days: 12,
    start_date: '2026-07-15',
    scoring_model: 'completion_rate'
  })
})
```

### API 端点

| HTTP | 端点 | 用途 |
|------|------|------|
| POST | `/api/homework` | 创建通用作业（Normal）— body: `{ student_id, subject, title, deadline?, image_paths?, comments? }` |
| POST | `/api/homework/periodic` | 创建打卡任务（PeriodicCheckIn）— body: `{ student_ids[], subject, title, period_mode, period_days, window_days, start_date, scoring_model }` |
| GET | `/api/homework/{id}/students-progress` | 查看打卡任务全部学生进度 |

### 响应信封（已冻结，homework 服务全体一致）

```json
// 成功
{ "success": true, "data": { ... } }

// 失败
{ "success": false, "errorCode": "HOMEWORK_STUDENT_IDS_REQUIRED", "message": "..." }
```

### 错误码

| 场景 | errorCode |
|------|-----------|
| 未选学生 | `HOMEWORK_STUDENT_IDS_REQUIRED` |
| 学科越界 | `HOMEWORK_INVALID_SUBJECT` |
| image+备注同时为空 | `HOMEWORK_IMAGE_OR_COMMENT_REQUIRED` |
| period_days <= 0 | `HOMEWORK_INVALID_PERIOD_DAYS` |
| window_days < period_days | `HOMEWORK_INVALID_WINDOW_DAYS` |
| 作业类型不匹配 | `HOMEWORK_NOT_PERIODIC` |
| 非本人作业 | `HOMEWORK_NOT_OWNER` |
| 作业不存在 | `HOMEWORK_NOT_FOUND` |
| 其他参数错 | `HOMEWORK_VALIDATION_ERROR` |

### 作业模型已去掉 grade 列（教师前端不需要填年级）

字段清单：`student_id(s)` / `subject` / `title` / `deadline`（Normal 可选） / `period_mode` / `period_days` / `window_days` / `start_date` / `scoring_model`（打卡任务）。

## 红线（违反即 fail）

- ❌ 不动 homework 服务后端（已通过 review + UT）
- ❌ 不动其他 tab / 其他门户
- ❌ 不用 UI 库（纯手写 CSS，复用 CSS 变量）
- ❌ 不写死颜色（用 `--color-*` 变量）
- ❌ 不新建路由（modal/drawer 内完成）
- ❌ 不动 login flow
- ❌ 不做移动端适配以外的布局改动（保持响应式变量）
- ❌ 图片上传不在本次范围（学生端打卡提交后续迭代）
- ❌ 不动现有 gRPC 壳 `HomeworkServiceImpl.cs`

## 前置确认：Vite 代理路由

教师站点当前 vite proxy 配置 `/api → localhost:5004`（参 `vite.config.ts`）。

homework 服务 HTTP 端口 = 5009。确认 `/api/homework/*` 是否能正确路由到 5009。若 5004 是共享 BFF 已包含 `/api/homework` 代理，直接在 `apiFetch('/api/homework/...')` 调用即可；否则需在 vite.config.ts 追加 `/api/homework` → `localhost:5009` 代理规则。

## 任务拆解

### 阶段 1：API 通信层（最小，先跑通）

**T1.1** 新建 `src/teacher_portal/frontend/src/composables/useHomework.ts`

```ts
// 封装 homework 服务调用，返回统一信封解析
export function useHomework() {
  const { apiFetch } = useAuth()

  async function createNormalHomework(req: CreateNormalReq): Promise<HomeworkResult> { ... }
  async function createPeriodicTask(req: CreatePeriodicReq): Promise<HomeworkResult> { ... }
  async function getStudentsProgress(homeworkId: string): Promise<StudentProgressView[]> { ... }

  //  envelope 解析: response.success ? response.data : toast error
}
```

**T1.2** 验证 vite proxy 路由 `/api/homework/*` 能到 5009

### 阶段 2：UI 组件

**T2.1** 新建 `src/teacher_portal/frontend/src/components/CreateTaskModal.vue`（drawer，用 `BaseDrawer`）

结构（按 03-DESIGN §组件结构）：
- 顶部 segmented 控件切换任务类型（通用作业 / 打卡任务）
- 学生多选（用 `students` 列表，checkbox list，显示"已选 N 人"）
- 学科选择器（条件渲染：仅 `teacherSubjects.length > 1` 时显示）
- 通用作业字段：标题 + 截止日期`
- 打卡任务字段（条件渲染）：period_mode + period_days + window_days + start_date + scoring_model
- 提交按钮（loading，防重复）
- 结果面板（逐人展示 homework_id + 错误提示）

**T2.2** 新建 `src/teacher_portal/frontend/src/components/TaskProgressModal.vue`（drawer）

展示 `GET /api/homework/{id}/students-progress` 返回的全部学生进度表格：学生名 / 实际天数 / 完成率 / 总分 / 状态 / 最后提交日。

**T2.3** 改 `RecordList.vue`

- 在 homework tab 顶部 toolbar 区添加 primary button "新建任务"
- 点击打开 `CreateTaskModal`
- 替换 `loadHomeworkRecords` stub：调 `GET /api/homework/list?student_id=...&subject=...` 并渲染 RecordCard（占位，后续迭代补全列表项；当前阶段让 loadHomeworkRecords 调用成功不报错即可）

### 阶段 3：验证

**T3.1** `npm run build`（vue-tsc 类型检查 + vite 构建）通过

**T3.2** 手动验证（无 UT 框架，人工核对清单）：
- [ ] 教师点击"新建任务"弹出 drawer，默认通用作业表单
- [ ] 切到打卡任务 → 天数/窗口/日期/评分模式字段条件渲染
- [ ] 选 1 学生 + 填必填项 → 提交成功，返回 homework_id
- [ ] 选多个学生 + 填必填项 → 提交成功，返回多个 homework_id
- [ ] 未选学生 → 提交按钮禁用
- [ ] 多学科教师必须选学科；单学科教师自动填入
- [ ] window_days < period_days → 显示错误提示，不提交
- [ ] 提交失败时 toast 显示 HOMEWORK_* 错误码对应中文
- [ ] 创建打卡任务成功后，"查看进度"入口可用
- [ ] 进度页展示每个学生的完成率、总分、最后提交日

## 工作量估计

| 阶段 | 时间 |
|------|------|
| T1（API 层 + 路由验证） | 0.5 天 |
| T2.1 CreateTaskModal（核心表单） | 1.5 天 |
| T2.2 TaskProgressModal | 0.5 天 |
| T2.3 RecordList 集成 | 0.5 天 |
| T3 验证 | 0.5 天 |

总计约 3.5 天（单 dev）。

## 收尾自检

- [ ] 已 Read 所有必读文件
- [ ] 编译 0 error
- [ ] 已核对红线 9 项全部 pass
- [ ] 已复诵 API 调用路径（Vite proxy → homework 5009）
- [ ] 未触碰 homework 服务后端
- [ ] 无死代码 / 代码风格一致（CSS 变量 + 文件作用域命名空间 + Async 后缀）
