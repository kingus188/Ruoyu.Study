# assistant_accounts 表

## 用途

助教账户事实表，是判定一个 Identity 账户是否具备助教身份的**唯一权威来源**。

## 表结构

| 字段名 | 类型 | 约束 | 说明 |
|--------|------|------|------|
| `id` | BIGINT | PK, AUTO INCREMENT | 主键 |
| `user_id` | VARCHAR(255) | UNIQUE (WHERE user_id IS NOT NULL), NULLABLE | Identity Service 用户 ID（对应 `accounts.id` GUID） |
| `phone` | VARCHAR(20) | UNIQUE, NOT NULL | 手机号（管理员预登记时必填） |
| `username` | VARCHAR(255) | NULLABLE | 用户名（可选） |
| `is_active` | BOOLEAN | NOT NULL, DEFAULT TRUE | 账户是否启用 |
| `created_at` | TIMESTAMPTZ | NOT NULL, DEFAULT CURRENT_TIMESTAMP | 创建时间 |
| `updated_at` | TIMESTAMPTZ | NOT NULL, DEFAULT CURRENT_TIMESTAMP | 更新时间 |

## 索引

| 索引名 | 字段 | 类型 | 说明 |
|--------|------|------|------|
| `pk_assistant_accounts_id` | `id` | PRIMARY KEY | 主键索引 |
| `uq_assistant_accounts_phone` | `phone` | UNIQUE | 手机号唯一 |
| `uq_assistant_accounts_user_id` | `user_id` WHERE `user_id IS NOT NULL` | UNIQUE | Identity 账户一对一 |

## 关联关系

- **逻辑外键 → Identity `accounts.id`**：`user_id` 字段关联 Identity 服务的账户 ID，无物理外键约束（跨服务）
- **下游表**：`assistant_subjects.assistant_id` 物理外键引用本表 `id`，级联删除（与 Teacher Portal 的 `teacher_accounts` ↔ `teacher_subjects` 关系一致）

## 关键约束

### 1. 与 `teacher_accounts.user_id` 互斥

应用层校验：一个 Identity `user_id` 不能同时存在于 `teacher_accounts` 和 `assistant_accounts`。

- 管理员登记助教时：先调用 Teacher Portal `GET /api/auth/check-teacher?userId=...` 校验非教师
- 管理员登记教师时：先调用 Assistant Portal `GET /api/auth/check-assistant?userId=...` 校验非助教

### 2. user_id 可空设计

与 Teacher Portal 一致，支持"先按手机号登记助教 → 首次登录后由 Assistant Portal 自动回填 user_id"流程。管理员登记助教时**不需要知道 Identity 的 accountId**，只需手机号。

## 数据生命周期

| 阶段 | 操作 | user_id 字段 |
|------|------|-----------|
| 管理员登记助教 | INSERT phone, username | NULL |
| 助教首次登录成功 | UPDATE user_id = accountId | 回填 |
| 管理员禁用助教 | UPDATE is_active = FALSE | 保留 |
| 管理员删除助教 | DELETE | — |

## 与 Identity 回调的关系

当 Identity 签发 Token 时，会调用 Assistant Portal `POST /api/auth/callback`：

```
请求：{"user_id": "<accountId>"}
查询：SELECT 1 FROM assistant_accounts WHERE user_id = $1 AND is_active = TRUE
返回：命中 → {"roles": ["assistant"]}，否则 → {"roles": []}
```

## 待实现

- [x] EF Core Entity: `backend/AssistantWebApi/Database/Entity/AssistantAccount.cs`
- [x] DbContext: `backend/AssistantWebApi/Database/AssistantDbContext.cs`
- [x] Migration: `backend/AssistantWebApi/Database/Migrations/`
- [ ] 应用层互斥校验逻辑（登记助教时调 Teacher Portal `/api/auth/check-teacher` 校验非教师）
