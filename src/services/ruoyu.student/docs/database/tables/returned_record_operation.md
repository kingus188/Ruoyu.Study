# returned_record_operation — 退回记录幂等操作表

Student reads this table to look up operations committed by the retired return workflow.

- 表名：`returned_record_operation`
- 所属数据库：`ruoyu_study_student`
- 实体类：`ReturnedRecordOperationEntity`
- 引入迁移：`AddReturnedRecordOperation`（2026-09-30，IKJEY4）

## 字段定义

| 字段 | 类型 | 约束 | 说明 |
|------|------|------|------|
| operation_id | VARCHAR(128) | 主键 | 调用方提供的幂等键。非空、≤128 字符，仅允许字母、数字、`.`、`_`、`:`、`-`（非法输入由 HTTP 层以 400 拒绝）。它是幂等键不是授权凭据 |
| student_id | VARCHAR(36) | NOT NULL | 学生引用（逻辑引用，无外键） |
| payload_digest | VARCHAR(64) | NOT NULL | 规范化载荷摘要（SHA-256 十六进制）。精确 v1 顺序/UTF-16 长度前缀/固定向量见[历史回执](../../Integration/Mistake/ReturnedReceipt.md#returned-payload-v1-算法与固定向量)，不从当前记录重算 |
| upload_record_id | UUID | NOT NULL | 本次操作创建的 `image_upload_record.id`（逻辑引用，记录后续被删除时本表仍保留为终态答案） |
| created_at | TIMESTAMPTZ | NOT NULL | 操作记录创建时间 |

## 索引

| 索引名 | 字段 | 类型 | 说明 |
|--------|------|------|------|
| PK_returned_record_operation | operation_id | B-tree（主键） | 同一 operationId 至多一行，即至多一份退回记录 |

## 约束

- 主键：`operation_id`

## 重要设计说明

- Student looks up historical receipts by `operation_id`. Legacy operations submitted without an ID have no row and return 404.
- A [return receipt](../../Integration/Mistake/ReturnedReceipt.md) retains its original record ID, digest and timestamp after the upload record is edited or deleted.
- The separate current-record lookup returns a null record after deletion. Both lookups use the original data without backfill.

## 被引用关系

- 无表引用本表；`upload_record_id` 为对 `image_upload_record.id` 的逻辑引用（无外键）。
