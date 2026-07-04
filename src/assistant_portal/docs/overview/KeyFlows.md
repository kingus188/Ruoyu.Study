# KeyFlows — 关键流程

## 1. 助教短信登录（规划）

```
助教前端                 Assistant Portal        Identity            Teacher Portal
   │                          │                    │                      │
   │ 1. POST /api/auth/       │                    │                      │
   │    sms-login             │                    │                      │
   │    {phone, code}         │                    │                      │
   ├─────────────────────────►│                    │                      │
   │                          │ 2. 检查            │                      │
   │                          │    IsAssistantBy   │                      │
   │                          │    Phone(phone)    │                      │
   │                          │    本地表查询       │                      │
   │                          │                    │                      │
   │                          │ 3. 调用 Teacher    │                      │
   │                          │    Portal 校验非教师 │                      │
   │                          ├──────────────────────────────────────────►│
   │                          │                    │ 4. 返回 isTeacher    │
   │                          │◄──────────────────────────────────────────┤
   │                          │    若 isTeacher=true 拒绝登录              │
   │                          │                    │                      │
   │                          │ 5. POST /api/auth/ │                      │
   │                          │    token (sms)     │                      │
   │                          ├───────────────────►│                      │
   │                          │                    │ 6. 回调             │
   │                          │◄───────────────────┤    POST /api/auth/  │
   │                          │ 7. 查 assistant_   │    callback         │
   │                          │    accounts        │    {user_id}        │
   │                          │    返回 ["assistant"]│                   │
   │                          ├───────────────────►│                      │
   │                          │                    │ 8. 签发 JWT         │
   │                          │    {accessToken,   │    roles:           │
   │                          │     refreshToken}  │    ["assistant"]    │
   │                          │◄───────────────────┤                      │
   │                          │ 9. 二次校验        │                      │
   │                          │    roles.Contains  │                      │
   │                          │    ("assistant")   │                      │
   │                          │ 10. 回填 user_id   │                      │
   │ 11. 返回 Token + UserInfo │                    │                      │
   │◄─────────────────────────┤                    │                      │
```

## 2. 业务请求（规划）

```
助教前端 → BFF → 下游服务（Mistake / DocLibrary / QuestionBank）
                ↓
            JWT 中 roles 含 "assistant"
            下游服务不感知角色，由 BFF 控制可访问的接口范围
```

## 3. 助教身份远程查询（规划）

其他 Portal（如 User Portal）可通过 HTTP 调用 `GET /api/auth/check-assistant?userId=...&phone=...` 查询某账户是否助教，用于身份互斥校验或前端展示。
