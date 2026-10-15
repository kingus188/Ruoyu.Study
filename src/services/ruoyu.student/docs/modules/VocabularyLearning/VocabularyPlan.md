# VocabularyPlan — 词汇学习计划与 Lexarbor 词库客户端

> 状态规则的唯一权威位置是 [ADR-0019 统一语义模型](../../../../../../docs/adr/0019-vocabulary-learning-context.md)；
> 术语见 [docs/contexts/vocabulary-learning/CONTEXT.md](../../../../../../docs/contexts/vocabulary-learning/CONTEXT.md)。
> 本文档只记录接口契约、错误码与实现事实，不复制状态规则。
> 同模块的 [VocabularyLearning](./README.md)（记忆卡与 FSRS 核心）由 IKKT4S 提供。

## 功能与一句话概括

为 Vocabulary Learning 上下文提供词汇学习计划（Plan/PlanChange）的存储、权限与生命周期管理，
以及 Student → Lexarbor 的词库浏览转发与计划范围读取客户端（IKKT4U）。

## HTTP 接口（`/api/vocabulary`）

受信任内部调用（[ADR-0002](../../../../../../docs/adr/0002-homework-identity-authority.md)/ADR-0019）：
本组端点**不新增认证**，`studentId`/`teacherId` 由 Portal 在请求边界校验身份、英语学科与管辖关系后注入；
服务端不校验身份（信任来自 Portal）。actor 为 `{"type":"student"}` 或 `{"type":"teacher","teacherId":"…"}`。

| 方法与路径 | 用途 |
|---|---|
| `GET /api/vocabulary/catalog/books` | 词库浏览转发：Lexarbor 全部启用词书（浏览器不能直连 Lexarbor） |
| `GET /api/vocabulary/catalog/books/{bookId}/units` | 词库浏览转发：书的单元列表（含 wordCount/meaningCount） |
| `GET /api/vocabulary/students/{studentId}/plan` | 当前 Active 计划（无则 null）与最近一个已结束计划；`active` 额外带 `teacherAdjustedAt`（见下） |
| `POST /api/vocabulary/students/{studentId}/plans` | 创建计划：`{actor, bookId, unitIds?, dailyNewWords}`；actor=teacher 时 controller=Teacher |
| `PUT /api/vocabulary/plans/{planId}` | 修改计划：`{actor, version, bookId?, unitIds?, dailyNewWords?}`；省略字段不变，`unitIds: []` 回到整书；教师修改不改变 controller |
| `POST /api/vocabulary/plans/{planId}/adopt` | 教师接管（兼容保留，Portal 不再调用）：`{teacherId, version}`；已是 Teacher 时更新 controllerTeacherId |
| `POST /api/vocabulary/plans/{planId}/release` | 教师释放控制权（撤销指派）：`{teacherId, version}`；已是 Student 时无操作 |
| `POST /api/vocabulary/plans/{planId}/end` | 结束计划：`{actor}`；学生只能结束 controller=Student 的计划，教师可结束任意 |
| `POST /api/vocabulary/plans/batch-get` | ≤100 个 planId 批量读取（Portal 列表用） |

成功响应沿用 `{success:true, data:…}` 信封；失败响应为 `{success:false, code, message}`（`code` 为下方固定错误码）。

### 教师调整时间 teacherAdjustedAt

IKLY0N 起，`GET …/plan` 的 `data.active` 在计划字段之外增加 `teacherAdjustedAt`：该计划最近一次
**教师修改参数**（`vocab_plan_change` 中 actor=teacher 且 action=update）的 `created_at`，ISO-8601 UTC；
没有这类变更时为 `null`。

- 只算教师 update：create（含教师指派新建）、adopt、release、end、complete 与学生的修改都不计入；
  教师修改学生自建计划或教师控制的计划都计入，多位教师时取最新一次。
- 只读派生值（[ADR-0019](../../../../../../docs/adr/0019-vocabulary-learning-context.md) PlanChange），不新增表、列或迁移；
  不返回差异内容、教师 ID 或姓名，不提供"学生已读"状态。
- 只出现在本端点的 `active` 与每日学习的 `GET …/today`（见 [DailyLearning](./DailyLearning.md)）；`latestFinished`、
  create/update/adopt/release/end/batch-get、overview、plan-stats 的响应形状不变（回归测试断言）。
- 查询沿用请求的取消令牌；查询失败时整个请求失败（本端点无领域错误映射，返回 500），不返回部分数据。
- 兼容与回滚：新增可选字段，旧调用方忽略即可；回滚只需删除该字段，不影响数据。User Portal 对 plan 与 today
  两个 GET 原样透传。

## 错误码

| code | HTTP | 语义 |
|---|---|---|
| `VOCAB_BOOK_NOT_FOUND` | 404 | 词书不存在（Lexarbor 404） |
| `VOCAB_BOOK_DISABLED` | 422 | 词书已停用（Lexarbor 422） |
| `VOCAB_UNIT_NOT_FOUND` | 404 | unitId 不存在或属其他书（Lexarbor 不区分，客户端统一） |
| `VOCAB_CATALOG_UNAVAILABLE` | 503 | Lexarbor 5xx/429/超时/网络故障（可重试）或未配置；不透传 Lexarbor 响应原文 |
| `VOCAB_PLAN_NOT_FOUND` | 404 | 计划不存在 |
| `VOCAB_PLAN_ACTIVE_EXISTS` | 409 | 该学生已有进行中计划（含并发创建撞部分唯一索引） |
| `VOCAB_PLAN_VERSION_CONFLICT` | 409 | version 不匹配，修改被拒绝且不写变更 |
| `VOCAB_PLAN_NOT_ACTIVE` | 409 | 计划已 Completed/Ended，不可再修改 |
| `VOCAB_PLAN_FORBIDDEN` | 403 | 权限不足（学生对教师计划改范围/结束/调低每日数量） |
| `VOCAB_PLAN_SCOPE_EMPTY` | 400 | 计划范围为空（书或所选单元没有任何词条） |
| 参数类（`VOCAB_ACTOR_INVALID` 等） | 400 | 请求参数校验失败 |

## 关键决定

- **每个学生至多一个 Active 由数据库兜底**：`vocab_plan` 上的部分唯一索引
  `IX_vocab_plan_student_id_active (student_id) WHERE status = 1`；两个并发创建同时通过前置检查时，
  第二个提交撞索引整体失败（计划与变更都不落库），映射为 409 `VOCAB_PLAN_ACTIVE_EXISTS`。
- **所有修改按 version 串行并留痕**：每次成功修改 `version+1` 并追加一行 `vocab_plan_change`
  （create/update/adopt/release/end/complete，含前后值 JSON 快照）；version 不匹配 409 且不写变更。
- **total_words 只在创建/改范围时快照**：整书范围直接取词条分页响应的 `wordCount`（范围内去重单词数）；
  单元范围逐单元分页读取，按 meaningId 去重（应对跨页内容变化）、按 normalizedWord 跨单元去重计数。
  不随词库内容实时变化（每日学习任务会刷新，见 ADR-0019）。
- **Lexarbor 内网匿名调用**：`HttpClient` + 配置 `Lexarbor:BaseUrl`（Consul/环境变量，空默认值），
  超时 5 秒，不带任何凭据；404/422/5xx/429/超时按上表映射，异常消息为固定英文，不包含响应体。
- **`MarkCompletedIfAllLearnedAsync` 只做状态转换与并发保护**：Active→Completed 由每日学习任务在
  最后一个新词学完时调用；已 Completed 幂等返回，已 Ended 保持 Ended 不复活。
- **startDate 取创建时刻的 UTC 日期**：创建入口未携带时区（Portal 未传）；
  PlanDay 的本地日历归属由每日学习任务（IKKT4V）按请求时区处理。

## 不包含（由后续任务实现，见 IKKT3Y 拆分）

每日学习编排、选词与出题、判分、PlanDay（见 [DailyLearning](./DailyLearning.md)，IKKT4V）、统计、
Portal 页面、Homework 背单词作业类型（IKKT4T）、FSRS 参数优化器。
书内少于 4 个单词时 Lexarbor 无法出题：建计划时不阻止，出题侧按单元退整书重试/跳过处理（见 DailyLearning）。

## 数据库依赖

- 表 [vocab_plan](../../database/tables/vocab_plan.md)、[vocab_plan_change](../../database/tables/vocab_plan_change.md)
  （迁移 `20261011010000_AddVocabularyLearningPlans`，`DatabaseInitializer` 双轨幂等建表）。
- 依赖 `student_profile(id)` 级联删除；计划表不引用记忆卡表（与 IKKT4S 无代码依赖）。

## 验证入口

- 领域行为（InMemory）：`Tests/Vocabulary/VocabularyPlanServiceTests.cs`（权限矩阵、留痕、version、adopt/release/end/complete、取消、teacherAdjustedAt 口径）。
- 计划端点 HTTP（自建 Kestrel + InMemory）：`Tests/Vocabulary/VocabularyPlanHttpEndpointTests.cs`（`active.teacherAdjustedAt`、其他响应形状不变、查询失败与请求取消）。
- Lexarbor 客户端（伪造 HTTP）：`Tests/Vocabulary/LexarborClientTests.cs`（错误映射、不泄露原文、跨页去重、范围口径）。
- PostgreSQL：`Tests/VocabularyPlanPostgresTests.cs`（建计划/409/并发/级联删除/取消/幂等启动/最近教师修改时间查询）、
  `Tests/VocabularyPlanMigrationPostgresTests.cs`（迁移三形态 + Down 只删新表）。
- 需要环境变量 `STUDENT_SCAN_TEST_CONNECTION`（与其他 Student PostgreSQL 套件相同的专用 PG15 管理员连接串）。
- 真实镜像冒烟：本地容器 `ghcr.io/philfanzhou/lexarbor:edge`（须含 Lexarbor #239），浏览书与单元、建计划、
  `total_words` 与 Lexarbor `wordCount` 一致。
