# Teacher Portal 背单词计划 BFF（教师指派、接管、修改与撤销）

> 状态规则唯一权威：[ADR-0019 统一语义模型](../../../../../docs/adr/0019-vocabulary-learning-context.md) 与 [Vocabulary Learning CONTEXT](../../../../../docs/contexts/vocabulary-learning/CONTEXT.md)。本文只描述 Teacher Portal BFF 的编排契约与实现，不另立状态规则。

## 功能概述

教师通过作业本「新建任务 → 背单词」为学生指派背单词打卡任务。BFF 编排 Student（词汇学习计划）与 Homework（背单词作业行）两个受信任内部服务：

1. **指派/接管**（`POST /api/admin/vocabulary/assign`）：对每个选中学生，先读 Student 当前计划——无 Active 计划则以 actor=teacher 新建；已有 Active 计划则 `adopt` 接管（不新建计划）。需要同时修改参数时，必须先 adopt 再以 **adopt 响应返回的最新 version** 调 `PUT`（Student 对 controller=Student 的计划直接 PUT 返回 403）。随后以同一 `operationId` 调 Homework `POST /api/admin/homework/vocabulary-plan` 建作业行。
2. **修改/结束**（`PUT /api/admin/vocabulary/plans/{planId}`、`POST .../end`）：透传 version，409 时前端提示刷新。
3. **撤销指派**（`POST /api/admin/vocabulary/plans/{planId}/revoke`）：先删除引用该计划的作业行（Homework 现有删除，仅 Pending 可删，已删除视为已收敛），再调 Student `release` 把控制权归还学生（IKKT3Y「技术决定」中的默认规则）。
4. **计划查询与词库浏览**：`GET students/{studentId}/plan`、`POST plans/batch-get`（≤100，按管辖学生过滤）、`GET catalog/books`、`GET catalog/books/{bookId}/units`（词库经 Student 转发 Lexarbor）。

## 鉴权与信任边界

- 每个端点先完成权限链：教师身份（JWT claims 解析 teacherId + `TeacherDbService.IsTeacherByUserId`）、英语学科（`SubjectConstants` 中 3，经 `ISubjectResolver`）、管辖学生（`IStudentInfoFetcher`），通过后才发起下游调用（ADR-0002/ADR-0019）。
- teacherId 只来自 JWT；出站 JSON 由 BFF 用 `HomeworkJsonParser` 规范化后重建，客户端提供的 teacherId/大小写重复字段不透传。
- Student 词汇端点与 Homework 服务均为受信任内部调用，不接收用户 JWT。

## 内部 HTTP 端点（前端 → BFF）

| HTTP | 端点 | 说明 |
|------|------|------|
| POST | `/api/admin/vocabulary/assign` | 指派/接管 + 布置作业；逐学生返回结果 |
| GET | `/api/admin/vocabulary/students/{studentId}/plan` | 单个学生当前计划对 `{active, latestFinished}` |
| POST | `/api/admin/vocabulary/plans/batch-get` | 按 planId 批量取计划参数（≤100，过滤未管辖学生） |
| PUT | `/api/admin/vocabulary/plans/{planId}` | 修改计划参数（version 必填） |
| POST | `/api/admin/vocabulary/plans/{planId}/end` | 结束计划 |
| POST | `/api/admin/vocabulary/plans/{planId}/revoke` | 撤销指派（删作业行 + release 回学生） |
| GET | `/api/admin/vocabulary/catalog/books` | 词书列表 |
| GET | `/api/admin/vocabulary/catalog/books/{bookId}/units` | 单书单元列表 |

### assign 请求与响应

请求体（camelCase，重复大小写字段拒绝）：

```json
{
  "studentIds": ["uuid"],
  "bookId": "lex-book-1",
  "unitIds": ["u1", "u2"],
  "dailyNewWords": 20,
  "title": "背单词打卡",
  "assignmentInstructions": "每天完成当日新词与复习",
  "operationId": "uuid"
}
```

- `unitIds` 可省略（= 整本书）；`operationId` 可省略（BFF 生成）或由前端携带以支持失败重试重放。
- 响应 `{ success, data: { operationId, results: [...] } }`，逐学生 `status`：
  - `created`：新建计划 + 作业行；
  - `adopted`：接管已有计划（含参数已按请求调整）+ 作业行；
  - `alreadyAssigned`：该计划已有作业行（Homework 409 `HOMEWORK_PLAN_ALREADY_ASSIGNED`），不重复建行，附已有 `homeworkId`；
  - `failed`：附 `errorCode`/`message`，教师可重试。

### 失败与重试语义

- Student 步骤成功但 Homework 失败时逐学生返回 `failed`；重试使用**同一 `operationId`**：Student 侧对已由该教师掌控的计划再次 adopt 为无变化，Homework 侧按 operationId 幂等重放，不产生重复计划或重复作业行。
- `HOMEWORK_OPERATION_CONFLICT`（同 operationId 不同内容）标记为失败并提示重试冲突；前端在参数被修改后自动更换 operationId。
- 撤销先删作业行再 release；release 遇 409 `VOCAB_PLAN_VERSION_CONFLICT` 时重取计划重试一次，重试整体收敛（删除幂等、release 对已是 Student 控制的计划为无操作）。

## 下游契约（由 Student/Homework 服务主责，本模块只消费）

- Student（IKKT4U）：`GET /api/vocabulary/students/{id}/plan`、`POST .../students/{id}/plans`、`POST .../plans/{id}/adopt|release|end`、`PUT .../plans/{id}`、`POST .../plans/batch-get`、`GET .../catalog/*`。错误码 409 `VOCAB_PLAN_VERSION_CONFLICT`/`VOCAB_PLAN_NOT_ACTIVE`、403 `VOCAB_PLAN_FORBIDDEN` 等（Student 错误信封的 `code` 字段在 BFF 归一为 `errorCode`）。
- Homework（IKKT4T）：`POST /api/admin/homework/vocabulary-plan`（operationId 幂等，409 双码语义）、`POST .../vocabulary-plan/by-plan-ids`（撤销时取作业 id）、`DELETE /api/homework/{id}`（不存在或状态不允许删除均 404）。

## BFF 侧错误码（前端 toast 文案映射见 `frontend/src/composables/useVocabulary.ts`）

| errorCode | HTTP | 场景 |
|---|---|---|
| `VOCAB_FORBIDDEN` | 403 | 非教师 / 未授权英语学科 / 未管辖学生 |
| `VOCAB_INVALID_REQUEST` | 400 | 请求体无效、operationId/planId 非法 GUID |
| `VOCAB_STUDENT_IDS_REQUIRED` | 400 | 未选择学生 |
| `VOCAB_BOOK_ID_REQUIRED` / `VOCAB_UNIT_IDS_INVALID` / `VOCAB_DAILY_NEW_WORDS_INVALID` | 400 | 计划参数校验 |
| `VOCAB_PLAN_IDS_REQUIRED` / `VOCAB_PLAN_IDS_TOO_MANY` | 400 | batch-get 参数 |
| `VOCAB_VERSION_REQUIRED` | 400 | 修改缺 version |
| `VOCAB_PLAN_NOT_FOUND` | 404 | 计划不存在 |
| `VOCAB_PLAN_VERSION_CONFLICT` | 409 | version 冲突（透传 Student） |
| `VOCAB_SERVICE_UNAVAILABLE` | 503 | Student/Homework 传输层失败 |
| `HOMEWORK_PLAN_ALREADY_ASSIGNED` / `HOMEWORK_OPERATION_CONFLICT` / `HOMEWORK_NOT_FOUND` | 409/404 | Homework 透传 |

## 前端

- `CreateTaskModal.vue`：任务类型增加「背单词」——选书/单元、每日数量；选中学生时显示其已有计划（"将接管该计划"）；教师无英语学科时禁用提交；失败重试沿用同一 operationId。
- `RecordList.vue` + `RecordCard.vue`：作业本列表显示背单词作业卡片（计划参数：范围、每日/总词数、状态与控制方；学习进度、打卡率与跨计划已学词数见[只读统计能力](./TeacherVocabularyPlanStatistics.md)）；点击卡片打开 `VocabPlanDetailModal.vue`（查看计划、修改参数、结束计划、撤销指派）。
- `VocabPlanDetailModal.vue` 修改参数：打开时保留计划原有单元选择，只有教师主动换书才清空单元并加载新书单元；书和单元都未改动时 `PUT` 不携带 `unitIds`，Student 保持原范围（空数组只在教师明确清空单元或换书后未选单元时发送，表示整本书）。单元列表加载失败时保留原选择并可重试；换书后新书单元未加载成功前不能保存；换书、取消或关闭后的迟到单元响应不写回表单（IKLY0L）。
- 作业列表数据仍来自 `GET /api/homework?studentId=`（VocabularyPlan 行含 `planId`），计划参数经 `plans/batch-get` 就地补充。

## 验证

- 后端：`cd src/teacher_portal/backend && dotnet build TeacherPortal.sln --configuration Release`；`dotnet test`（编排/鉴权/重试/撤销用例见 `Tests/AdminVocabularyOrchestrationTests.cs`，下游用 Moq + 进程内 Fake 模拟，不占外部环境）。
- 前端：`cd src/teacher_portal/frontend && npm ci && npm run build`（vue-tsc 类型检查 + 构建）。
- 词库显示隔离回归：仓库根执行 `node --test tests/frontend/teacher-vocabulary-catalog.test.cjs`，用真实 Vue 编译器与无 `name` 别名的 Student DTO 覆盖新建/修改标签、无标题单元、书名回退和出站 ID。
- 修改范围保持回归：仓库根执行 `node --test tests/frontend/teacher-vocabulary-plan-edit.test.cjs`，步骤与浏览器 fixture 开关见 [tests/frontend/README.md](../../../../../tests/frontend/README.md)。
- 受控浏览器：仓库根执行 `node tests/frontend/teacher-vocabulary-fixture.cjs`，访问控制台显示的动态 loopback 地址。点击 Open create → 背单词，选词书/单元并创建；点击 Open detail → 修改计划参数，换书/单元并保存。检查 `fixture-book`/`fixture-unit` 与 `第N单元` 标签及 `/__evidence` 的虚构请求 ID/顺序。仅使用隔离 fixture，不代理真实服务；停止进程会清理自有临时目录。
- 端到端依赖测试环境部署 Student/Homework/Lexarbor（外部等待项见 IKKT4R/IKKT3Y 记录）。
