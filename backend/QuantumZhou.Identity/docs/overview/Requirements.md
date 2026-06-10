# 服务级需求 (Requirements)

## 核心需求摘要

| 编号 | 需求 | 详细文档 |
|------|------|----------|
| REQ-01 | 支持多种登录方式（密码/短信/微信/刷新令牌） | [modules/Auth/GetToken/01-FEATURE.md](../modules/Auth/GetToken/01-FEATURE.md) |
| REQ-02 | 业务系统注册和回调权限注入 | [modules/Auth/RegisterCallback/01-FEATURE.md](../modules/Auth/RegisterCallback/01-FEATURE.md) |
| REQ-03 | 刷新令牌吊销 | [modules/Auth/RevokeRefreshToken/01-FEATURE.md](../modules/Auth/RevokeRefreshToken/01-FEATURE.md) |
| REQ-04 | 管理员用户管理 | [modules/Admin/UserManagement/01-FEATURE.md](../modules/Admin/UserManagement/01-FEATURE.md) |
| REQ-05 | 管理员应用注册管理 | [modules/Admin/AppManagement/01-FEATURE.md](../modules/Admin/AppManagement/01-FEATURE.md) |
| REQ-06 | 网关用户查询 | [modules/Gateway/UserQuery/01-FEATURE.md](../modules/Gateway/UserQuery/01-FEATURE.md) |
| REQ-07 | 用户个人资料管理 | [modules/Profile/NicknameManagement/01-FEATURE.md](../modules/Profile/NicknameManagement/01-FEATURE.md) |
| REQ-08 | RSA 密钥管理和自动轮换 | [modules/Security/KeyManagement/01-FEATURE.md](../modules/Security/KeyManagement/01-FEATURE.md) |
| REQ-09 | 过期数据自动清理 | [modules/Security/DataCleanup/01-FEATURE.md](../modules/Security/DataCleanup/01-FEATURE.md) |
| REQ-10 | 审计日志记录 | [modules/Security/AuditLogging/01-FEATURE.md](../modules/Security/AuditLogging/01-FEATURE.md) |

## 非功能需求

| 类别 | 需求 | 说明 |
|------|------|------|
| 性能 | 登录响应时间 | 通过 `auth.login.duration` 指标监控 |
| 安全 | 密码存储 | BCrypt 哈希，WorkFactor 可配置 |
| 安全 | 私钥保护 | AES-GCM 加密存储，主密钥来自环境变量 |
| 安全 | 防暴力破解 | 登录失败锁定 + 速率限制 |
| 可靠性 | 回调失败降级 | 不阻塞登录，继续签发基本 JWT |
| 可观测性 | OpenTelemetry | 指标 + 追踪，Prometheus 端点 |
| 可观测性 | 结构化日志 | JSON 格式，含 CorrelationId |
