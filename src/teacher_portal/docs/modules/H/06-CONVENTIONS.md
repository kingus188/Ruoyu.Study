# Homework (Teacher Portal Frontend) — 约定与规范 (CONVENTIONS)

## 协议约束

复用教师站点现有约定（参 `src/teacher_portal/frontend/docs/frontend-spec.md`）：

- **技术栈**：Vue 3 + TypeScript + Vite，无 UI 库
- **HTTP 客户端**：原生 fetch（封装在 `useAuth.apiFetch`）
- **CSS**：纯手写，使用 `--color-*` 系列变量，禁止写死色值
- **模态模式**：`useModalManager` + `BaseDrawer`
- **响应式信封**：`{ success: true, data: ... }` / `{ success: false, errorCode, message }`（与 homework 服务一致）

## 命名约定

- **组件**：PascalCase（`CreateTaskModal.vue` / `TaskProgressModal.vue`）
- **composable**：camelCase + `use` 前缀（`useHomework.ts`）
- **类型接口**：PascalCase + `Request` / `Response` / `View` 后缀
- **事件**：camelCase（`@close` / `@created` / `@view-progress`）

## API 调用约定

```ts
// 标准调用模板
const response = await apiFetch('/api/homework/periodic', {
  method: 'POST',
  headers: { 'Content-Type': 'application/json' },
  body: JSON.stringify(payload)
})

if (!response.ok) {
  // 解析 envelope 拿到 errorCode / message
  const body = await response.json().catch(() => ({}))
  showToast(body.message || '操作失败')
  return
}

const envelope = await response.json()
if (!envelope.success) {
  showToast(errorCodeToChinese(enemyCode))
  return
}
return envelope.data
```

## 错误码 → 中文映射

| errorCode | 中文 |
|-----------|------|
| `HOMEWORK_STUDENT_IDS_REQUIRED` | 请选择学生 |
| `HOMEWORK_INVALID_SUBJECT` | 学科值无效（有效范围：0-9）|
| `HOMEWORK_IMAGE_OR_COMMENT_REQUIRED` | 作业图片和备注不能同时为空 |
| `HOMEWORK_INVALID_PERIOD_DAYS` | 天数必须 >= 1 |
| `HOMEWORK_INVALID_WINDOW_DAYS` | 窗口天数必须 >= 要求天数 |
| `HOMEWORK_NOT_PERIODIC` | 该操作仅适用于打卡任务 |
| `HOMEWORK_NOT_OWNER` | 非本人作业，无权操作 |
| `HOMEWORK_NOT_FOUND` | 作业不存在 |
| `HOMEWORK_VALIDATION_ERROR` | 参数校验失败 |

## 表单校验（前端第一道）

| 字段 | 规则 | 错误提示 |
|------|------|---------|
| studentIds | count >= 1 | 请选择学生 |
| subject | 已选（多学科时）| 请选择学科 |
| title | 非空 | 请输入作业标题 |
| period_days | >= 1（打卡）| 天数必须 >= 1 |
| window_days | >= period_days（打卡）| 窗口天数必须 >= 要求天数 |
| start_date | 有效日期（打卡）| 请选择开始日期 |

## 响应处理约定

- **成功**：关闭 modal，toast "已给 N 名学生创建任务"，展示 homework_id 列表
- **失败**：toast 显示 errorCode 对应中文，不关闭 modal（允许用户修改重试）
- **网络错误**：toast "网络异常，请稍后重试"

## 组件样式约定

- 表单字段用教师站点已有的 `.input-wrap` / `.select-wrap` / `.checkbox-wrap` 类（参 RecordList 科目筛选条）
- 按钮用 `.btn` / `.btn-primary` / `.btn-secondary` / `.btn-small`
- 标签页切换用 segmented（参照 `category-filter-bar` 模式）
- 空态用 `EmptyState`（icon: `inbox` / `search`）
- 加载态用 `SkeletonCard`（`:count="3"`）或 `v-loading`

## 数据流约定

```
RecordList.vue (tab = homework)
  └── <button @click="openCreateTask">新建任务</button>
       └── CreateTaskModal.vue (drawer)
            ├── 选学生 + 选学科 + 填参数
            ├── 调 useHomework.createNormalHomework / createPeriodicTask
            ├── 全部成功 → toast + emit('created') + 清空表单 + emit('close')
            └── 存在失败 → 展示结果面板（保留失败学生，可重试）

RecordList.vue (tab = homework)
  └── 点击打卡任务批次卡片 → handleViewProgress(homeworkId, title)
       └── TaskProgressModal.vue (drawer)
            └── 调 useHomework.getStudentsProgress(id)
```

## 文件结构

```
src/teacher_portal/frontend/src/
├── components/
│   ├── RecordList.vue                    # 改：加"新建任务"按钮 + 接 loadHomeworkRecords
│   ├── CreateTaskModal.vue               # 新建：任务创建 drawer
│   └── TaskProgressModal.vue             # 新建：进度查看 drawer
├── composables/
│   ├── useAuth.ts                        # 不动（复用 students + teacherSubjects + apiFetch）
│   ├── useModalManager.ts                # 不动
│   ├── useHomework.ts                    # 新建：homework 服务调用封装
│   └── useToast.ts                       # 不动（复用）
└── types/
    └── homework.ts                       # 新建：请求/响应/视图类型
```

## 红线

负面清单见 [04-TASKS.md §红线](./04-TASKS.md)。额外补充：

- ❌ 不动 homework 服务后端
- ❌ 不动 RecordCard / LoginDialog / StudentSelector 等共享组件
- ❌ 不动 `useAuth.ts` 现有逻辑（仅复用）
- ❌ 不用第三方 UI / 图标库
- ❌ 不修改 homework 服务 DTO / 错误码
- ❌ 不做移动端适配以外的布局改动
- ❌ 图片上传不在本次范围（学生端打卡后续迭代）
