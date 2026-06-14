# 测试基础设施 — Ruoyu.Study.Testing

## 概述

`Ruoyu.Study.Testing` 是共享测试基础设施项目，集中管理跨项目重复的测试工具代码。各服务（student、user_portal 等）的测试项目引用此项目，避免在每个服务中重复维护相同的测试辅助类。

项目路径：`src/services/ruoyu.common/src/Ruoyu.Study.Testing/`

## 包含的测试工具

| 工具类 | 用途 | 迁移来源 |
|--------|------|----------|
| `GrpcMockHelper` | gRPC 客户端 Mock 辅助方法 | user_portal 测试项目 |
| `TestServerCallContextHelper` | 构造 gRPC `ServerCallContext` 的测试替身 | student 测试项目 |
| `TestJwtHelper` | 用固定 RSA 密钥签发测试用 JWT | 新增（替代对真实 Identity 服务的依赖） |
| `TestAuthHandler` | ASP.NET Core 测试认证 Handler，配合 `TestJwtHelper` 使用 | user_portal 测试项目 |
| `CustomWebApplicationFactory` | 集成测试 WebApplicationFactory 基类 | user_portal 测试项目 |
| `SqliteTestBase` | SQLite InMemory 测试基类 | 新增（替代 MockDbServer） |

## Mock Identity 服务

测试环境中不再依赖真实 Identity 服务来签发 JWT。`TestJwtHelper` 使用固定 RSA 密钥对直接签发 JWT，各服务的集成测试通过 `TestAuthHandler` 注入认证，无需启动 Identity 服务。

### 工作原理

1. `TestJwtHelper` 持有一对固定的 RSA 密钥，签发的 JWT 包含必要的 claims（sub、role 等）
2. 各服务测试时配置 `TestAuthHandler`，拦截 `Authorization: Bearer <token>` 头
3. `TestAuthHandler` 使用与 `TestJwtHelper` 相同的 RSA 公钥验证 JWT 签名
4. 无需启动 Identity 服务即可完成认证流程测试

### 配置方式

在 `CustomWebApplicationFactory` 中：

```csharp
builder.Services.AddAuthentication()
    .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("TestAuth", null);
```

## MockDbServer 迁移说明

原有的 `MockDbServer` 将被删除，替代方案：

| 原方案 | 新方案 | 说明 |
|--------|--------|------|
| MockDbServer | SQLite InMemory / EF Core InMemory | 使用 `SqliteTestBase` 基类或 EF Core InMemory 提供程序 |

`SqliteTestBase` 提供了 SQLite InMemory 数据库的自动创建与销毁，每个测试方法使用独立数据库实例，测试结束后自动清理。

## 目录重命名

`tests/integration/` 目录作为集成测试基础设施的定位。各服务文档中引用 `tests/integration/` 的路径需保持同步。
