# 数据库设计总览

本文档是数据库设计的总索引，详细文档请参考各项目：

## 目录
- [数据库清单](#数据库清单)
- [项目文档索引](#项目文档索引)

---

## 数据库清单

| 数据库名称 | 用途 | 数据库类型 | 服务名称 | 详细文档 |
|-----------|------|-----------|---------|---------|
| `ruoyu_identity` | 用户身份认证 | PostgreSQL/SQLite | QuantumZhou.Identity | [QuantumZhou.Identity/docs/Database.md](../backend/QuantumZhou.Identity/docs/Database.md) |
| `ruoyu_student` | 学生档案与学习记录 | PostgreSQL | ruoyu.student | [ruoyu.student/docs/database.md](../backend/ruoyu.student/docs/database.md) |
| `ruoyu_questionbank` | 题库与知识点 | PostgreSQL | ruoyu.questionBank | [ruoyu.questionBank/docs/database.md](../backend/ruoyu.questionBank/docs/database.md) |
| `ruoyu_mistake` | 错题本 | PostgreSQL | ruoyu.mistake | [ruoyu.mistake/docs/database.md](../backend/ruoyu.mistake/docs/database.md) |
| `ruoyu_homework` | 作业管理 | SQLite | ruoyu.homework | (待补充) |
| `ruoyu_vocabulary` | 词汇本 | SQLite | ruoyu.vocabulary | (待补充) |
| `ruoyu_teacher` | 教师账户管理 | PostgreSQL | Teacher Portal | [teacher_portal/docs/database.md](../teacher_portal/docs/database.md) |
| `ruoyu_admin` | 管理员审计 | PostgreSQL | Admin Portal | (见 Admin Portal 文档) |

---

## 项目文档索引

| 项目 | 文档位置 |
|------|---------|
| Identity 数据库 | [backend/QuantumZhou.Identity/docs/Database.md](../backend/QuantumZhou.Identity/docs/Database.md) |
| Student 数据库 | [backend/ruoyu.student/docs/database.md](../backend/ruoyu.student/docs/database.md) |
| QuestionBank 数据库 | [backend/ruoyu.questionBank/docs/database.md](../backend/ruoyu.questionBank/docs/database.md) |
| Mistake 数据库 | [backend/ruoyu.mistake/docs/database.md](../backend/ruoyu.mistake/docs/database.md) |
| Teacher Portal 数据库 | [teacher_portal/docs/database.md](../teacher_portal/docs/database.md) |

---

## 设计规范

### 命名规范
- 表名：snake_case（如 `teacher_accounts`）
- 字段名：snake_case（如 `created_at`）
- 主键：`id`（UUID 或自增）
- 外键：`{table}_id`

### 通用字段规范
| 字段 | 类型 | 说明 |
|------|------|------|
| `created_at` | TIMESTAMPTZ | 创建时间 |
| `updated_at` | TIMESTAMPTZ | 更新时间 |
| `is_active` | BOOLEAN | 是否活跃 |
| `is_deleted` | BOOLEAN | 软删除标记 |

---

## 数据模型变更：上传记录分类字段移除 + 动态图片追踪

### 变更背景

当前 `image_upload_record` 表包含 `subject`、`grade`、`classification` 三个字段，用于标记上传记录的学科、年级和分类（错题/作业）。但实际业务中，用户一次上传最多 9 张图片，这些图片可能：
- 跨学科（数学 + 英语）
- 跨类型（错题 + 作业）

给一个"图片容器"打上单一的 `subject`/`grade`/`classification` 标签，本质上是把一对多关系强行压缩成一对一，在数据建模上不合理。

### 变更方案

**移除字段**：从 `image_upload_record` 移除 `subject`、`grade`、`classification` 三个字段。

**不新增字段**：不需要 `assigned_image_count`，通过 `image_paths` 是否为空来判断上传记录是否处理完毕。

**学科/年级/分类归属**：这些属性由下游业务实体（`mistake_item`、`homework_item`）携带，上传记录本身不再承担分类职责。

### 业务流程更新

| 阶段 | 说明 |
|------|------|
| 上传图片 | `image_paths` 包含所有上传图片的路径（`uploads/` 前缀） |
| 分配为错题 | 从 `image_paths` 引用图片创建 `mistake_item`，但**暂不移除**（等待审核） |
| 审核通过 | 从 `image_paths` 中移除对应图片路径，将图片迁移到 `mistakes/` 前缀 |
| 审核驳回 | 从 `image_paths` 中移除对应图片路径（或保留让学生重新上传） |
| 处理完毕 | 当 `image_paths` 为空数组时，上传记录视为全部处理完毕 |

### 数据流变更

| 变更前 | 变更后 |
|--------|--------|
| 管理员给整个上传记录指定 subject/grade/classification | 管理员按图片粒度创建 mistake_item/homework_item，每个 item 独立指定 subject/grade |
| `UpdateUploadRecordClassificationAsync` 设置三字段 + dispatch | `CreateMistakeItemFromUpload` 按图片子集创建 item |
| 使用 `assigned_image_count` 追踪分配进度 | 通过 `image_paths` 是否为空判断是否处理完毕 |
| 驳回时重置 classification=0 | 驳回时从 `image_paths` 移除对应图片（或保留） |
| 上传记录的 classification 决定 dispatch 目标 | 不需要 dispatch，管理员直接创建业务实体 |

### 影响范围

- **ruoyu.student**：`image_upload_record` 表结构变更，`ImageUploadDomainService` 接口变更
- **ruoyu.mistake**：`mistake_item` 已有 `subject`/`grade`，无需变更
- **admin_portal**：assign API 从整体分配改为按图片粒度分配
- **user_portal**：上传记录响应移除 `classification`/`subject`/`grade`
- **teacher_portal**：审核通过后从上传记录 `image_paths` 移除对应图片
