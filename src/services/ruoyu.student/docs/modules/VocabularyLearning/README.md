# VocabularyLearning — 词汇学习记忆卡与 FSRS 调度核心

> 状态规则的唯一权威位置是 [ADR-0019 统一语义模型](../../../../../../docs/adr/0019-vocabulary-learning-context.md)（自 tracker
> [IKKT3Y](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKKT3Y) 迁入）；术语见
> [docs/contexts/vocabulary-learning/CONTEXT.md](../../../../../../docs/contexts/vocabulary-learning/CONTEXT.md)。
> 本模块文档不复制状态规则。

## 功能与一句话概括

为 Vocabulary Learning 上下文提供记忆卡存储与 FSRS-6 自适应复习调度核心（IKKT4S）：同一词义的每次评分在一个事务内推进卡的稳定性/难度/到期时间，并追加一行评分日志，包含该次调度的实际输入/结果状态。历史或旧写方缺状态的日志保留 NULL，迁移不补猜测值；详见[日志表](../../database/tables/vocab_review_log.md)。

[FreeReview](./FreeReview.md) 提供无进行中计划的到期复习。
[Overview](./Overview.md) 提供只读词汇量、阶段、到期卡与当前计划概览。
[ErrorProne](./ErrorProne.md) 提供只读易错词义与真实历史覆盖统计。
[WordList](./WordList.md) lists the mastered words and due meanings behind those counts, read-only.
[PlanStats](./PlanStats.md) 提供只读批量计划进度、打卡率与其他计划已学词统计。
[CheckIns](./CheckIns.md) 提供只读打卡日历：逐日打卡状态、累计打卡天数与连续打卡天数。
[Notebook](./Notebook.md) 提供学生生词本：引用或投稿 Lexarbor 释义，生词优先作为当日新词（ADR-0027）。

## 范围

包含：

- 表 [`vocab_memory_card`](../../database/tables/vocab_memory_card.md)、[`vocab_review_log`](../../database/tables/vocab_review_log.md)（迁移 `20261011000000_AddVocabularyLearningCards`，`DatabaseInitializer` 双轨幂等建表）。
- Domain：`FsrsScheduler`（FSRS-6 纯函数，21 个默认权重，不启用 fuzz）、`VocabularyMemoryService`（`RecordAsync` / `GetDueAsync` / `GetStage`）。
- 配置节 `VocabularyLearning:Fsrs`：`DesiredRetention`（默认 0.9）、`FamiliarThresholdDays`（默认 7）、`MasteredThresholdDays`（默认 21）、`LearningStepsMinutes`（默认 [1, 10]）、`RelearningStepsMinutes`（默认 [10]）、`MaximumIntervalDays`（默认 36500）。启动时校验，非法值使启动失败，错误只引用对应配置键。

不包含（由后续任务实现，见 IKKT3Y 任务拆分）：HTTP 接口、词汇学习计划（见 [VocabularyPlan](./VocabularyPlan.md)，IKKT4U）、每日新词与复习编排、出题与判分（见 [DailyLearning](./DailyLearning.md)，IKKT4V）、统计查询、FSRS 参数优化器。

## 关键决定

- **不引入 NuGet FSRS 包**：FSRS.Core / Fsrs.Sharp / FsrsSharp 均为小型社区包（AGENTS.md §7 新增依赖须先确认必要性），在 Domain 内自行实现 FSRS-6 公式。
- **评分只有 Again/Hard/Good**：`ReviewRating.Easy` 保留枚举值但 `VocabularyMemoryService.RecordAsync` 拒绝（IKKT3Y 技术决定：不使用 Easy）。
- **并发不丢更新**：同一卡并发评分用 `version` 乐观并发；冲突自动重试一次，再冲突抛 `MemoryCardConflictException`；卡更新与日志追加在同一保存事务内。
- **卡键不做本地规范化**：`wordKey`/`meaningKey` 由调用方传入 Lexarbor 的 `normalizedWord`/`meaningKey` 原值，避免两套规范化规则。

## FSRS 参考实现与对照测试

调度公式逐式对齐 **py-fsrs 6.3.2**（MIT，open-spaced-repetition/py-fsrs，FSRS-6 / 21 权重）。
固定输入输出对照数据（60 组：新卡依次 Good/Good/Again/Hard、跨天间隔、同日短期、遗忘重学等）
提交于 `src/Tests/Vocabulary/FsrsReference/fsrs_vectors.json`，测试容差 1e-6。

重新生成（需要 Python ≥ 3.10）：

```bash
python3 -m venv .venv && .venv/bin/pip install fsrs==6.3.2
.venv/bin/python src/Tests/Vocabulary/FsrsReference/generate_fsrs_vectors.py > src/Tests/Vocabulary/FsrsReference/fsrs_vectors.json
```

## 数据库依赖

- 依赖 `student_profile(id)`（学生级联删除先例沿用 `student_open_subjects`）。
- 表结构详见 [database/tables/vocab_memory_card.md](../../database/tables/vocab_memory_card.md)、
  [database/tables/vocab_review_log.md](../../database/tables/vocab_review_log.md)。

## 验证入口

- FSRS 对照：`Tests/Vocabulary/FsrsSchedulerTests.cs`（60 组参考数据 + 新卡/遗忘/Hard≤Good 行为）。
- 领域行为：`Tests/Vocabulary/VocabularyMemoryServiceTests.cs`、`Tests/Vocabulary/VocabularyFsrsOptionsTests.cs`。
- PostgreSQL：`Tests/VocabularyMemoryPostgresTests.cs`（建卡/追加日志/并发/二次冲突/级联删除/取消/到期查询）、
  `Tests/VocabularyReviewStateMigrationPostgresTests.cs`（状态快照升级/旧写方/缺列修复/受控 Down）、
  `Tests/VocabularyMigrationPostgresTests.cs`（迁移三形态结构一致 + Down 只删新表）。
- 需要环境变量 `STUDENT_SCAN_TEST_CONNECTION`（与其他 Student PostgreSQL 套件相同的专用 PG15 管理员连接串）。

The Student implementation serves local learners during the [Lexarbor handoff](../../development/LearningHandoff.md). Each transferred learner uses the same Portal contract and their complete existing history.
