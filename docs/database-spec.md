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
| `ruoyu_study_docretrieval` | 文档检索 | PostgreSQL | ruoyu.docretrieval | [ruoyu.docretrieval/docs/spec.md](../backend/ruoyu.docretrieval/docs/spec.md) |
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

## 数据模型变更：上传记录重构为纯图片容器 + VL 自动拆分 + 审核后清理

### 变更背景

学生一次上传最多 9 张图片，这些图片可能：

- 跨学科（数学 + 英语）
- 跨类型（错题 / 作业）
- 同一道错题本身由多张图片组成（如题目+学生解答）

给一个"图片容器"打上单一的 `subject`/`grade`/`classification` 标签，把一对多关系强行压缩成一对一，在数据建模上不合理。直接由管理员 1 张图 1 张图地拆开也极易出错（多图错题很难判断边界）。

### 业务目标（最新需求）

1. **一次最多 9 张图片**：单次 `UploadImagesByPaths` 调用中 `staging_paths.Count ≤ 9`。
2. **上传记录只包含图片路径**：移除 `subject` / `grade` / `classification` 字段。
3. **VL 模型自动拆分**：系统自动调用 VL 模型，把图片按"是否同一道错题"拆分为多组，每组对应一条 `mistake_item`。
4. **管理员手动分配兜底**：VL 未配置或拆分失败时，管理员可手动选择图片子集并指定学科/年级创建 `mistake_item`。
5. **审核通过 → 图片迁移 → 上传记录清理**：教师审核通过后图片从 `uploads/` 迁移到 `mistakes/`，并从 `image_upload_record.image_paths` 中移除；当 `image_paths` 清空时**自动删除整条上传记录**。

### 变更方案

**移除字段**：从 `image_upload_record` 移除 `subject`、`grade`、`classification` 三个字段。

**不新增字段**：不需要 `assigned_image_count`，通过 `image_paths` 是否为空来判断上传记录是否处理完毕。

**学科/年级/分类归属**：由下游 `mistake_item` 携带，上传记录不再承担分类职责。

**新增 gRPC 接口**：
- `StudentLearningGrpcService.RemoveImagesFromRecord(recordId, studentId, imagePaths)`
  - 当 `image_paths` 清空时**自动删除整条记录**。

**VL 模型契约**：
- 输入：1~9 张图片（base64）。
- 输出：JSON 数组 `[{ imageIndices, subject, grade, description }, ...]`，`imageIndices` 并集 = `[0, count-1]`。
- VL 不可用：直接标记 `Completed`，由管理员兜底。

### 业务流程更新

| 阶段 | 说明 |
|------|------|
| 上传图片 | `image_paths` 包含所有上传图片的路径（`uploads/` 前缀） |
| VL 自动拆分 | Worker 调用 VL 模型 → 按图片内容拆分为 N 组 → 对每组创建 `mistake_item` (PendingReview) |
| 管理员手动分配 | 管理员按图片粒度创建 `mistake_item`，每个 assignment 对应一条 |
| 审核通过 | `CompleteUploadReview` → 复制 `uploads/` → `mistakes/`，调用 `RemoveImagesFromRecord` 移除图片 |
| 审核驳回 | 同样从 `image_paths` 移除（避免无效图片长期堆积），但 `mistake_item` 保留作历史 |
| 处理完毕 | `image_paths` 为空时，整条 `image_upload_record` 记录 + 全部 fingerprint + OSS 文件全部删除 |

### 数据流变更

| 变更前 | 变更后 |
|--------|--------|
| 管理员给整个上传记录指定 subject/grade/classification | 管理员按图片粒度创建 mistake_item，每个 item 独立指定 subject/grade |
| `UpdateUploadRecordClassificationAsync` 设置三字段 + dispatch | `MistakeService.SubmitMistakeUpload` 按图片子集创建 item（VL 自动或手动触发） |
| 使用 `assigned_image_count` 追踪分配进度 | 通过 `image_paths` 是否为空判断是否处理完毕 |
| 驳回时重置 classification=0 | 驳回时从 `image_paths` 移除对应图片 |
| 上传记录的 classification 决定 dispatch 目标 | 不需要 dispatch，VL 自动拆分 + 管理员手动分配两条路径 |

### 影响范围

- **ruoyu.student**：`image_upload_record` 表结构变更（移除分类字段），`ImageUploadDomainService` 接口扩展（`RemoveImagesFromRecordAsync`），`UploadAnalysisWorker` 重新启用并实现 VL 拆分逻辑。
- **ruoyu.mistake**：`mistake_item` 已有 `subject`/`grade`，无需变更；`MistakeService.CompleteUploadReview` 改为调用 `Student.RemoveImagesFromRecord`。
- **admin_portal**：assign API 从整体分配改为按图片粒度分配（一个 assignment → 一条 mistake_item）。
- **user_portal**：上传记录响应移除 `classification`/`subject`/`grade`；学生上传最多 9 张图。
- **teacher_portal**：审核通过后由 Mistake 服务自动触发图片迁移 + 上传记录瘦身，Teacher Portal 不感知。
