# KeyFlows — 关键流程

## 1. 助教登录

账号密码和短信入口的认证、身份/角色检查、科目与学生关联共用流程见 [助教认证](../modules/Auth/Authentication.md)。登录不调用 Teacher Portal 再做一次互斥校验；身份互斥由现有身份管理流程负责。

## 2. 业务请求（规划）

```
助教前端 → BFF → 下游服务（Mistake / Doctheca / Quaestura）
                ↓
            JWT 中 roles 含 "assistant"
            下游服务不感知角色，由 BFF 控制可访问的接口范围
```

## 3. 助教身份远程查询（规划）

其他 Portal（如 User Portal）可通过 HTTP 调用 `GET /api/auth/check-assistant?userId=...&phone=...` 查询某账户是否助教，用于身份互斥校验或前端展示。
