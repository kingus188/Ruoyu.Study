# Teacher Portal 背单词计划 BFF（教师指派、调整与撤销）

> 状态规则唯一权威：[ADR-0019 统一语义模型](../../../../../docs/adr/0019-vocabulary-learning-context.md) 与 [Vocabulary Learning CONTEXT](../../../../../docs/contexts/vocabulary-learning/CONTEXT.md)。本文只描述 Teacher Portal BFF 的编排契约与实现，不另立状态规则。

## 功能概述

教师通过作业本「新建任务 → 背单词」为学生指派背单词打卡任务。BFF 编排 Student（词汇学习计划）与 Homework（背单词作业行）两个受信任内部服务：

1. **指派**（`POST /api/admin/vocabulary/assign`）：只给没有进行中计划的学生新建计划（actor=teacher）并布置作业；学生已有进行中计划时不新建、不接管、不改参数、不建作业行（IKLY0R，编排见下方“指派编排”）。BFF 不再调用 Student `adopt`。
2. **修改/结束**（`PUT /api/admin/vocabulary/plans/{planId}`、`POST .../end`）：透传 version，409 时前端提示刷新。教师可直接调整任意进行中计划，包括学生自建的计划；调整学生自建的计划时 Student 把计划同次转为该教师控制（[ADR-0019「持续计划」](../../../../../docs/adr/0019-vocabulary-learning-context.md#持续计划)，取代 IKLY0I 的“不转移控制权”），不生成作业行。计划范围可以是多本书（有序书段）；新词学完后计划仍进行，只有结束计划使其结束。
3. **撤销指派**（`POST /api/admin/vocabulary/plans/{planId}/revoke`）：先删除引用该计划的作业行（Homework 现有删除，仅 Pending 可删，已删除视为已收敛），再调 Student `release` 把控制权归还学生（IKKT3Y「技术决定」中的默认规则）。
4. **计划查询与词库浏览**：`GET students/{studentId}/plan`、`POST plans/batch-get`（≤100，按管辖学生过滤）、`GET catalog/books`、`GET catalog/books/{bookId}/units`（词库经 Student 转发 Lexarbor）。

## 鉴权与信任边界

- 每个端点先完成权限链：教师身份（JWT claims 解析 teacherId + `TeacherDbService.IsTeacherByUserId`）、英语学科（`SubjectConstants` 中 3，经 `ISubjectResolver`）、管辖学生（`IStudentInfoFetcher`），通过后才发起下游调用（ADR-0002/ADR-0019）。
- teacherId 只来自 JWT；出站 JSON 由 BFF 用 `HomeworkJsonParser` 规范化后重建，客户端提供的 teacherId/大小写重复字段不透传。
- Student 词汇端点与 Homework 服务均为受信任内部调用，不接收用户 JWT。

## 内部 HTTP 端点（前端 → BFF）

| HTTP | 端点 | 说明 |
|------|------|------|
| POST | `/api/admin/vocabulary/assign` | 指派（无进行中计划才新建）+ 布置作业；逐学生返回结果 |
| GET | `/api/admin/vocabulary/students/{studentId}/plan` | 单个学生当前计划对 `{active, latestFinished}` |
| POST | `/api/admin/vocabulary/plans/batch-get` | 按 planId 批量取计划参数（≤100，过滤未管辖学生） |
| PUT | `/api/admin/vocabulary/plans/{planId}` | 修改/调整计划参数（version 必填；`segments` 为完整有序书单，或兼容的 `bookId`/`unitIds` 只改第一本书；含学生自建计划，保存后转为教师控制） |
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
- 响应 `{ success, data: { operationId, results: [...] } }`（HTTP 200），逐学生 `status`：
  - `created`：新建计划 + 作业行（或续做本教师此前中断的指派，只补建作业行）；
  - `hasActivePlan`：学生已有进行中计划，附 `planId`（create 并发 409 时无 `planId`）；没有任何写入，不算失败；
  - `alreadyAssigned`：该计划已有作业行（Homework 409 `HOMEWORK_PLAN_ALREADY_ASSIGNED`），不重复建行，附已有 `homeworkId`；
  - `failed`：附 `errorCode`/`message`，教师可重试。
- 指派只建单书计划；追加其他书在计划详情中调整。
- 兼容：`adopted` 已移除（IKLY0R）；新增的 `hasActivePlan` 旧前端不识别（结果行显示为空白），不会崩溃；本变更同时更新前端。仓库外消费方（如 Ruoyu.Admin）若镜像该响应，需要识别 `hasActivePlan`。

### 指派编排（IKLY0R）

状态规则唯一引用 ADR-0019 事件表「教师指派」；下表只描述编排层对每个学生的唯一结果（三步权限校验之后）：

| 读到的学生计划 | 结果 status | 对 Student 的写 | 对 Homework 的写 |
|---|---|---|---|
| 没有 Active | `created` | create（controller=Teacher） | 建作业行（operationId 幂等） |
| 没有 Active，但 create 返回 409 `VOCAB_PLAN_ACTIVE_EXISTS`（并发中学生或其他教师刚建计划） | `hasActivePlan` | 无 | 无 |
| 有 Active，且是同一操作的续做：controller=Teacher、controllerTeacherId=当前教师、该计划还没有作业行、书/单元集合/每日数量与请求一致 | `created` | 无 | 建作业行（同 operationId 重放） |
| 有 Active，已有作业行（任一教师） | `alreadyAssigned`（附 homeworkId） | 无 | 无 |
| 有 Active，其他情况（学生自建、其他教师的计划、参数不同） | `hasActivePlan`（附 planId） | 无 | 无 |

- 书编号与单元编号比较忽略大小写，单元按集合比较（顺序不同视为相同）；未传 `unitIds` 与空数组都表示整本书。只比较计划的第一本书（兼容字段）。
- 作业行查询（`by-plan-ids`）传输失败时按“没有作业行”继续：续做行仍提交 Homework（已有行时 Homework 返回 409 后回查为 `alreadyAssigned`），其他已有计划仍是 `hasActivePlan`，都不会写学生计划。
- “续做”指同一次指派在 Student 建计划后、Homework 建行前失败的补完；它与 ADR-0019「学生已有 Active 时不建 Homework 行」的区别在于计划正是本教师这次指派建出的。

### 失败与重试语义

- Student 步骤成功但 Homework 失败时逐学生返回 `failed`；重试时 BFF 读到本教师建的、参数一致且无作业行的计划，按“续做”只补建作业行，不新建计划、不改参数；Homework 侧按 operationId 幂等重放，不产生重复计划或重复作业行。
- `HOMEWORK_OPERATION_CONFLICT`（同 operationId 不同内容）标记为失败并提示重试冲突；前端在参数被修改后自动更换 operationId。
- 撤销先删作业行再 release；release 遇 409 `VOCAB_PLAN_VERSION_CONFLICT` 时重取计划重试一次，重试整体收敛（删除幂等、release 对已是 Student 控制的计划为无操作）。

### 修改请求（书单 segments）

`PUT plans/{planId}` 接受 `{version, dailyNewWords?, segments?}` 或兼容的 `{version, bookId?, unitIds?, dailyNewWords?}`，两种范围字段不能同时提交（400 `VOCAB_INVALID_REQUEST`）。`segments` 为 1–20 个对象，每个对象只取 `bookId`（非空字符串）与 `unitIds`（字符串数组、空数组或 `null`，后两者表示整本书），其他属性丢弃；大小写重复或类型错误返回 400 `VOCAB_PLAN_SCOPE_INVALID`，空单元返回 400 `VOCAB_UNIT_IDS_INVALID`。BFF 用这些值重建出站 JSON（actor=teacher、teacherId 来自 JWT），重复书由 Student 返回 400 `VOCAB_PLAN_SCOPE_INVALID`。读接口（`students/{id}/plan` 的投影与 overview）对计划投影 `segments`：旧版 Student 没有该字段时按 `bookId`/`unitIds` 视为一本书；书重复、为空或第一本与 `bookId` 不一致视为上游异常（503）。`batch-get` 原样返回 Student 计划（含 `segments`）。

## 下游契约（由 Student/Homework 服务主责，本模块只消费）

- Student（IKKT4U）：`GET /api/vocabulary/students/{id}/plan`、`POST .../students/{id}/plans`、`POST .../plans/{id}/release|end`、`PUT .../plans/{id}`、`POST .../plans/batch-get`、`GET .../catalog/*`。错误码 409 `VOCAB_PLAN_VERSION_CONFLICT`/`VOCAB_PLAN_NOT_ACTIVE`、403 `VOCAB_PLAN_FORBIDDEN` 等（Student 错误信封的 `code` 字段在 BFF 归一为 `errorCode`）。Student 的 `adopt` 端点仍保留，但 Teacher Portal 自 IKLY0R 起不再调用。
- Homework（IKKT4T）：`POST /api/admin/homework/vocabulary-plan`（operationId 幂等，409 双码语义）、`POST .../vocabulary-plan/by-plan-ids`（撤销时取作业 id）、`DELETE /api/homework/{id}`（不存在或状态不允许删除均 404）。

## BFF 侧错误码（前端 toast 文案映射见 `frontend/src/composables/useVocabulary.ts`）

| errorCode | HTTP | 场景 |
|---|---|---|
| `VOCAB_FORBIDDEN` | 403 | 非教师 / 未授权英语学科 / 未管辖学生 |
| `VOCAB_INVALID_REQUEST` | 400 | 请求体无效、operationId/planId 非法 GUID |
| `VOCAB_STUDENT_IDS_REQUIRED` | 400 | 未选择学生 |
| `VOCAB_BOOK_ID_REQUIRED` / `VOCAB_UNIT_IDS_INVALID` / `VOCAB_DAILY_NEW_WORDS_INVALID` | 400 | 计划参数校验 |
| `VOCAB_PLAN_SCOPE_INVALID` | 400 | 书单格式无效或同一本书重复（BFF 校验或透传 Student） |
| `VOCAB_PLAN_IDS_REQUIRED` / `VOCAB_PLAN_IDS_TOO_MANY` | 400 | batch-get 参数 |
| `VOCAB_VERSION_REQUIRED` | 400 | 修改缺 version |
| `VOCAB_PLAN_NOT_FOUND` | 404 | 计划不存在 |
| `VOCAB_PLAN_VERSION_CONFLICT` | 409 | version 冲突（透传 Student） |
| `VOCAB_SERVICE_UNAVAILABLE` | 503 | Student/Homework 传输层失败 |
| `HOMEWORK_PLAN_ALREADY_ASSIGNED` / `HOMEWORK_OPERATION_CONFLICT` / `HOMEWORK_NOT_FOUND` | 409/404 | Homework 透传 |

## 前端

- `CreateTaskModal.vue`：任务类型增加「背单词」——选书/单元、每日数量；教师无英语学科时禁用提交；失败重试沿用同一 operationId。切到背单词（或学生列表变化、重新打开弹窗）时读取列表中每名学生的计划状态（最多 4 个并发，按代次与 AbortController 丢弃迟到结果）：有进行中计划的学生显示“已有计划”且不能选中，参数之前提示“可在背单词概览中直接调整”；已选中的这类学生自动取消选择并提示；读取失败的学生仍可选，以 BFF 结果为准。结果面板逐学生显示“已新建计划 / 已有计划，未指派 / 已指派（作业已存在）/ 失败原因”。
- `VocabularyOverview.vue`：有进行中计划时显示“查看 / 调整计划”，打开同一个 `VocabPlanDetailModal` 并直接进入编辑，保存后刷新概览与作业列表；没有计划时显示“去新建任务”，打开新建任务并切到背单词。
- `RecordList.vue` + `HomeworkCard.vue`：作业本列表显示背单词作业卡片（计划参数：范围（单书为“整本书 / N 个单元”，多书为“N 本书”）、每日词数、状态与控制方，已学 / 总词数进度条；学习进度、打卡率与跨计划已学词数见[只读统计能力](./TeacherVocabularyPlanStatistics.md)）；点击卡片打开 `VocabPlanDetailModal.vue`（查看计划、修改参数、结束计划、撤销指派）。状态标签：进行中且学习进度达到 100% 显示“新词已学完 · 复习中”，只有历史 Completed 计划显示“已完成”。详情按控制方显示操作，从作业卡片或概览进入一致：教师控制的计划可修改、结束、撤销指派，并说明学生只能追加词书或单元、调高每日新词，撤销指派会把计划交还学生；学生控制的计划可“调整计划”和结束，并说明调整后计划转为由你控制、学生之后只能追加范围或调高每日新词且不能结束，编辑时再提示“保存后计划转为由你控制，不会新建作业”；不显示撤销指派。
- 计划详情以目录书名、单元名称列表与本地开始日期显示，目录失败时保留已有名称并提供独立重试，缺失名称注明显示编号；不在界面展示版本等开发文案。详情顶部是书封面、控制方与状态标签，其下为学习进度条与打卡统计、四项参数和控制方说明；“调整计划”（主）与“结束计划”并排固定在底部，教师计划的“撤销指派”是带后果说明的红色文字链接，仍需二次确认。编辑单元以卡片展示名称、词数与选择顺序号，可“清空，学整本书”；按单元词数求和显示约数，未取得完整选择目录时不估算。每日数量保留 1–200 校验，提供加减与 10/20/30/50 快捷值。新建背单词的学习安排采用同类单元卡片与参数分区；不改变指派规则。
- `VocabPlanDetailModal.vue` 修改参数：编辑区先列出“计划词书”（按学习顺序编号，点选切换当前编辑的书，多于一本时可移除），下面是当前书的选书与单元卡片，再下面“＋ 追加一本词书（排在最后）”；已在计划中的书不能再选。打开时保留计划原有单元选择，只有教师主动换书才清空单元并加载新书单元。计划和编辑后都只有一本书时沿用兼容字段：书和单元都未改动时 `PUT` 不携带 `unitIds`，Student 保持原范围（空数组只在教师明确清空单元或换书后未选单元时发送，表示整本书）；涉及多本书时发送完整 `segments`（未选单元为 `null`）。单元列表加载失败时保留原选择并可重试；当前书换书后新书单元未加载成功前不能保存；换书、切换书、取消或关闭后的迟到单元响应不写回表单（IKLY0L）。详情概览在多本书时按顺序列出“书名 · 单元/整本书”。
- 作业列表数据仍来自 `GET /api/homework?studentId=`（VocabularyPlan 行含 `planId`），计划参数经 `plans/batch-get` 就地补充。

## 验证

- 后端：`cd src/teacher_portal/backend && dotnet build TeacherPortal.sln --configuration Release`；`dotnet test`（编排/鉴权/重试/撤销用例见 `Tests/AdminVocabularyOrchestrationTests.cs`，下游用 Moq + 进程内 Fake 模拟，不占外部环境；教师调整学生自建计划的 HTTP 白名单与 version 透传、指派不调用 adopt 见 `Tests/VocabularyPlanAdjustBoundaryTests.cs`，进程内 Student/Homework 替身）。
- 指派与调整入口回归：仓库根执行 `node --test tests/frontend/teacher-vocabulary-assign-adjust.test.cjs`，覆盖已有计划不可选、自动取消选择、读取失败仍可选、迟到状态不写回、`hasActivePlan` 结果文案、概览调整入口与详情按控制方显示操作。
- 前端：`cd src/teacher_portal/frontend && npm ci && npm run build`（vue-tsc 类型检查 + 构建）。
- 词库显示隔离回归：仓库根执行 `node --test tests/frontend/teacher-vocabulary-catalog.test.cjs`，用真实 Vue 编译器与无 `name` 别名的 Student DTO 覆盖新建/修改标签、无标题单元、书名回退和出站 ID。
- 修改范围保持回归：仓库根执行 `node --test tests/frontend/teacher-vocabulary-plan-edit.test.cjs`（含多书列表、追加/移除/切换书与完整 `segments` 出站、控制权转移提示），步骤与浏览器 fixture 开关见 [tests/frontend/README.md](../../../../../tests/frontend/README.md)。
- 书单 BFF：`Tests/VocabularyPlanAdjustBoundaryTests.cs` 覆盖 `segments` 规范化重建与非法书单 400 不写下游；`Tests/VocabularyOverviewBoundaryTests.cs` 覆盖计划 `segments` 投影、旧上游单书兼容与异常书单 503。
- 受控浏览器：仓库根执行 `node tests/frontend/teacher-vocabulary-fixture.cjs`，访问控制台显示的动态 loopback 地址。点击 Open create → 背单词，选词书/单元并创建；点击 Open detail → 修改计划参数，换书/单元并保存。检查 `fixture-book`/`fixture-unit` 与 `第N单元` 标签及 `/__evidence` 的虚构请求 ID/顺序。仅使用隔离 fixture，不代理真实服务；停止进程会清理自有临时目录。
- 端到端依赖测试环境部署 Student/Homework/Lexarbor（外部等待项见 IKKT4R/IKKT3Y 记录）。
