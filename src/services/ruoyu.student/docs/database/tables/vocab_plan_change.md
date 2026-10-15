# vocab_plan_change — 词汇学习计划变更记录表（只追加）

## 基本信息

- 表名：`vocab_plan_change`
- 所属数据库：`ruoyu_study_student`
- 实体类：`VocabPlanChangeEntity`
- 模块：[VocabularyPlan](../../modules/VocabularyLearning/VocabularyPlan.md)
- 状态规则权威：[ADR-0019 统一语义模型](../../../../../../docs/adr/0019-vocabulary-learning-context.md)

## 字段定义

| 字段 | 类型 | 约束 | 说明 |
|------|------|------|------|
| id | UUID | NOT NULL, PK | 变更记录 ID（应用生成） |
| plan_id | UUID | NOT NULL, 外键 | 计划 ID → `vocab_plan(id)` ON DELETE CASCADE |
| actor_type | SMALLINT | NOT NULL | 操作主体：1=student（计划归属学生）、2=teacher |
| actor_teacher_id | UUID | NULL | actor=teacher 时的教师 ID |
| action | TEXT | NOT NULL | 动作：create / update / adopt / release / end / complete |
| before_values | TEXT | NULL | 变更前关键字段快照（JSON：bookId、unitIds、dailyNewWords、controller、controllerTeacherId、status、totalWords）；create 时 NULL |
| after_values | TEXT | NULL | 变更后关键字段快照（JSON，同上） |
| created_at | TIMESTAMPTZ | NOT NULL | 变更时间（UTC） |

## 索引

| 索引名 | 字段 | 类型 | 说明 |
|--------|------|------|------|
| PK_vocab_plan_change | (id) | 主键 | 记录唯一 |
| IX_vocab_plan_change_plan_id_created_at | (plan_id, created_at) | B-tree | 按计划回放变更历史；按计划取最近一次教师修改时间（teacherAdjustedAt） |

## 约束

- 外键：`plan_id` → `vocab_plan(id)` ON DELETE CASCADE（随计划级联删除）

## 业务规则

- **只追加**：仓储只提供 `Add` 与只读查询，不提供更新或删除（ADR-0019「PlanChange 只追加」不变量）
- 每次成功修改（含创建、接管、释放、结束、完成）写一行；version 冲突或权限拒绝不写
- 多位教师先后操作时后写生效，历史按 `created_at` 排序回放
- **只读查询 teacherAdjustedAt**（IKLY0N）：`max(created_at) WHERE plan_id = ? AND actor_type = 2 AND action = 'update'`，
  无匹配行为 NULL；供 GET plan 的 active 与 GET today 返回，口径见
  [VocabularyPlan](../../modules/VocabularyLearning/VocabularyPlan.md)「教师调整时间 teacherAdjustedAt」节。不改表结构、不需要迁移

## 迁移

- 创建：`20261011010000_AddVocabularyLearningPlans`（见 [migrations.md](../migrations.md)）
