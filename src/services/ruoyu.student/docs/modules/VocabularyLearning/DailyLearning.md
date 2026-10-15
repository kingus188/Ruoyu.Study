# DailyLearning — 每日新词与复习编排、出题与判分

> 状态规则的唯一权威位置是 [ADR-0019 统一语义模型](../../../../../../docs/adr/0019-vocabulary-learning-context.md)；
> 术语见 [docs/contexts/vocabulary-learning/CONTEXT.md](../../../../../../docs/contexts/vocabulary-learning/CONTEXT.md)。
> 本文档只记录接口契约、错误码、配置与实现事实，不复制状态规则。
> 同模块的 [VocabularyLearning](./README.md)（记忆卡与 FSRS 核心，IKKT4S）与
> [VocabularyPlan](./VocabularyPlan.md)（计划与词库客户端，IKKT4U）是本模块的依赖。

## 功能与一句话概括

为 Vocabulary Learning 上下文提供每日学习编排：选词（新词按 IKKT3Y 顺序）、到期复习调度、
经 Lexarbor 单题接口出题（正确答案不出域）与判分（FSRS 评分），以及打卡口径的 PlanDay 维护（IKKT4V）。

## HTTP 接口（`/api/vocabulary`）

受信任内部调用（ADR-0002/ADR-0019）：本组端点**不新增认证**，`studentId` 由 Portal 在请求边界
校验身份后注入，并原样传递学生本地日期（`localDate`，YYYY-MM-DD）与时区偏移
（`tzOffsetMinutes`，-720..840，与 Homework 同范围）。浏览器不得直连 Lexarbor。

| 方法与路径 | 用途 |
|---|---|
| `GET /api/vocabulary/students/{studentId}/today?localDate=&tzOffsetMinutes=` | 当日快照：新词目标/已学、范围内复习要求/已完成、全部到期复习数、是否已打卡、是否可再学一组，以及快照所属计划的 `teacherAdjustedAt`（见下） |
| `POST /api/vocabulary/students/{studentId}/questions/next` | `{mode: new\|review\|extra}` + `localDate`/`tzOffsetMinutes`（query）：下一题或 `done`（含 reason） |
| `POST /api/vocabulary/questions/{questionId}/answer` | `{studentId, optionId \| unknown: true, elapsedMs, localDate, tzOffsetMinutes}`：判分并返回正确选项 ID 与结果 |

成功响应沿用 `{success:true, data:…}` 信封；失败响应为 `{success:false, code, message}`。

**today 的 `teacherAdjustedAt`**（IKLY0N）：`data.teacherAdjustedAt` 是 `planId` 对应计划最近一次教师修改
（`vocab_plan_change` 中 actor=teacher 且 action=update）的时间，ISO-8601 UTC；从未被教师修改时为 `null`。
口径与 [VocabularyPlan](./VocabularyPlan.md)「教师调整时间 teacherAdjustedAt」节相同；查询沿用请求的取消令牌，查询失败按
`VOCAB_LEARNING_INTERNAL`（500）整体失败，不返回部分数据。

**出题响应保证**：题目只含 `id/kind/direction/prompt/options[{optionId,text}]/expiresAt`，
不含 `isCorrect`、词库 `wordId`、正确选项标记或 `correctOptionId`（契约测试序列化断言）；
作答响应在判分后才返回 `correctOptionId`。正确选项 ID 只存于
[vocab_issued_question](../../database/tables/vocab_issued_question.md)。

`done` 的 reason：`new-words-completed`（当日新词目标已达成）、`no-due-reviews`（无到期复习）、
`scope-exhausted`（范围内全部单词都已有卡，此时计划 Completed 并刷新 total_words）；`no-reviewable-due-cards`（到期卡均缺定位或词库目标不可用，保留历史）。

## 错误码

| code | HTTP | 语义 |
|---|---|---|
| `VOCAB_PLAN_NOT_FOUND` | 404 | 无进行中计划（today/next 需要 Active 计划） |
| `VOCAB_QUESTION_NOT_FOUND` | 404 | 题目不存在或不属于该学生 |
| `VOCAB_QUESTION_EXPIRED` | 410 | 题目已过期（默认 30 分钟），不判分 |
| `VOCAB_DAY_NOT_COMPLETED` | 409 | 当天打卡未完成，不能开始再学一组 |
| `VOCAB_OPTION_INVALID` | 400 | 所选选项不属于该题目，或 optionId 与 unknown 同时/均未提供 |
| `VOCAB_MODE_INVALID` | 400 | mode 不是 new/review/extra |
| `VOCAB_LOCAL_DATE_INVALID` / `VOCAB_TIMEZONE_INVALID` | 400 | localDate 非法 / 时区偏移超出 -720..840 |
| `VOCAB_ELAPSED_INVALID` | 400 | elapsedMs 不在 0..86400000 |
| `VOCAB_CATALOG_UNAVAILABLE` | 503 | Lexarbor 5xx/429/超时/网络故障或未配置；**开始学习/发题 503 且不改任何状态，已发出的题目仍可判分** |

## 关键决定

- **选词（IKKT3Y 技术决定）**：新词 = 范围内尚无任何对应卡（键 = normalizedWord + meaningKey，
  含跨书同键）的**单词**；一个单词的未学词义同一天一起出、计数按单词（作答时按"批次内全部
  题目已判分"结算一次）。顺序 = scope 单元顺序（单元范围 = 计划 unitIds 顺序；整书 = 单元号升序）、
  Section（A、B、无）、Lexarbor 返回顺序；整书范围未分配单元的词条排最后。
- **今日复习**：该学生全部到期卡（不限书）按到期时间升序出题；当天打卡只要求**首次生成 PlanDay
  时快照的范围内到期卡**集合复习完（`due_in_scope`/`reviewed_in_scope` 卡键集合，快照后到期/学习
  步骤重现的卡不计入当日要求）。范围外到期词计入 `allDue` 展示、可复习，但不影响打卡。
- **再学一组**：打卡完成后 `mode=extra` 继续取新词（同选词规则，不设每日组数上限），计入
  `new_words_learned` 与进度；次日 PlanDay 目标仍为 `daily_new_words`。
- **计划完成发现归属选词路径**：选词器扫描发现范围内全部单词都已有卡时，刷新 `total_words`
  为当前范围词数并 `MarkCompletedIfAllLearnedAsync`（单条 complete 留痕）。最后一个新词学完时
  不会即时完成计划——完成在下一次 `next`（次日新词或再学一组）触达选词器时被发现；这是为
  避免每次作答都全量扫描词库与保证词库故障时仍可判分的有意取舍。
- **判分与并发**：错/不认识 → Again；对且实际用时（客户端上报与服务端 issuedAt→answeredAt
  取较大值）超过 `SlowAnswerMs` → Hard；否则 Good。attempt 与 issued_question 一对一
  （主键兜底）：并发重复提交第二次整体失败后重读首次结果，卡只更新一次；过期（410）不判分。
- **出题容错**：单元 404/422 → 去掉 `unitId` 用整书重试一次；仍失败或词/词义 404 → 该词义本次
  跳过并记录告警（不计入打卡要求，不卡死当天）。复习题不带 `unitId`（目标卡可能跨书，
  定位信息复用该学生同卡最近一次已发题目的完整bookId/wordId/meaningId，不使用当前计划书ID）。所有请求固定 `sameEntryKind=true`，
  未分类词条由词库侧按单词处理。
- **方向**：新词/再学一组（卡首次出现）固定英译中；复习题两方向随机（服务端掷硬币）。
- **PlanDay 归属**：作答按请求 `localDate` 归属（跨时区/跨零点）；`completedAt` 一旦写入不撤销，
  后续进度仍可计入同日但完成时刻不变。作答路径生成当日行时若词库不可用，退化为空复习快照
  （已发出的题仍可判分；该日范围内复习要求因此缺失，属已知边界）；`today`/`next` 首次生成
  失败则直接 503 且不落任何行。
- **性能取舍**：每次选词从范围头扫描词库分页（跳过已有卡/在途词），扫描在第一个可学单词处
  停止；一个单词的全部词义一次签发后由待答队列复用，词库扫描次数 ≈ 当日学到的单词数。

## 配置

| 键 | 默认 | 说明 |
|---|---|---|
| `VocabularyLearning:SlowAnswerMs` | 8000 | 答对但用时超过该毫秒数评 Hard |
| `VocabularyLearning:QuestionExpiryMinutes` | 30 | 题目有效期（分钟），过期作答 410 |

与 `VocabularyLearning:Fsrs` 相同模式：启动时校验，非法值使启动失败，错误只引用对应配置键。

## 不包含（由后续任务实现，见 IKKT3Y 拆分）

易错词/打卡率统计（IKKT4W；词汇量概览见 [Overview](./Overview.md)）、User Portal 页面（IKKT4X）、拼写/听音题型、
FSRS 参数优化器。无进行中计划的到期复习使用独立入口，见 [FreeReview](./FreeReview.md)，不生成计划日。

## 数据库依赖

- 表 [vocab_plan_day](../../database/tables/vocab_plan_day.md)、
  [vocab_issued_question](../../database/tables/vocab_issued_question.md)、
  [vocab_attempt](../../database/tables/vocab_attempt.md)
  （迁移 `20261011020000_AddVocabularyLearningDaily`，`DatabaseInitializer` 双轨幂等建表）。
- 三张表均随学生级联删除（issued_question 直挂 `student_profile`；plan_day/attempt 经
  plan/question 链式级联）。

## 验证入口

- 领域行为（InMemory）：`Tests/Vocabulary/VocabularyLearningServiceTests.cs`
  （场景：学完当日新词完成/范围内复习要求/范围外到期词、多词义计 1 词、跨书同键、
  再学一组、范围学完 Completed + total_words 刷新、判分映射、重复提交、过期、单元重试、
  跳过、词库故障不改状态、本地日期归属）。
- HTTP 契约（Kestrel）：`Tests/Vocabulary/VocabularyLearningHttpEndpointTests.cs`
  （出题响应不含对错字段的序列化断言、参数校验、404/409/410/503 信封）。
- Lexarbor 客户端与适配器（伪造 HTTP）：`Tests/Vocabulary/LexarborQuestionClientTests.cs`
  （请求形状含 sameEntryKind、404/422/5xx 映射、不泄露响应体、IKKT3Y 排序）。
- PostgreSQL：`Tests/VocabularyDailyPostgresTests.cs`（并发作答只评分一次、并发生成单行、
  级联删除）、`Tests/VocabularyDailyMigrationPostgresTests.cs`（迁移三形态 + Down 只删新表）。
- 需要环境变量 `STUDENT_SCAN_TEST_CONNECTION`（与其他 Student PostgreSQL 套件相同的专用
  PG15 管理员连接串）。
- 真实镜像冒烟：`ghcr.io/philfanzhou/lexarbor` 须含 #239/#240（`edge` 或 ≥0.1.2 版本镜像；
  `latest`/`0.1.1` 不含），完成一天学习与一次复习的端到端核对。
