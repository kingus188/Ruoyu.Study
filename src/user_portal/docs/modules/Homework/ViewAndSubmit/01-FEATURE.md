# Homework (User Portal) — 查看作业与提交作业 (FEATURE)

## 功能概述

学生站点"作业本" tab 提供作业全生命周期能力：

1. **查看作业清单**：获取教师布置给当前学生的全部作业任务（普通作业 + 打卡任务），按状态分组展示。
2. **查看作业详情**：标题、学科、教师、截止日期、当前状态、提交前可见的批阅方式，以及批阅结果。
3. **提交普通作业（Normal）**：上传多张图片 + 备注，一次性提交。
4. **打卡任务（PeriodicCheckIn）**：查看日历视图（每日缺勤/提交状态），每天上传一张图片签到。
5. **查看批阅结果**：作业被教师评审后，按正确率、分数制或仅评语展示当前结果；教师修改后展示最新结果。

## 背景

作业本 tab（`activeCategory = 'homework'`）当前为**旧模型残留**：展示教师已批阅的图片上传记录（`RecordItem.homeworkInfo: { score, teacherComment }`），该功能**从未实际使用**。

新 homework 服务已实现教师端指派 + 评分链路（端口 5009，`/api/homework/*` 14 个端点）。

本次需求：**替换**旧 homework 分类，接入新 homework 服务，赋予学生查看 + 提交能力。旧 homework UI/代码**直接删除**（无数据迁移，旧表无数据）。

## 用户故事

### 学生侧

- **作为学生**：我在作业本 tab 看到教师布置给我的全部作业，按状态分组（待提交 / 已提交待批阅 / 已批阅）。
- **作为学生**：我点击一项作业能看到完整信息（标题、学科、教师、截止日期、状态）。
- **作为学生**：我可以在作业详情页提交作业 —— 通过 OSS 上传多张图片 + 填写备注，一次性提交。
- **作为学生**：对于打卡任务，我能在日历视图看到每日签到状态（已提交 / 缺勤 / 迟到 / 已批阅）。
- **作为学生**：我每天可以签到一次 —— 上传一张图片证明完成。
- **作为学生**：作业被教师评审后，我能看到分数和评语。

## 功能需求

### FR-01：作业本清单
- 学生进入作业本 tab → 自动获取 `GET /api/homework?student_id={当前学生ID}&page=1&size=20`。
- 结果按 `status` 分组：Pending（待提交）/ Submitted（已提交待批阅）/ Reviewed（已批阅）。
- 每条展示：标题、学科标签、教师姓名、截止日期和状态标签。
- 下拉翻页（复用现有 pagination 组件）。

### FR-02：作业详情
- 点击作业项 → 右侧打开 Detail Drawer（复用 `BaseDrawer`），调 `GET /api/homework/{id}?student_id=xxx`。
- 展示：标题、学科、教师、截止日期、状态、详细描述（备注）、批阅方式、当前提交的图片（如有），以及按方案展示的当前批阅结果。

### FR-03：提交普通作业（Normal）
- 学生点击"提交作业"按钮 → 弹出 Submit Modal（复用 `BaseDrawer`）。
- 图片上传复用现有 `StageImage` 流程：前端把文件提交给 BFF，BFF 转发给 Student
  Service，由 Student 后端写入 SeaweedFS；作业提交时只传路径引用。
- 备注文本框（可选，但至少图片或备注之一非空）。
- 每次上传图片数量上限 9 张，单个 Normal 作业累计上限 30 张；`Submitted` 和 `Reviewed` 状态仍可继续追加。
- 提交 → `POST /api/homework/{id}/submit`，body: `{ student_id, image_paths, comments }`。
- 成功 → 关闭 modal，刷新详情 + 列表。

### FR-04：打卡日历视图（PeriodicCheckIn）
- 当作业类型为 `PeriodicCheckIn` 时，详情页额外显示日历区域。
- 调 `GET /api/student/homework/{id}/calendar` → 返回窗口期每日状态数组。
- 每个日期格子颜色编码：absent（灰）/ submitted（绿）/ late（橙）/ reviewed（蓝）。
- 格子下方小图标：图片数量（已提交日期显示缩略图）。

### FR-05：每日打卡签到（DailySubmit）
- 学生在日历中点击今天（且今天尚未打卡），或点击"今日签到"按钮 → 弹出 DailySubmit Modal。
- 上传一张图片 + 备注（可选）→ `POST /api/student/homework/{id}/daily-submit`，body: `{ date, image_paths, comments }`。
- 幂等：同天重复提交 → 后端覆盖 `image_paths` + `submitted_at`。
- **今天已打卡后不再提供提交入口**：主按钮变为"查看今日打卡"，今天的日历格也只能点开查看照片。今天不在打卡周期内时，主按钮禁用并显示"不在打卡周期内"。

### FR-05b：回看已打卡照片
- 日历中任意 `status = submitted` 的日期（含历史日期）均可点击，直接打开全屏图片预览（复用 `ImagePreview`）。
- 图片路径来自日历接口的 `imagePaths` 字段，不额外请求接口。
- 未打卡的历史日期与未来日期保持不可点击。

### FR-06：查看批阅方案与结果
- Normal 作业详情在提交前展示批阅方式：正确率显示 0–100%，分数制显示满分，仅评语不显示数值范围。
- 作业 status = Reviewed 时，详情页按方案展示最新正确率、得分/满分或教师评语。
- 打卡任务的每日评审：日历格显示每日打分（hover / click 展开评语详情）。

## 验收条件

| AC | 描述 |
|----|------|
| AC-01 | 学生进入作业本 tab，正确显示按状态分组的作业清单 |
| AC-02 | 点击作业项打开详情，展示完整信息 + 当前提交图片 |
| AC-03 | 学生提交至少 1 张图片 + 备注 → 后端 `POST .../submit` 成功，列表状态从 Pending 变 Submitted |
| AC-04 | 打卡任务详情显示日历视图，颜色编码每日状态 |
| AC-05 | 学生每日签到（上传 1 张图片）→ 后端 `POST .../daily-submit` 成功，日历格变绿色 |
| AC-05b | 今天已打卡后，详情页主按钮为"查看今日打卡"，无任何可再次调出 DailySubmit Modal 的入口 |
| AC-05c | 点击任意已打卡日期（含历史）→ 打开全屏预览，显示当天提交的全部照片 |
| AC-06 | 学生提交前可看到批阅方式；教师批阅后，详情页按方案显示最新结果和评语 |
| AC-07 | 空状态：学生无作业时显示 EmptyState（icon: inbox） |
| AC-08 | 分页：作业超过 20 条时分页加载无错误 |
| AC-09 | 旧 homework 代码（RecordCard / RecordDetail / RecordList 中的 `homeworkInfo` / `homework-task` / `loadHomeworkRecords`）全部删除 |

## 非功能需求

| NFR | 描述 |
|-----|------|
| NFR-01 | 图片上传复用现有 OSS presigned URL 流程，不接受 base64 |
| NFR-02 | 作业本 tab UI 复用 Stone 色系（学生主题），与现有 RecordList/RecordCard 风格一致 |
| NFR-03 | DailySubmit 幂等由后端保障；前端同一天重复点击不产生重复请求（submit 按钮 loading 态）|
| NFR-04 | 所有 API 错误透传 errorCode → 中文映射（参 06-CONVENTIONS）|

## 数据来源

- **列表**：`GET /api/homework?student_id=&subject=&status=&page=&size=`
- **详情**：`GET /api/homework/{id}?student_id=`
- **提交**：`POST /api/homework/{id}/submit`
- **日历**：`GET /api/student/homework/{id}/calendar`
- **签到**：`POST /api/student/homework/{id}/daily-submit`

## 接口清单

| 组件 | 修改 |
|------|------|
| `HomeworkList.vue`（新建）| 作业本 tab 的主体组件，分组 + 分页 + 空态 |
| `HomeworkDetail.vue`（新建）| 详情 drawer：展示 + 提交入口 + 日历（PeriodicCheckIn）|
| `SubmitModal.vue`（新建）| 普通作业提交 modal：图片上传 + 备注 |
| `DailySubmitModal.vue`（新建）| 打卡签到 modal：单张图片 + 备注 |
| `RecordList.vue`（改）| 把 homework 分类指向 HomeworkList；删除旧 `loadHomeworkRecords` |
| `RecordCard.vue`（改）| 删除 homework 类型分支（L148/L178/L189-190/L316/L415）|
| `RecordDetail.vue`（改）| 删除 homework-info section（L142-157）|
| `types/index.ts`（改）| 删除 `RecordItem.homeworkInfo` 字段 |

## 文档索引

| 文档 | 说明 |
|------|------|
| [01-FEATURE.md](./01-FEATURE.md) | 功能概述、用户故事、验收条件（本文档）|
| [02-SPEC.md](./02-SPEC.md) | 详细 API 规格、DTO、错误码 |
| [03-DESIGN.md](./03-DESIGN.md) | UI 流程、组件状态、页面结构 |
| [04-TASKS.md](./04-TASKS.md) | 任务拆解、命令速查 |
