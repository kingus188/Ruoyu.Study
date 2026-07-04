# Identity Service 集成 — 详细规格

## GetToken (HTTP)

- **端点**：`POST {IdentityService:Authority}/api/auth/token`
- **认证**：请求头 `X-Admin-AppId` + `X-Admin-AppSecret`
- **请求体**（JSON）：`grant_type` (sms/refresh_token)，对应字段 `phone`+`code` 或 `refresh_token`
- **响应体**（JSON）：`success`, `message`, `access_token`, `refresh_token`, `expires_in`, `expires_at`, `user_info`（含 `user_id`, `username`, `auth_method`, `roles[]`, `permissions[]`）
- **失败**：HTTP 异常 → 502 Bad Gateway；业务失败 → `success=false` + `message`

## Callback (HTTP 入)

- **请求**：user_id (string)
- **响应**：roles[], permissions[], custom_claims[]
- **逻辑**：查询 teacher_accounts 表，教师返回 roles=["teacher"]

## SearchUsers (HTTP 出)

- **请求**：keyword, page, pageSize
- **响应**：用户列表（id, username, phone, displayName）
- **认证**：X-Admin-AppId + X-Admin-AppSecret
- **失败**：降级返回空列表

## BatchGetUsers (HTTP 出)

- **请求**：userIds[]
- **响应**：用户列表（id, username, phone, displayName）
- **认证**：X-Admin-AppId + X-Admin-AppSecret
- **失败**：降级，使用已有信息
