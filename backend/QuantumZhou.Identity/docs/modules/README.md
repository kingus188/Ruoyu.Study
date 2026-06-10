# 功能域索引

## 业务域列表

| 业务域 | 功能点 | 核心用户故事 | 详细文档 |
|--------|--------|-------------|----------|
| Auth | GetToken | 用户通过多种方式认证获取 JWT | [GetToken/01-FEATURE.md](./Auth/GetToken/01-FEATURE.md) |
| Auth | RegisterCallback | 业务系统注册权限回调地址 | [RegisterCallback/01-FEATURE.md](./Auth/RegisterCallback/01-FEATURE.md) |
| Auth | RevokeRefreshToken | 吊销刷新令牌 | [RevokeRefreshToken/01-FEATURE.md](./Auth/RevokeRefreshToken/01-FEATURE.md) |
| Admin | UserManagement | 管理员管理用户账户 | [UserManagement/01-FEATURE.md](./Admin/UserManagement/01-FEATURE.md) |
| Admin | AppManagement | 管理员管理业务系统注册 | [AppManagement/01-FEATURE.md](./Admin/AppManagement/01-FEATURE.md) |
| Gateway | UserQuery | 业务系统查询用户信息 | [UserQuery/01-FEATURE.md](./Gateway/UserQuery/01-FEATURE.md) |
| Profile | NicknameManagement | 用户管理自己的昵称 | [NicknameManagement/01-FEATURE.md](./Profile/NicknameManagement/01-FEATURE.md) |
| Security | KeyManagement | RSA 密钥自动管理和轮换 | [KeyManagement/01-FEATURE.md](./Security/KeyManagement/01-FEATURE.md) |
| Security | DataCleanup | 过期数据自动清理 | [DataCleanup/01-FEATURE.md](./Security/DataCleanup/01-FEATURE.md) |
| Security | AuditLogging | 审计日志记录 | [AuditLogging/01-FEATURE.md](./Security/AuditLogging/01-FEATURE.md) |

## 功能点文档结构

每个功能点包含以下 6 件套：

| 文件 | 说明 |
|------|------|
| 01-FEATURE.md | 功能概述、用户故事、验收条件、范围外 |
| 02-SPEC.md | 详细需求、验收标准、非功能需求 |
| 03-DESIGN.md | 文件结构、接口签名、数据依赖、设计决策 |
| 04-TASKS.md | 任务清单（JSON 格式，含依赖关系） |
| 05-TESTS.md | 测试计划（Given-When-Then） |
| 06-CONVENTIONS.md | 命名约定、日志规范、错误消息模板 |
