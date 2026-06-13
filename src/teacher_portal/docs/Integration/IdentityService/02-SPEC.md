# Identity Service 集成 — 详细规格

## GetToken (gRPC)

- **请求**：grant_type (sms/refresh_token), phone, code, refresh_token
- **响应**：access_token, refresh_token, user_id, username, phone, roles[]
- **失败**：gRPC 异常 → 502 Bad Gateway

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
