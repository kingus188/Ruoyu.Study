# vocab_plan_day — 计划日表

## 基本信息

- 表名：`vocab_plan_day`
- 所属数据库：`ruoyu_study_student`
- 实体类：`VocabPlanDayEntity`
- 模块：[DailyLearning](../../modules/VocabularyLearning/DailyLearning.md)
- 状态规则权威：[ADR-0019 统一语义模型](../../../../../../docs/adr/0019-vocabulary-learning-context.md)（PlanDay / Check-in Day；术语见 [contexts/vocabulary-learning/CONTEXT.md](../../../../../../docs/contexts/vocabulary-learning/CONTEXT.md)）

## 字段定义

| 字段 | 类型 | 约束 | 说明 |
|------|------|------|------|
| plan_id | UUID | NOT NULL, PK, 外键 | 计划 ID → `vocab_plan(id)` ON DELETE CASCADE |
| local_date | DATE | NOT NULL, PK | 学生本地日期（作答/请求携带，PlanDay 归属口径） |
| new_words_target | INT | NOT NULL | 当日新词目标（= 生成时的 daily_new_words，含跨零点生成的次日行） |
| new_words_learned | INT | NOT NULL | 当日已学新词数（按单词计，含再学一组） |
| due_in_scope | TEXT | NOT NULL | 当日首次生成时快照的范围内到期卡键集合（JSON：`[{"w":wordKey,"m":meaningKey}]`） |
| reviewed_in_scope | TEXT | NOT NULL | 当日已复习的范围内卡键集合（JSON，只增） |
| completed_at | TIMESTAMPTZ | NULL | 完成当日要求的时刻（条件见下）；**一旦写入不撤销** |
| new_words_exhausted | BOOLEAN | NOT NULL DEFAULT false | 当日已观察到范围内没有可学新词；计划范围变化时清除（含已打卡的日，`completed_at` 不变） |
| version | INT | NOT NULL | 乐观并发版本号 |
| created_at | TIMESTAMPTZ | NOT NULL | 创建时间（UTC） |
| updated_at | TIMESTAMPTZ | NOT NULL | 最近修改时间（UTC） |

## 索引

| 索引名 | 字段 | 类型 | 说明 |
|--------|------|------|------|
| PK_vocab_plan_day | (plan_id, local_date) | 主键 | (plan, local_date) 唯一兜底；plan_id 前缀查询同被覆盖 |

## 约束

- 外键：`plan_id` → `vocab_plan(id)` ON DELETE CASCADE（学生删除经计划链式级联删除）

## 业务规则

- 当天打卡 = 当日至少有一项任务（`new_words_learned >= 1` 或 `due_in_scope` 非空）且新词完成（`new_words_learned >= new_words_target` 或 `new_words_exhausted`）且 `reviewed_in_scope ⊇ due_in_scope`（ADR-0019「持续计划」）
- 首次生成由 `today`/作答路径完成；`questions/next` 通常只读不生成（词库故障时 503 不留行），只有选词发现范围已无新词需要写 `new_words_exhausted` 且当日行不存在时才生成
- `new_words_exhausted` 在生成时按“范围内每个卡键都已有卡”取值；计划范围变化时与计划更新同一事务清除该计划所有日（含已打卡的日）的标记并递增其 version；`completed_at` 不变，已打卡的日追加范围后可再学一组
- 作答路径生成当日行时词库不可用退化为空复习快照（已发题目仍可判分，已知边界）
- 并发增量（新词计数、复习集合并集）由 version 乐观并发 + 重读重放保护

## 迁移

- 创建：`20261011020000_AddVocabularyLearningDaily`（见 [migrations.md](../migrations.md)）
- `new_words_exhausted`：`20261024000000_AddVocabularyContinuousPlans`
