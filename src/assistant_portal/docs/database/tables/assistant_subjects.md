# assistant_subjects (助教科目表)

## 字段清单

| 字段名 | 类型 | 约束 | 默认值 | 说明 |
|--------|------|------|--------|------|
| id | BIGINT | PRIMARY KEY, AUTO INCREMENT | - | 主键 |
| assistant_id | BIGINT | NOT NULL, FOREIGN KEY | - | 助教账号ID，关联 assistant_accounts.id |
| subject | INT | NOT NULL | - | 科目代码（1-9） |
| created_at | TIMESTAMPTZ | NOT NULL | CURRENT_TIMESTAMP | 创建时间 |

## 索引

| 索引名 | 字段 | 类型 | 说明 |
|--------|------|------|------|
| IX_assistant_subjects_assistant_id_subject | assistant_id, subject | UNIQUE | 同一助教不能重复添加同一科目 |

## 外键关系

| 外键名 | 字段 | 引用表 | 引用字段 | 删除行为 |
|--------|------|--------|----------|----------|
| FK_assistant_subjects_assistant_accounts_assistant_id | assistant_id | assistant_accounts | id | CASCADE |

## 特殊说明

- subject 取值范围：1=语文, 2=数学, 3=英语, 4=物理, 5=化学, 6=生物, 7=历史, 8=地理, 9=政治
- 同一助教同一科目只能存在一条记录（联合唯一索引）
- 删除助教时级联删除所有科目记录
- 与 `teacher_subjects` 表结构完全一致，仅表名和关联字段名不同
- 代码路径：backend/AssistantWebApi/Database/Entity/AssistantSubject.cs, backend/AssistantWebApi/Database/AssistantDbContext.cs

## 与 AssistantSubjectResolver 的关系

`AssistantSubjectResolver` 实现共享库 `ISubjectResolver` 接口，查询本表返回当前助教授权的科目列表。MistakeReviewBff.Shared 的 Controller 通过 `ISubjectResolver.GetSubjectIds(user)` 过滤待审核/错题列表的科目范围。

- 助教未分配任何科目 → 返回空列表 → Mistake 接口返回空结果（提示"请联系管理员分配科目"）
- 助教分配多个科目 → 返回 `[2, 5, 7]` 等 → Mistake 接口按科目过滤
- 助教分配全部 9 个科目 → 返回 `[1..9]` → Mistake 接口不过滤科目（等价于"全部科目"）

与 Teacher Portal 的 `TeacherSubjectResolver` 实现模式完全一致，仅数据源从 `teacher_subjects` 改为 `assistant_subjects`。
