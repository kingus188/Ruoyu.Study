# returned_record_operation — 退回记录幂等操作表

## 基本信息

- 表名：`returned_record_operation`
- 所属数据库：`ruoyu_study_student`
- 实体类：`ReturnedRecordOperationEntity`
- 引入迁移：`AddReturnedRecordOperation`（2026-09-30，IKJEY4）

## 字段定义

| 字段 | 类型 | 约束 | 说明 |
|------|------|------|------|
| operation_id | VARCHAR(128) | 主键 | 调用方提供的幂等键。非空、≤128 字符，仅允许字母、数字、`.`、`_`、`:`、`-`（非法输入由 HTTP 层以 400 拒绝）。它是幂等键不是授权凭据 |
| student_id | VARCHAR(36) | NOT NULL | 学生引用（逻辑引用，无外键） |
| payload_digest | VARCHAR(64) | NOT NULL | 规范化载荷摘要（SHA-256 十六进制）。规范化输入为 `studentId + imageEntries(path,type 顺序敏感) + comments + returnReason`，各段长度前缀编码避免分隔符碰撞 |
| upload_record_id | UUID | NOT NULL | 本次操作创建的 `image_upload_record.id`（逻辑引用，记录后续被删除时本表仍保留为终态答案） |
| created_at | TIMESTAMPTZ | NOT NULL | 操作记录创建时间 |

## 索引

| 索引名 | 字段 | 类型 | 说明 |
|--------|------|------|------|
| PK_returned_record_operation | operation_id | B-tree（主键） | 同一 operationId 至多一行，即至多一份退回记录 |

## 约束

- 主键：`operation_id`

## 重要设计说明

- 该表只由 `POST /api/students/{studentId}/uploads/returned` 在请求携带 `operationId` 时写入；与退回记录、指纹在同一 `SaveChanges` 中持久化。
- 语义：同 `operationId` + 同 digest 重放 → 返回既有记录（不新建 record、不新建 fingerprint，响应 `replayed=true`）；同 `operationId` + 异 digest → 409 冲突且无副作用；省略 `operationId` 的旧调用方完全不读写本表（兼容窗口）。
- 存量数据：本表引入前创建的退回记录没有操作行；对这些历史操作回查返回 404，属预期边界，不做回填。
- 回滚：Mistake 停止传递 `operationId` 即回到旧行为；表保留无副作用。

## 被引用关系

- 无表引用本表；`upload_record_id` 为对 `image_upload_record.id` 的逻辑引用（无外键）。
