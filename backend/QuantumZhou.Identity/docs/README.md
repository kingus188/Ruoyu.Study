# QuantumZhou.Identity 文档地图

> 本目录是 QuantumZhou.Identity 服务的唯一文档入口。

## 阅读建议

1. **第一次接触**：先读 [SystemContext.md](./SystemContext.md) 了解服务定位和上下游关系
2. **理解架构**：再读 [Design.md](./Design.md) 了解分层和技术栈
3. **查数据库**：需要了解表结构时查 [database/README.md](./database/README.md)
4. **做开发**：按功能域查 [modules/README.md](./modules/README.md)，找到对应功能点的 6 件套
5. **做联调**：查 [Integration.md](./Integration.md) 了解接口边界和失败语义
6. **做排障**：查 [KeyFlows.md](./KeyFlows.md) 了解关键流程的调用链

## 顶层总览

| 文档 | 用途 |
|------|------|
| [SystemContext.md](./SystemContext.md) | 服务定位、上下游调用关系、服务边界 |
| [Design.md](./Design.md) | 服务级架构、分层说明、技术栈、项目依赖 |
| [Requirements.md](./Requirements.md) | 服务级需求摘要（精简，详细需求见 modules/） |
| [KeyFlows.md](./KeyFlows.md) | 关键跨服务时序与调用链 |
| [Integration.md](./Integration.md) | 集成矩阵、接口边界、失败语义 |
| [DataOwnership.md](./DataOwnership.md) | 数据主责、引用边界、双写禁区 |

## 统一事实源

| 文档 | 用途 |
|------|------|
| [database/README.md](./database/README.md) | 表清单、实体关系、迁移历史 |
| [database/relations.md](./database/relations.md) | 实体关系图 |
| [database/migrations.md](./database/migrations.md) | 迁移历史详情 |
| [database/tables/](./database/tables/) | 每表一个文件：字段、类型、约束、索引 |

## 内部业务能力

| 文档 | 用途 |
|------|------|
| [modules/README.md](./modules/README.md) | 功能域索引 |

### Auth 域

| 功能点 | 说明 | 入口文档 |
|--------|------|----------|
| GetToken | 统一 Token 获取 | [01-FEATURE.md](./modules/Auth/GetToken/01-FEATURE.md) |
| RegisterCallback | 回调注册 | [01-FEATURE.md](./modules/Auth/RegisterCallback/01-FEATURE.md) |
| RevokeRefreshToken | 刷新令牌吊销 | [01-FEATURE.md](./modules/Auth/RevokeRefreshToken/01-FEATURE.md) |

### Admin 域

| 功能点 | 说明 | 入口文档 |
|--------|------|----------|
| UserManagement | 用户管理 | [01-FEATURE.md](./modules/Admin/UserManagement/01-FEATURE.md) |
| AppManagement | 应用注册管理 | [01-FEATURE.md](./modules/Admin/AppManagement/01-FEATURE.md) |

### Gateway 域

| 功能点 | 说明 | 入口文档 |
|--------|------|----------|
| UserQuery | 网关用户查询 | [01-FEATURE.md](./modules/Gateway/UserQuery/01-FEATURE.md) |

### Profile 域

| 功能点 | 说明 | 入口文档 |
|--------|------|----------|
| NicknameManagement | 用户昵称管理 | [01-FEATURE.md](./modules/Profile/NicknameManagement/01-FEATURE.md) |

### Security 域

| 功能点 | 说明 | 入口文档 |
|--------|------|----------|
| KeyManagement | RSA 密钥管理 | [01-FEATURE.md](./modules/Security/KeyManagement/01-FEATURE.md) |
| DataCleanup | 过期数据清理 | [01-FEATURE.md](./modules/Security/DataCleanup/01-FEATURE.md) |
| AuditLogging | 审计日志记录 | [01-FEATURE.md](./modules/Security/AuditLogging/01-FEATURE.md) |

## 外部系统交互

| 文档 | 用途 |
|------|------|
| [Integration/README.md](./Integration/README.md) | 集成点索引 |

## 编码规范

| 文档 | 用途 |
|------|------|
| [DotNetCodingPolicy.md](./DotNetCodingPolicy.md) | .NET 解决方案编码规范 |

## 审阅记录

| 文档 | 用途 |
|------|------|
| [AgentReviewNotes.md](./AgentReviewNotes.md) | Agent 审阅记录与遗留问题 |
