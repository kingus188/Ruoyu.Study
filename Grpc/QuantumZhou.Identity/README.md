# QuantumZhou.Identity

统一身份与鉴权微服务（Identity Provider），基于 .NET 8 和 gRPC 构建，负责集中处理用户认证并签发标准化 JWT。

## 设计原则

- **原生、无依赖**：完全基于 .NET 8 原生的 `System.IdentityModel.Tokens.Jwt` 和 ASP.NET Core 认证体系，不依赖第三方 Auth 框架
- **高扩展性**：采用策略模式支持多种认证方式，新增登录方式无需修改核心代码
- **高安全性**：RSA 密钥对动态生成 + AES-GCM 加密存储，AppSecret 防时序攻击，结构化日志记录

## 快速开始

```bash
cd src/Host
dotnet run
```

服务默认监听：
- HTTP: `http://0.0.0.0:5001`
- HTTPS: `https://0.0.0.0:5002`

### 环境要求

- .NET 8 SDK
- PostgreSQL（默认连接字符串见 `appsettings.json`）
- 环境变量 `DB_PASSWORD`（用于 PostgreSQL 数据库密码，生产环境必须设置）
- 环境变量 `RSA_MASTER_KEY`（用于 RSA 私钥加密，生产环境必须设置）

## 项目结构

```
src/
  Contract/         - gRPC Proto 定义与生成代码
  Database/         - EF Core 数据访问层（实体、DbContext、仓储）
  Domain/           - 领域层（验证器、密钥管理、回调服务、清理任务）
  Service/          - gRPC 服务实现（AuthServiceImpl）
  Host/             - ASP.NET Core 宿主与启动配置
test/               - 单元测试与集成测试
docs/               - 设计文档
```

## 核心架构

### 中心化认证 + 去中心化无状态校验

```mermaid
sequenceDiagram
    participant Client as 客户端
    participant Gateway as WebApi / 网关
    participant Auth as Identity 服务
    participant Service as 业务微服务

    Client->>Gateway: 登录请求（账密/验证码/微信）
    Gateway->>Auth: gRPC GetToken
    Auth->>Auth: 验证凭据，签发 JWT
    Auth-->>Gateway: 返回 AccessToken + RefreshToken
    Gateway-->>Client: 返回 Token

    Client->>Gateway: 业务请求（携带 Bearer Token）
    Gateway->>Service: gRPC 调用（Token 透传）
    Service->>Service: 本地 JwtBearer 校验签名
    Service-->>Gateway: 返回业务数据
```

- **纯内部 gRPC 服务**：不直接暴露公网，通过网关层调用
- **零代码引用隔离**：业务微服务无需引用 Identity 程序集，仅通过 `/.well-known/jwks` 拉取公钥
- **动态回调权限注入**：业务系统可注册回调接口，Identity 在签发 Token 时动态获取业务权限并注入 JWT

## 支持的认证方式

基于 OAuth2 `grant_type` 策略模式设计：

| grant_type | 说明 | 状态 |
|---|---|---|
| `password` | 账密登录 | 已实现 |
| `refresh_token` | 刷新令牌 | 已实现 |
| `sms` | 短信验证码登录 | 骨架已搭建（需接入短信网关） |
| `wechat_code` | 微信扫码登录 | 骨架已搭建（需配置微信开放平台） |

新增认证方式只需实现 `IIdentityValidator` 接口并注册到 DI 容器。

## 数据库表结构

| 表名 | 说明 |
|---|---|
| `accounts` | 用户账户主表 |
| `password_credentials` | 用户名/密码凭据 |
| `user_logins` | 外部登录绑定（微信等） |
| `refresh_tokens` | 刷新令牌（支持吊销） |
| `app_registrations` | 业务系统注册与回调配置 |
| `security_keys` | RSA 密钥对（私钥加密存储） |

## gRPC 接口

定义文件：`src/Contract/Protos/auth.proto`

- `GetToken` - 统一 Token 获取接口
- `RegisterCallback` - 业务系统注册回调
- `RevokeRefreshToken` - 吊销刷新令牌

## 安全特性

- **RSA + JWKS**：启动时动态生成 2048 位 RSA 密钥对，通过 `/.well-known/jwks` 暴露公钥
- **私钥加密存储**：使用 AES-GCM 加密后存入数据库，加密密钥来自环境变量 `RSA_MASTER_KEY`
- **防时序攻击**：AppSecret 比较使用 `CryptographicOperations.FixedTimeEquals`
- **密码哈希**：使用 BCrypt（WorkFactor 可配置）
- **自动密钥轮换**：后台服务定期清理过期数据并轮换密钥
- **结构化日志**：所有核心服务均注入 `ILogger`，记录认证、回调、密钥操作等安全事件

## 详细设计文档

- [数据库设计](docs/Database.md)
