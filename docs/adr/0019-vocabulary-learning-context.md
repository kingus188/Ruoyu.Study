# ADR-0019：Vocabulary Learning 作为 Student 进程内的独立上下文

Daily date authority is superseded by [ADR-0025](./0025-server-learning-calendar.md): server Beijing dates replace client localDate for current learning and statistics; historical saved dates are preserved.

Question type selection and fill-in-letters generation are superseded by [ADR-0028](./0028-lexarbor-selects-learning-question-types.md): Lexarbor chooses the type for each question (new words only English-to-Chinese, reviews uniformly among the types it can generate) and hides the letters; Student sends the target and a new or review mode, validates and saves the result, and keeps judging, scoring and the rest of the fill-in-letters rules below.

- 状态：Accepted；作业引用、范围必填、日常选词与结束生命周期由 [ADR-0024](./0024-vocabulary-continuous-daily-routine.md) 取代。相关旧内容保留为历史设计背景。
- 日期：2026-10-11
- 上下文：Vocabulary Learning / Learner / Homework / 外部 Lexarbor
- 来源：产品规则与方案由维护者逐项确认，定稿于 [IKKT3Y](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKKT3Y)（背单词训练 tracker，含第 1–19 条产品规则的出处正文）

> Authentication amendment (2026-11-14): [ADR-0027](./0027-vocabulary-notebook-and-lexarbor-submissions.md#lexarbor-business-api-keys) supersedes the anonymous catalog access in decisions 3 and 6 and in the access matrix for API-key-capable Lexarbor. The external catalog and learner data boundary stays as described below.

## 背景

Ruoyu.Study 要让学生背单词：学生自建词汇学习计划并按 FSRS 记忆调度完成每日新词与到期复习，教师可布置背单词打卡作业并查看每个学生的词汇量、记忆阶段分布和易错词。词库由外部开源产品 [Lexarbor](https://github.com/philfanzhou/Lexarbor) 提供——它原是本仓库的 Vocabulary 服务，已按 [ADR-0004](./0004-extract-lexarbor.md) 迁出为通用开源产品，本仓库当前对它没有任何运行时调用，环境中也未部署。

学习数据（计划、记忆状态、作答与判分）放在哪里、上下文如何切分、与 Homework 和 Lexarbor 的边界如何划定，是难以逆转的架构边界选择，需要一份跨上下文决策固定下来；[IKKT3Y](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKKT3Y) 第 1–19 条产品规则是其需求出处（关键项：每个学生同一时间至多一个进行中计划、教师可接管学生计划、学习记录按词义保存按单词统计、FSRS 分阶段、打卡口径只算当日新词加范围内到期复习、Homework 只存 planId、Lexarbor 仅内网匿名调用）。

## 决策

1. **Vocabulary Learning 是独立的 bounded context，代码与数据放在 Student 服务进程内**（`src/services/ruoyu.student/`），不新建微服务。上下文由领域语言和数据主责划分，不与微服务或 Portal 数量机械对应（见 [CONTEXT-MAP](../../CONTEXT-MAP.md)）；Vocabulary Learning 拥有计划、学习记录、FSRS 调度、每日任务、出题编排与判分、统计，术语见 [docs/contexts/vocabulary-learning/CONTEXT.md](../contexts/vocabulary-learning/CONTEXT.md)。
2. **Homework 只保存打卡任务对应的 `planId`**：背单词打卡是 Homework 的一种作业类型（`homework_type='VocabularyPlan'` 的行，含 `plan_id`、`batch_id`、teacherId、studentId），不保存计划参数、进度或打卡统计，也不计算任何统计；Portal 展示时按 `planId` 向 Student 查询。
3. **Lexarbor 作为外部词库产品被消费，不承载任何学生数据**：它只负责词库、公共只读词表、出题与只读发音播放。Student 走内网匿名调用，用部署配置调高公共 API 限流，不新增服务凭据（产品规则第 19 条）；测试环境接入与外部依赖登记由部署任务承担，不在本决策内。
4. **Student 新增对 Lexarbor 的出站依赖**。Lexarbor 不可用时的影响范围只有背单词：开始当日学习与发题返回 503 且不改变任何状态，已发出的题目仍可判分（正确答案与选项快照已存于 Student）；Student 其余能力与 Homework 不受影响。
5. **信任模型沿用 [ADR-0002](./0002-homework-identity-authority.md)**：Student 与 Homework 是受信任的内部服务，不校验用户 JWT。User Portal 从 JWT 解析 Account 后用 `StudentAuthorizationService` 校验 `studentId`；Teacher Portal 校验教师身份、英语学科（`SubjectConstants` 中 3）授权和管辖学生（`IStudentInfoFetcher`），再注入可信 ID。
6. **不新增 SignaCore 运行时耦合**：保持 [ADR-0008](./0008-signacore-identity-trust-migration.md) 第 7 条对 Student 的约束。与 [ADR-0014](./0014-mistake-student-local-service-identity.md) 的 Mistake → Student 本地服务身份不同，本上下文对 Lexarbor 是内网匿名调用，不引入服务身份机制。
7. **与 PD-007 方案 A 一致**：教师侧聚合视图由数据主责服务提供批量查询契约——Portal 按 `planId` 向 Student 批量查询进度与统计，Homework 不做统计代理（见 [pending-decisions.md](../pending-decisions.md) PD-007）。

## 方案取舍

- **新建微服务**：学习数据与 Student 档案强相关（studentId 归属、学生删除联动、BFF 身份注入都已在 Student 边界内），单独的部署单元、数据库、服务发现与监控只为这一项能力引入全量成本，平台当前没有这个粒度的拆分需求。拒绝。
- **放 Lexarbor**：Lexarbor 是通用开源词库产品（ADR-0004），没有学生身份概念，也不应承载任何学习者的私有数据；把学习记录放进去会把数据主责外移到外部产品并形成反向耦合。拒绝。
- **放 Homework**：Homework 拥有的是布置、提交、评审生命周期；计划参数、FSRS 记忆状态与记忆卡是跨作业的长期学习资产，打卡只是对计划的观察。放 Homework 会让它持有学习状态并新增对 Lexarbor 的依赖，违背其上下文边界。拒绝（Homework 只保留 `planId` 引用与批次）。
- **放 Student（选定）**：学生档案、删除联动与身份信任边界（ADR-0002）已由 Student 承担；新增的出站依赖只有 Lexarbor，且其不可用的影响范围被限制在背单词能力内。代价是 Student 服务新增一组数据主责与词汇学习模块，由其内部文档与实现任务另行承载。

## 统一语义模型迁移说明

本 ADR 的「统一语义模型」节自 IKKT3Y 原文迁入，迁入时仅受控调整能力启用阶段的临时指称；其后按 [IKKUVW](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKKUVW) 补全产品规则第14条的独立复习生命周期；再按 [IKLY0I](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKLY0I) 修订产品规则第 12 条的修改权限（维护者 2026-10-15 确认：教师可调整学生自建计划且不转移控制权；学生已有进行中计划时教师只能调整、不能新增），涉及事件表的「教师指派」「教师接管」「修改计划」与端到端场景第 3、15 条；再新增「填字母题型」节（维护者 2026-10-16 确认隐藏规则、判定、评分与手机输入），涉及 IssuedQuestion、Attempt、发题、作答、取发音、复习题型选择、易错统计与端到端场景第 16–21 条；再新增「持续计划」节（维护者 2026-10-24 确认：计划不自动结束、范围可含多本书、学生只能扩大、教师调整即转为教师控制、无任务日不打卡、恢复历史 Completed 计划），取代 IKLY0I 中“教师调整不转移控制权”的部分，涉及产物 Plan/PlanChange/PlanDay、事件表的「修改计划」「结束计划」「最后一个新词学完」与端到端场景第 9、15、22–30 条。迁入后 **本节与术语文件是背单词功能状态规则的唯一权威位置**；后续实现任务若需偏离，必须先修订本 ADR。产品规则第 1–19 条的完整出处保留在 [IKKT3Y](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKKT3Y)。

## 统一语义模型（唯一权威位置）

### 产物

| 产物 | 归属 | 关键字段 | 不变量 |
|---|---|---|---|
| 计划 Plan | Student | id、studentId、scope（有序书段列表，每段为 bookId + 可选 unitIds 有序列表）、dailyNewWords、controller（Student/Teacher）、controllerTeacherId、status（Active/Completed/Ended；Completed 只存在于历史数据，不再新产生）、startDate（学生本地日期）、totalWords（范围内去重单词数，创建或改范围时快照）、version | 每个 studentId 至多一个 Active（数据库部分唯一索引）；scope 至少一段，同一 bookId 至多一段；Completed/Ended 不可再修改，唯一例外是「持续计划」节的历史 Completed 恢复 |
| 计划变更记录 PlanChange | Student | planId、actor（student/teacher+id）、action（create/update/adopt/release/end/complete/reactivate）、时间、前后值 | 只追加；complete 只存在于历史数据；teacherAdjustedAt（该计划最近一次 actor=teacher 且 action=update 的时间，无则 null）是从 PlanChange 派生的只读值，只由 GET plan 的 active 与 GET today 返回，不是新产物或持久化字段（[IKLY0N](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKLY0N)） |
| 记忆卡 Card | Student | studentId、wordKey、meaningKey、FSRS 状态（stability、difficulty、due、reps、lapses、state、lastReviewedAt）、firstLearnedAt、firstLearnedPlanId | (studentId, wordKey, meaningKey) 唯一；wordKey = Lexarbor `lower(trim(word))`，meaningKey = `lower(trim(meaning))`，不含词性 |
| 评分日志 ReviewLog | Student | cardKey、rating、reviewedAt、stateBefore、stateAfter、评分前后 FSRS 值 | 只追加；成功评分与卡更新同次保存；状态为实际输入/结果，新版本首次评分 stateBefore=New；历史缺证据或旧写方不提供时为 NULL，不重建历史 |
| 已发题目 IssuedQuestion | Student | id、studentId、cardKey、wordId、meaningId、bookId、direction（题型：英译中/中译英/填字母）、选择题的选项快照（含选项 ID）与正确选项 ID、填字母题的字母模式与隐藏字母答案、kind（new/review/extra）、planId、issuedAt、expiresAt、answeredAt | 正确答案由 Student 持久化；选择题恰有选项快照与正确选项 ID，填字母题恰有字母模式与答案，二者互斥；未判分题目不含答案，授权学生作答判分后可查看该题正确选项或完整单词；每题至多被判分一次；planId 可空且空时只能是 Review，直接属于 Student |
| 作答 Attempt | Student | issuedQuestionId、结果（correct/wrong/unknown）、所选选项（选择题）或所填字母（填字母题）、用时、answeredAt、FSRS 评分 | 与 IssuedQuestion 一对一 |
| 计划日 PlanDay | Student | planId、localDate、newWordsTarget、newWordsLearned、dailyTasks（新词与补位名单、实际目标、进度与签发题目ID）、dueReviewsInScope（独立复习组）、reviewedInScope、completedAt | (planId, localDate) 唯一；completedAt 一旦写入不撤销；写入条件见「持续计划」节的当日打卡 |
| 背单词作业 | Homework | homework 行 `homework_type='VocabularyPlan'`、`plan_id`、`batch_id`、teacherId、studentId | 不保存计划参数和统计 |

### 事件 × 产物 × 结果

| 事件（入口） | 前置 | 结果 |
|---|---|---|
| 学生建计划（User Portal） | 无 Active 计划 | 新 Plan(controller=Student)；已有 Active → 409，不写 |
| 教师指派（Teacher Portal） | 学生无 Active | 新 Plan(controller=Teacher) → 建 Homework 行引用 planId。学生已有 Active（不论控制方）时不新建、不接管、不覆盖参数、不建 Homework 行，由 Teacher Portal 执行；Student 侧创建遇到已有 Active 仍 409 |
| 教师接管（Student adopt 端点） | 学生已有 Active | Plan.controller 改为 Teacher，记录变更；不新建 Plan。仅为兼容旧调用保留，语义不变，无 Portal 入口 |
| 修改计划 | Active | version 校验后更新，写 PlanChange（actor 为实际修改方）；教师可修改任意进行中计划的全部字段，计划原为 controller=Student 时同次改为 controller=Teacher、controllerTeacherId=该教师；学生对 controller=Student 的计划可改全部字段，对 controller=Teacher 的计划只能扩大范围（见「持续计划」节）或提高 dailyNewWords，任何缩小、调低或重排 403，计划不变 |
| 结束计划 | Active；学生只能结束 controller=Student 的 | status=Ended；这是计划唯一的结束方式 |
| 开始当日学习 | 有 Active 计划 | 生成/读取 PlanDay；按两组当日任务规则挑选并保存新词与范围内到期卡 |
| 无 Active 查询复习 | Student 存在且无 Active | 只读全部到期卡数；存在 Active → 409，不转换成日学习 |
| 无 Active 复习发题 | Student 存在且无 Active | 新或复用 NULL-plan Review 题；无 Plan/PlanDay/PlanChange 写入 |
| 发题 | — | 调 Lexarbor 出题，存 IssuedQuestion，返回不含对错标记的题目；填字母题由 Student 按「填字母题型」节从中译英题生成，只返回释义与字母模式 |
| 作答（含“不认识”） | IssuedQuestion 未判分且未过期 | 写 Attempt，更新 Card 的 FSRS 状态并追加该次评分的实际状态快照日志；同题重复提交返回首次结果，不重复更新；NULL-plan 题跳过全部 PlanDay 与计划进度/打卡操作 |
| 取发音（只读，不改状态） | 已发题目属于该学生；中译英与填字母须已存 AnsweredAt | 单口音临时链接或missing；拒绝/不可用见下文，不写题目、Attempt、Card或PlanDay |
| 最后一个新词学完 | Active | 计划保持 Active，不写 PlanChange；此后每日只有范围内到期复习，学生追加范围后继续学新词 |
| 历史 Completed 恢复（一次性数据迁移） | 学生无 Active | 该学生 updatedAt 最大的 Completed 计划改回 Active，写 reactivate 变更；学生已有 Active 时其 Completed 计划全部保持不变 |
| 再学一组 | 当天打卡已完成 | 开始或恢复有限批次，每批按开始时 dailyNewWords 选新词；完成后停止，再显式开始下一批；计入真实新词进度，不另增打卡 |
| Lexarbor 中词义被删 | — | 不再进入选词和计划总数；Card 与历史作答保留，已掌握仍计入词汇量 |
| Lexarbor 中释义文字被改 | — | meaningKey 变化，视为新词义 |
| 学生被删除 | — | 本上下文数据随 Student 删除；Homework 行保留，Portal 显示“计划不存在” |

### 持续计划

维护者 2026-10-24 确认。计划是持续的学习任务：新词学完后不结束，每天按 FSRS 给出范围内到期复习，只有「结束计划」能使其结束。本节是 Active 计划生命周期、范围扩大、当日打卡与历史 Completed 恢复的唯一规则。

**范围与扩大**：scope 是有序书段列表；新词按书段顺序挑选，段内按所选单元顺序，未选单元的书段按书内顺序；已有对应 Card 的单词（含跨书同键）照旧跳过。totalWords 是全部书段去重后的单词数，同一单词出现在多本书中只计一次。扩大只有三种：在末尾追加一个尚未出现的书段；在已选单元的书段末尾追加单元；把已选单元的书段改为整本书（之后按书内顺序继续，已学单词自动跳过）。删除书段或单元、把整本书改为部分单元、换书、调整已有书段或单元的顺序都不是扩大。一次修改可以包含多项扩大，也可以同时提高 dailyNewWords；只要其中一项不是扩大或调高，学生的整次修改 403。教师不受此限制。

**控制权**：教师修改 controller=Student 的计划时，计划同次转为 controller=Teacher、controllerTeacherId=该教师，不建 Homework 行；已是 Teacher 控制的计划被其他教师修改时 controllerTeacherId 不变。转为教师控制后，学生只能扩大或调高，不能结束；教师可以经撤销指派（release）把控制权交还学生。

**当日任务与打卡（维护者 2026-10-26 确认，取代此前无上限复习规则）**：以首次安排当天任务时的 dailyNewWords 快照 N 为两组独立的数量上限，按不同单词计数；同一词的多个到期词义可能对应多道题，需要完成该组中所选的全部词义。

- 今日学习：优先安排最多 N 个范围内新词，缺口由范围内已到期的旧词补位。
- 今日复习：另外安排最多 N 个范围内已到期旧词。先给本组预留旧词，再用剩余旧词补今日学习；两组的旧词按 wordKey 去重，互不重叠，也不与当日所选新词重叠。
- 到期旧词按到期时间升序选择，同一词的多个到期词义归入同组。新词学完时，两组各安排最多 N 个不同旧词；例如 N=20、只剩3个新词且旧词充足，今日学习为3新+17旧，今日复习仍为20旧。
- 任务不足时按实际可用数量安排，不用未到期词凑数。当天两组至少有一项实际任务且均作答完成才写 completedAt；错误、不认识仍计作答完成。补位复习不增加 newWordsLearned、Learning Progress 或首次学习来源。
- 首次 today 或成功 next 保存当天名单；当天新到期、再次到期、计划范围或每日数量变化均不追加必做任务，下一天重新安排。内容已删除、缺少定位或无法出题的目标可从该日要求移除，保留卡与历史。当天范围扩大后仍可在已打卡时自愿再学一组新词。
- 全部到期数量只是积压展示；两组完成后常规出题停止。未选中的卡保留真实 FSRS 到期时间，后续分批安排；自由复习仍仅适用于无 Active 计划。
- 无任务日不自动打卡，打卡率分母保持经过天数。completedAt 一旦写入不撤销；历史已打卡日保留旧事实。未打卡旧日首次访问时建立新名单，保留已学新词数量及所选旧词的真实已复习记录，独立组和补位组均承接已有完成事实；超额已复习记录保留。词库不可用时延迟转换并继续保存旧题的真实作答，恢复后再建立完整名单。


**继续学习批次（维护者 2026-10-26 确认）**：当天打卡后，继续学习按开始本批时的 dailyNewWords=N 分批，每批最多 N 个不同新词；不足 N 时以实际剩余词数为目标，学完即结束，不用旧词补位。仍只对尚无对应记忆卡的词义出新词题，查询学生全部历史计划/日期的卡，跨书同键也跳过；历史已学词仅在安排复习时出现，不重新计为新词。

批次保存词库定位、目标、已学单词集合、待答题与完成时刻，词的多个未学词义均作答后才完成一个词。退出、刷新、换设备可恢复同批；跨日后，在当天打卡完成时仍可继续未完成批次，次日每日学习中对同一批词的真实新词作答也推进原批进度，各日已学数量按实际作答日期分别保存。改每日数量只影响新批次，已有批次不重排。正确、错误或不认识沿用现行计数规则。

显式开始下一批使用新的请求ID；同一请求ID及并发恢复请求始终指向原批，重复/迟到请求不会意外开新批。没有新请求ID的旧调用允许开始首批或恢复未完成批次，已完成后只返回本批完成。批次完成不改当天 completedAt、不增加第二次打卡；之前的无限加学记录保留原计数，不编造历史批次。旧已打卡日需要首次加学时，仅补批次容器并保留原日完成口径。


**进度与展示**：Learning Progress 达到 100% 只表示当前范围新词已学完，计划仍在进行；Portal 对此显示“新词已学完 · 复习中”，不显示“已完成”。追加范围后 totalWords 刷新，进度随之下降。只有历史 Completed 计划显示“已完成”。

**历史 Completed 恢复**：上线时一次性执行。学生没有 Active 计划，且其最近一个已结束计划（Completed/Ended 中 updatedAt 最大者）为 Completed 时，把该计划改回 Active，写一条 reactivate 变更。迁移不能访问词库，totalWords 保留完成时的快照（完成时已按当时范围刷新），由每日学习下次发现范围内已无可学新词时按当前范围刷新。最近一个已结束计划为 Ended 时不恢复，学生已有 Active 时不改动任何 Completed 计划。被恢复计划的打卡率分母扣除空档：从最后一次 complete 变更所在本地日的次日，到 reactivate 所在本地日的前一日。

**上线与兼容**：沿用「填字母题型」节的升级顺序：停旧写方与学习流量，完整备份 Student 数据库，升级全部 Student 实例并完成迁移，再部署兼容的 Portal 后端与前端，最后恢复流量；旧 Student 二进制不能与多书段范围混跑。迁移把每个既有计划的 bookId + unitIds 原样转为单书段 scope，不改变已学单词、Card、PlanDay、作答与 Homework 行。计划接口新增书段列表，原 bookId/unitIds 字段继续返回第一个书段，以兼容未升级的消费方；多书段计划的完整范围只能从书段列表读取。

**方案取舍**：只让教师换书或允许学生在新词学完后换书，都会让已学书的复习退出当前计划的打卡，与“复习一直是任务”的目标不符，选多书段范围；教师调整后保留学生控制、另加“只增不减”标记，会让控制方之外多出一个权限概念，选转为教师控制；无任务日自动打卡会让学完新词的学生打卡率虚高，不计入分母则要修改打卡率口径，选“不追加即未打卡”并提示追加；已完成计划全部保留为历史会让这些学生没有每日复习任务，选恢复最近一个。

### 入口 × 外部输入 / 敏感值 × 信任边界

| 入口 | 外部输入 | 信任处理 |
|---|---|---|
| User Portal → Student | studentId、时区偏移、选项选择、用时 | studentId 由 BFF 校验后注入；时区偏移沿用 Homework 的 -720～+840 分钟范围；用时只作评分参考，服务端以 issuedAt/answeredAt 兜底 |
| Teacher Portal → Student/Homework | teacherId、studentId、计划参数 | teacherId 来自 JWT；英语学科与管辖学生校验后注入 |
| Student → Lexarbor | 词库内容、单口音发音播放 | 内网匿名；内容可变（删/改），按上表处理；Lexarbor 不可用时开始学习/发题返回 503，不改状态 |
| 正确答案 | — | 只存 IssuedQuestion；发题与未判分响应不返回答案，仅向已校验归属的学生返回其已判分作答的正确选项 |

原 [IKKT4X](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKKT4X) 的做题目标要求“作答后显示正确答案”，[IKKT4V](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKKT4V) 的判分契约据此返回正确选项。本表限定禁泄露的阶段为发题与未判分响应；答后展示仍以账户关联与题目归属校验为前提。

### 独立复习生命周期与边界

独立复习只对已存在且到期的卡出题，不获取新词、不创建替代计划或 session。NULL-plan Review Question → Attempt 直接属于 Student；非NULL Question 保留计划级联，删除其他计划不删除自由题。自由待答队列按 student、kind、NULL-plan 隔离；Active 每日队列另受当前计划及当天所选卡键约束；题目签发后创建新计划也不能将自由题归到新计划。

Active 与自由复习使用该学生同卡键最新签发快照的完整 bookId/wordId/meaningId（签发时刻倒序、题目ID倒序），不用当前计划的书替换历史书。复习在英译中、中译英、填字母三种题型间等概率随机（不满足填字母条件的词义只在两方向间随机），sameEntryKind=true、无 unitId。自由复习按到期时刻与两列精确卡键分页扫描全部到期卡；Active 每日出题只消费当天两组名单。同次扫描固定 now、每批游标前进并传播取消；缺定位或词库404/422跳过且保留卡与历史。自由复习的无到期与到期但全不可出题有不同 done 原因，Active 则返回对应每日组完成原因；503/429/网络/超时返回固定503，签发写入前不改变状态。

An answer commits the Attempt, AnsweredAt, FSRS card, review log and any applicable daily or extra-batch progress in one Student database transaction. A failure before commit rolls back all of those writes. Retry returns the first committed result or submits the answer again if the earlier transaction rolled back. Answers to a student's new-word meanings settle in sequence so the last answer can count the word even when concurrent requests cross a date boundary. Optimistic write conflicts retry the work from fresh database state. Distinct review questions on the same card can be rated in either order.

NULL题产生后旧 Student 二进制不能安全读取这些行。先停旧写方、备份、升级 schema 与全部 Student 实例，确认新版本后才允许 Portal 消费新入口；混跑不兼容。停入口可保留新服务/schema/历史；Down 无 NULL 时才可恢复 NOT NULL，有 NULL 固定失败并保全数据，不允许静默删除题/作答以回退。具体维护顺序见 [Student 部署](https://github.com/philfanzhou/Studia/blob/main/docs/development/Deployment.md#自由复习升级与回退)。

### 易错词与可验证历史

维护者补充决定来源：[IKKUIY 评论 51523083](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKKUIY#note_51523083)：只统计真实记录，并显示覆盖起点及“历史数据不足”。

易错以学生与精确词/词义键计，包含全部历史计划、跨书同键和短语。请求捕获一次 UTC 时刻，默认观察首尾包含的近30天，未来记录不计。真实 Attempt 与 IssuedQuestion 一对一关联统计全部题型作答；Wrong/Unknown 都是错误，不从评分反推答案。默认作答≥3且错误率≥40%，或真实 Review→Relearning≥2 即符合条件；阈值可配置。按该词义当前 FSRS 阶段为 Mastered 时移出；不同词义互不替代。排序为总错误率降序（无作答最后）、错误次数降序、词键与词义键 ordinal 升序，判定后分页。

遗忘只认可评分日志实际 stateBefore=Review/stateAfter=Relearning。缺任一状态或超出 before 0..3 / after 1..3 均未知，不按 Again、累计 lapses、当前状态、当前调度配置或迁移日期推断。Historical records can lack a matching scoring log. Statistics count recorded attempts and recorded transitions independently without inferring missing history.

对学生全集及每个卡分别计算：截至请求时刻最后未知日志为 U；状态覆盖起点是严格晚于 U 的第一条有效日志，无未知时取第一条有效日志，无有效后续记录则为空。同一时刻未知优先；滚动发布后新 NULL 可重新产生缺口。起点为空、晚于窗口起点或窗口内仍有未知日志，即“历史数据不足”。全局覆盖包含未入选、已掌握及未分页返回的卡；无卡/无记录也是不足。未来未知不影响当前请求。作答覆盖起点独立取第一条已保存真实作答，不代替状态覆盖。

始终报告已记录真实遗忘次数，它是肯定依据：即使不足，真实两次也可入选。只有该卡窗口历史完整才报告完整遗忘总数，否则总数为空，不能将未知当零或据未知入选。覆盖仅描述已保存记录，不证明没有未记录事件，不足可能漏掉缺失历史才达到阈值的卡。

统计单词与释义可从最近已保存题目快照展示（签发时刻、题目 ID 稳定选取），没有或损坏时以键回退并明确标记；无需词库在线。学习统计明确允许显示释义文本，仍不返回正确选项 ID、选项数组、选择 ID 或对错标记，也不放宽未作答题目响应的答案保护。所有统计数据库事实在同一只读快照，Portal 先校验学生归属后调用。

### 填字母题型

> Superseded in part by [ADR-0028](./0028-lexarbor-selects-learning-question-types.md): the timing ("出现时机") and generation ("生成") paragraphs and the first rejected option below. Lexarbor now chooses the type and hides the letters; the remaining rules of this section still apply.

维护者 2026-10-16 确认。填字母题考查拼写回忆：题干为所问中文释义，展示单词并隐藏部分字母，学生逐个填入隐藏字母或选择“不认识”。它是 IssuedQuestion 的第三种 direction，与英译中、中译英并列，沿用同一套签发、过期、判分一次、FSRS 记分和计划日规则。

**出现时机**：新词与再学一组的首题仍只用英译中；复习（含自由复习）在三种题型间等概率随机。不满足下述条件的词义只在两方向间随机，不因此跳过该卡。

**生成**：Student 以 `chineseToEnglish=true` 调用既有 Lexarbor 出题接口，取题干释义和正确选项的单词文本，丢弃其他选项；Lexarbor 不新增接口。字母指 Unicode 字母；空格、连字符、撇号及其他非字母字符始终显示，不成为空格位。以空格和连字符分段，每段第一个字母始终显示。隐藏数 = 字母总数 × 40% 四舍五入，至少 1，且不超过可隐藏字母数；在可隐藏字母中均匀随机选取，每次签发重新选取并与题目一起保存，复用待答题时不重新生成。字母总数小于 3 或没有可隐藏字母的词义不满足条件。

**答案保护**：发题响应只含释义与字母模式（已显示字符与空格位），不含隐藏字母、完整单词或词库 wordId；隐藏字母只存于 IssuedQuestion。判分后才向已校验归属的学生返回完整单词。

**判定**：提交必须恰好为每个空格位提供一个字母，否则为请求错误，不判分、不写 Attempt。每个字母与答案在不区分大小写（文化无关）比较下全部相等为 Correct，任一不等为 Wrong；不接受拼写变体（如英美拼写）。“不认识”为 Unknown。Attempt 保存所填字母原文。

**评分**：Correct 且实际用时超过填字母专用慢答阈值为 Hard，否则 Good；阈值为独立配置（默认 15000 毫秒），不复用选择题的 `SlowAnswerMs`；Wrong 与 Unknown 为 Again。用时取值规则与选择题相同。

**发音与统计**：发音授权与中译英相同，判分前锁定，避免读音泄露拼写。易错词按词义与题型统计，填字母作答计入错误率；Portal 统计展示需能区分三种题型。

**手机输入**：每个空格位一个字母输入框，嵌在单词中；输入一个字母自动跳到下一个空格位，退格回到上一个；关闭自动纠正与自动大写。按钮与输入形态不是服务端授权，判定只以服务端规则为准。

**上线与回退**：The maintainer's 2026-10-17 decision in [IKMDZC](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKMDZC) supersedes the 2026-10-16 default-off rollout decision. Upgrading Student automatically enables eligible three-way review issuance; there is no enable/disable switch. The removed `VocabularyLearning:FillLettersEnabled` key, including a legacy false value, is ignored. Startup applies pending EF migrations and converges the FillLetters schema through the existing initializer, independently of learning configuration.

Old Student binaries cannot safely read direction 3 and must not run alongside upgraded issuance. Stop review traffic and old writers, back up the complete Student database, deploy compatible User/Teacher backends and User UI before restoring review traffic, upgrade all Student instances and let startup migration finish successfully, then resume learning. Compatible consumers are already implemented; actual deployment and phone acceptance remain with [IKMCXG](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKMCXG). Saved pending patterns are reused without regeneration; existing questions remain judgeable and retain their audio guard and statistics. Repeated initialization preserves answered/expired history. Emergency suspension uses existing traffic/service operations, with no replacement feature switch. Rollback must retain direction-3-capable readers/judgers or use a verified complete backup during maintenance; an arbitrary pre-FillLetters binary is unsafe. Down refuses while direction-3 questions exist and preserves their data; never delete learning history to permit downgrade.

**方案取舍**：由 Lexarbor 新增填字母出题接口需要外部仓库变更，而既有中译英题已提供释义与正确单词，拒绝；只提供一个整词输入框会让学生误改已显示字母、判定口径变复杂，拒绝；隐藏全部字母（整词拼写）难度跳跃过大，作为后续可能的独立题型，不在本节范围。

### 题目发音（只读）

取发音只接受已保存的题目，由Student校验studentId归属；无题与他人题均404，不泄露存在性。
英译中允许未答、已答、过期题；中译英与填字母只看读取时已存AnsweredAt，未答包括过期均409且零词库调用。
A committed Correct, Wrong or Unknown answer unlocks pronunciation, including for free-review questions.
与作答并发时观察未答返回409，提交后重试解锁，无新事务或跨请求锁。

用已存wordId/bookId/meaningId和一个合法locale匿名调用Lexarbor。合法单条ready/stale→四字段临时响应；
合法missing或目标404→missing；其他上游状态、错误信封、非法字段/条目/口音、非JSON和网络/超时→固定503。
请求取消在查题、HTTP或读正文阶段传播。所有路径只读，不写题目、Attempt、Card、PlanDay，不影响其他学习功能。
详细接口、校验和错误码唯一记录在 [DailyLearning](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/DailyLearning.md#题目发音)。

敏感值：Lexarbor以S3配置签名→Student仅接受HTTP(S) URL→BFF四字段白名单→当前授权浏览器媒体请求。
不记录URL到异常/日志，不缓存/持久化/storage/埋点；Student不抓取URL，BFF不代理音频下载，媒体请求不带BFF凭据。
链接到期前持有者可下载，签出后不能撤销；Lexarbor已知ID的内网匿名直取仍受部署边界约束。
BFF先验证账户关联、注入可信studentId。按钮隐藏不是服务端授权。前端每次手动点击只请求一个口音，
ready/stale播放、missing/失败提示，不自动播放；新点击、换题、切学生、退出和卸载取消旧请求与播放器，
迟到结果/媒体事件不播放、不恢复提示，不撤销已提交学习事实。

没有新表、迁移、配置或功能开关。Student内部接口单独上线不启用学生按钮；Student先、Portal后部署，
Lexarbor音频存储和真实手机播放另行验收，不能由受控fixtures替代。

### 能力启用阶段

词汇学习能力对用户可见以兼容 User Portal 入口上线为准，不另设功能开关。填字母随 Student 版本升级自动参与符合条件的复习；上线顺序与回退限制统一见[「填字母题型」节的上线与回退规则](#填字母题型)。Lexarbor 新接口为向后兼容的新增。

### 端到端场景（唯一结果）

1. 成功：学生选书建计划（每日 20）→ 当天学完 20 个新词 → 范围内无到期复习 → PlanDay.completedAt 写入，打卡率 1/1。
2. 并发建计划：两请求同时建 → 部分唯一索引使其一成功，另一 409。
3. 教师与学生同时修改同一计划 → version 冲突的一方收到 409，重试后按 controller 判断权限。
4. 重复提交作答（双击/重试）→ 第二次返回第一次的判分结果，Card 只更新一次。
5. 学习中途关闭页面 → 已答题已持久化，未答题过期；当天未完成，次日计划顺延。
6. Lexarbor 不可用 → 开始学习/发题 503，无状态变化；已发出的题仍可判分。
7. 发题后词义被删 → 仍按已存答案判分并更新 Card。
8. 学生想调低教师计划每日数量 → 403，计划不变。
9. 最后一个新词学完 → 计划保持 Active；当天范围内到期复习完成即打卡；之后每天按两组上限分批复习范围内到期词；Homework 行展示“新词已学完 · 复习中”（由 Portal 按 planId 查询）；学生不能新建第二个计划，要学新内容就追加范围。
10. 学生跨时区或跨零点作答 → 有计划题以请求本地日期归属 PlanDay，不回溯修改已完成的日；自由题仅保存作答本地日期事实。
11. book-A 卡到期 → 结束计划 → 独立复习 → NULL题和真实作答/评分，无计划日或打卡；其后建立book-B也不改变旧题NULL关联。
12. book-B进行中复习旧book-A卡 → 出站完整目标仍是最新book-A快照；范围外复习不影响book-B打卡。
13. 前100张到期卡无定位或词义删除、第101张有效 → 分页继续，签发有效题；全不可定位 → done/no-reviewable-due-cards，保留历史。
14. 自由题双击/并发作答 → 一条Attempt、一次成功评分；Attempt已提交后取消 → 保留真实Attempt而不伪造日志。
15. 教师修改学生自建计划（换书与单元）→ 重算 totalWords，controller 同次改为 Teacher、controllerTeacherId 为该教师，写一条教师 update 变更，不建 Homework 行；学生想改回原书 → 403，计划不变；学生结束该计划 → 403。
16. 升级 Student 后，符合条件的复习抽到填字母，单词 explode → 题干为释义、模式如 `e x _ l _ d _`（7 个字母隐藏 3 个，首字母显示）；学生填 `P O E` → Correct，返回完整单词，按专用阈值评 Good 或 Hard。
17. 填字母任一字母错误 → Wrong、评 Again；只填部分空格位 → 请求错误，题目仍待答，不写 Attempt。
18. 抽到填字母但词义为 `go`（不足 3 个字母）→ 改在英译中、中译英间随机出题，卡正常复习。
19. 填字母题判分前取发音 → 409，零词库调用；判分后（含 Wrong/Unknown）可听。
20. 已存在填字母题时尝试回退 schema → Down 固定失败，题目与作答保留。
21. 升级时未配置填字母开关或遗留值为 false → 符合条件的复习仍在三题型间等概率随机；已有待答填字母题复用原模式并正常判分，重复初始化不改写已答或过期历史。
22. 教师计划为 book-A 第 1–2 单元，学生追加第 3 单元并追加 book-B 整本书 → 成功，scope 为 [book-A 第 1、2、3 单元, book-B 整本书]，totalWords 按两本书去重重算；book-A 的到期卡继续计入当天打卡。
23. 学生在教师计划上删除 book-A 第 2 单元，或同时追加 book-B 又删除第 2 单元 → 整次 403，计划不变；学生在自建且未被教师调整的计划上做同样的修改 → 成功。
24. 每日 20 个、范围只剩 3 个新词 → 学完 3 个且范围内到期复习完成 → 当天打卡；之后范围内无可学新词。
25. 新词已学完、当天没有范围内到期复习 → 不打卡，学习页提示追加范围；学生追加 book-B → 当日名单保持不变，次日按新范围安排；无任务当日计为未打卡。
26. 新词已学完、当天有 5 张范围内到期卡 → 复习完 5 张即打卡，不要求新词。
27. 上线迁移：学生 S1 最近一个已结束计划为 Completed 且无 Active → 恢复为 Active 并写 reactivate；S2 已有 Active，另有 Completed 计划 → 都不变；S3 先 Completed 后又结束了另一个计划（Ended 更晚）→ 不恢复。
28. S1 的计划于 10-01 complete、10-25 reactivate → 打卡率分母扣除 10-02 至 10-24 共 23 天，complete 当天与 reactivate 当天仍计入。
29. 被恢复的计划带教师作业行 → Homework 行不变，Portal 展示从“已完成”变为进行中；教师可照常修改、结束或撤销指派。
30. 未升级的消费方读取多书段计划 → bookId/unitIds 返回第一个书段，不报错；完整范围只在书段列表中。

## 后果

- 状态规则只有一处权威来源（本 ADR 的语义模型节 + [术语文件](../contexts/vocabulary-learning/CONTEXT.md)）；IKKT3Y 不再保留模型副本。
- Student 服务新增 Vocabulary Learning 数据主责（计划、记忆卡、作答、计划日）与 Lexarbor 出站依赖；部署需保证内网可达 Lexarbor 并按第 3 条调高限流（部署接入与 `PROJECT.md` 登记由部署任务承担，不在本变更内）。
- Lexarbor 内容可变的语义被固定：词义删除后不再进入选词与计划总数、Card 与历史作答保留；释义文字变化使 meaningKey 改变、视为新词义。
- 学生被删除时本上下文数据随 Student 删除；Homework 行保留，Portal 按 `planId` 查询时显示“计划不存在”。
- 本决定是文档定稿，不代表任何能力已实现或已启用；原有词汇学习能力的可见性以 User Portal 入口上线为准，不设功能开关；填字母题型按[「填字母题型」节的上线与回退规则](#填字母题型)启用。
