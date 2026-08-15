# Homework (Teacher Portal) — 功能概述 (FEATURE)

## 功能概述

教师通过"作业本" tab 给管辖学生指派作业任务。支持两种任务类型：

1. **通用作业（Normal）**：学生上传图片 + 备注一次性提交，可选截止日期，教师可后续评审。
2. **周期性打卡（PeriodicCheckIn）**：学生在 N 天窗口内每日上传图片，系统按完成率+日均评分，教师可按日评审。

## 背景

作业本 tab（tab value = `homework`）提供统一任务列表和"新建任务"入口，串联任务创建 → 学生端查看/提交 → 教师端评审的完整链路。

## 用户故事

### 教师侧

- **作为教师**：我在作业本 tab 看到"新建任务"按钮，点开后可以选择任务类型（通用作业 / 打卡任务）。
- **作为教师**：我选了我的学生（支持多选，也支持单次选一个），填学科（只有多学科教师需要选）、标题、截止日期；日期选择只精确到天，通用作业自动以所选日期当天结束时作为截止时间。
- **作为教师**：提交后，我逐人收到创建结果反馈（成功则显示 homework_id，失败显示错误原因）。
- **作为教师**：我可以在打卡任务提交后，通过"进度"入口查看每个学生的日历进度。
- **作为教师**：我可以在进度表格里点某个学生，看到他的打卡日历，并点开某天查看他当天上传的打卡照片（只读，与学生端看到的是同一批图片）。
- **作为教师**：我在列表中看到通用作业和打卡任务一致的标题样式与学科名称；任务已有学生上传图片时显示首张缩略图，无图时不保留空白图片框，点击缩略图仍进入对应任务详情。

## 功能需求

### FR-01：新建任务入口

- 在 `RecordList.vue` 的 `homework` tab 显示一个 primary button "新建任务"（homework tab 顶部 toolbar 区）。
- 当前 homework tab 是空态（`loadHomeworkRecords` 是 stub），点"新建任务"弹出 modal/drawer 创建任务。

### FR-02：任务类型选择

- 创建任务 modal 顶部有任务类型切换：**通用作业** / **打卡任务**。
- 默认选中"通用作业"；选中"打卡任务"后，条件渲染打卡专属字段（period_days / window_days / start_date / scoring_model）。

### FR-03：学生选择

- 列出教师管辖学生（来自 `useAuth.students`），支持单选 & 多选。
- 未选学生时"提交"按钮禁用；选中后显示已选人数。
- 学生列表为空时提示"暂无可指派的学生"。

### FR-04：学科选择

- 仅当教师任教学科数 > 1 时展示学科选择器（`useAuth.teacherSubjects`）。
- 单学科教师自动填入该学科 ID，不展示选择器。
- 未选学科时"提交"按钮禁用。

### FR-05：通用作业参数

- 标题（必填），截止日期（可选，date picker）；前端提交时把所选日期规范化为浏览器本地时区当天 `23:59:59.999`，用户不选择具体时间。

### FR-06：打卡任务参数

- period_mode 选择器（consecutive_days / window_grace，默认 `window_grace`）。
- period_days 数字输入（>= 1）。
- window_days 数字输入（>= period_days）。
- start_date 日期选择器。
- scoring_model 选择器（completion_rate / daily_avg / manual，默认 `completion_rate`）。
- 校验：window_days < period_days 时显示错误提示，不提交。

### FR-07：提交 + 结果反馈

- 点击"创建"按钮。
- 构建请求 body 并 POST 到 `/api/homework` 或 `/api/homework/periodic`。
- 提交进行中按钮禁用，且不接受重复提交，避免同一份表单生成重复任务。
- 全部成功：toast "已给 N 名学生创建任务"，清空表单并关闭弹窗，列表刷新。
- 部分成功：保留弹窗与结果面板，逐人展示成功的 homework_id 与失败原因；已成功的学生从选中列表移除，重试只针对失败的学生。
- 失败：显示错误码对应的中文提示（HOMEWORK_* 系列），弹窗保持打开可重试。

### FR-08：进度查看（打卡任务）

- 打卡任务进度入口在"作业本"列表：点击打卡任务批次卡片打开进度。
- 调 `GET /api/homework/{id}/students-progress` 展示每个学生的完成率、总分、最后提交日。

## 验收条件

| AC | 描述 |
|----|------|
| AC-01 | 教师点击"新建任务"弹出 modal，默认显示通用作业表单 |
| AC-02 | 切换到"打卡任务"后，天数/窗口/日期/评分模式字段条件渲染 |
| AC-03 | 教师选 1 个学生 + 填必填项 → 提交成功，返回 homework_id |
| AC-04 | 教师选多个学生 + 填必填项 → 提交成功，返回多个 homework_id |
| AC-05 | 未选学生 → 提交按钮禁用 |
| AC-06 | 多学科教师必须选学科；单学科教师自动填入 |
| AC-07 | window_days < period_days → 显示错误提示，不提交 |
| AC-08 | 提交失败时 toast 显示 HOMEWORK_* 错误码对应中文 |
| AC-09 | 打卡任务创建成功后，在"作业本"列表点击该批次卡片可打开进度 |
| AC-10 | 进度页展示每个学生的完成率、总分、最后提交日 |
| AC-11 | 创建全部成功后弹窗自动关闭并清空表单，不会因连续点击生成重复任务 |

## 非功能需求

| NFR | 说明 |
|-----|------|
| NFR-01 | 复用现有 `useAuth.apiFetch`，不新增 HTTP 客户端 |
| NFR-02 | 复用 `useModalManager` 模式管理 modal 开闭 |
| NFR-03 | 学科/学生数据来自 `useAuth` composable，不重复请求 |
| NFR-04 | 提交按钮 loading 态（防重复提交）|
| NFR-05 | 错误提示用现有 toast/message 模式（参考 RecordList 现有错误处理）|
| NFR-06 | 创建 Drawer 使用稳定的响应式宽高；切换任务类型时外框尺寸不跳动，内容超出时仅内部滚动 |

## 接口清单

| 组件 | 修改 |
|------|------|
| `RecordList.vue` | 在 homework tab 加"新建任务"按钮 + 调 `loadHomeworkRecords` 占位（后续补）|
| `CreateTaskModal.vue`（新建）| 任务创建 modal，含类型切换 + 学生选择 + 参数表单 + 提交 |
| `TaskProgressModal.vue`（新建）| 打卡任务进度查看 modal（可选，可后续迭代）|

## 文档索引

| 文档 | 说明 |
|------|------|
| [01-FEATURE.md](./01-FEATURE.md) | 功能概述（本文档）|
| [02-SPEC.md](./02-SPEC.md) | HTTP API 规格、DTO、错误码 |
| [03-DESIGN.md](./03-DESIGN.md) | UI 流程、状态机、组件结构 |
