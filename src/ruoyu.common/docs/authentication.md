# 认证与授权共享组件

`Ruoyu.Study.Common.Authentication` 是 Ruoyu 所有 JWT 消费者的唯一信任配置入口。Identity 是领域能力名称；当前实现产品为 [SignaCore](https://github.com/philfanzhou/SignaCore)。Portal 的短信、Token、刷新、撤销和用户网关 HTTP 契约保持不变。

## 配置契约

所有直接 JWT 消费者读取 `IdentityService`：

| 配置键 | 必填 | 说明 |
|---|---:|---|
| `Authority` | 是 | OIDC discovery/JWKS 与 Identity HTTP API 的绝对 URL |
| `Issuer` | 是 | 当前规范 Issuer；不从 Authority 推导 |
| `AdditionalValidIssuers` | 否 | 迁移期额外接受的 Issuer；去空、去重 |
| `Audience` | 是 | 当前共享 audience，迁移期保持 `QuantumZhou.microservices` |
| `RequireHttpsMetadata` | 是 | 默认 `true`；仅在 SignaCore 也显式允许 HTTP 的部署中设为 `false` |
| `ClockSkewSeconds` | 是 | 0-300；当前为 30 秒 |

迁移窗口的 Consul 配置：

```json
{
  "IdentityService": {
    "Authority": "https://identity.test.ruoyu.study",
    "Issuer": "https://identity.test.ruoyu.study",
    "AdditionalValidIssuers": ["QuantumZhou.Identity"],
    "Audience": "QuantumZhou.microservices",
    "RequireHttpsMetadata": true,
    "ClockSkewSeconds": 30
  }
}
```

观察期结束后将 `AdditionalValidIssuers` 设为空数组并滚动重启全部消费者。AppId/AppSecret 是 Portal 私有部署密钥，不进入 Consul、Git appsettings 或日志。

## 启动校验

`IdentityAuthenticationOptionsValidator` 在应用构建时和 Options 启动校验时同时执行：

- Authority 与规范 Issuer 必须是绝对 HTTP(S) URI；Audience 不得为空。旧的非 URL Issuer 只能放入迁移期 `AdditionalValidIssuers`。
- HTTP Authority 或 HTTP Issuer 只有在显式设置 `RequireHttpsMetadata=false` 时才可启动；默认仍拒绝 HTTP。
- `ClockSkewSeconds` 必须在 0-300。
- 缺少配置时立即失败，不回退到 localhost、HTTP 或旧 Issuer。校验不按环境名、IP 范围、DNS 后缀或容器名推断部署区域。

配置优先级为 `appsettings < Consul/缓存 < 环境变量 < 命令行`。Consul 是启动快照而非动态刷新；修改信任配置后必须重启消费者，并检查启动日志中的 Consul `Source` 与生效的 Identity trust 摘要。

## 共享实现

| 类型 | 职责 |
|---|---|
| `IdentityAuthenticationOptions` | 绑定信任配置并生成有效 Issuer 列表 |
| `IdentityAuthenticationOptionsValidator` | 执行与部署区域无关的 fail-fast 信任校验 |
| `IdentityTokenValidationParametersFactory` | 统一 issuer/audience/lifetime/signing-key/clock-skew 规则 |
| `RuoyuJwtBearerConsumerOptions` | 仅允许消费者声明 claim 映射和 Cookie Token 来源 |
| `AddRuoyuJwtBearer` | 注册 JwtBearer、共享 fallback policy 和受控消费者差异 |

User、Teacher、Assistant 和 Admin 保持默认 inbound claim 映射，因此 `sub`/`role` 仍可通过 `ClaimTypes.NameIdentifier`/`ClaimTypes.Role` 读取（原 QuestionBank 已迁出为独立仓库 Quaestura，维护自己的认证组件副本）。原 DocLibrary（已迁出为外部仓库 Doctheca，ADR-0012，携带自己的认证组件副本）曾是唯一使用「原始映射」模式的仓内消费方；该能力仍保留在 `Ruoyu.Study.Common` 供未来消费方使用。其配置示例：

```csharp
builder.Services.AddRuoyuJwtBearer(
    builder.Configuration,
    builder.Environment,
    consumer =>
    {
        consumer.MapInboundClaims = false;
        consumer.AccessTokenCookieName = "docthecaAccessToken";
        consumer.NameClaimType = "unique_name";
        consumer.RoleClaimType = "role";
    });
```

Admin 与 Doctheca（原 DocLibrary，已迁出，ADR-0012）的 Cookie Token 只在请求没有 `Authorization` Header 时兜底；Bearer Header 始终优先。Doctheca 的登录后手动验证也调用同一个 TokenValidationParameters 工厂，并传入 discovery 返回的 signing keys。

## Claim 与授权

SignaCore 通过 RS256 Token 提供 `sub`、`unique_name`、`role` 等 claim。角色字符串由 `RoleConstants` 统一定义：`student`、`teacher`、`assistant`、`admin`。`ClaimsPrincipalExtensions` 为控制器提供用户 ID、角色与 staff 判断的兼容读取。

`AddRuoyuJwtBearer` 建立 `RequireAuthenticatedUser` fallback policy。健康检查、登录、回调、静态 SPA fallback 等匿名入口必须显式 `.AllowAnonymous()`；Doctheca（原 DocLibrary，已迁出，ADR-0012）额外保留要求 `role=admin` 的 Admin policy。

## 测试

`Ruoyu.Study.Common.Tests/Authentication/IdentityAuthenticationOptionsTests.cs` 覆盖必填字段、显式 HTTP opt-in、新旧 Issuer、错误 issuer/audience/signature、过期/未生效 Token、Issuer 去重、Cookie/Header 优先级和两种 claim 映射。（原 DocLibrary 测试另外证明中间件与手动验证共享迁移期 Issuer 规则；该测试已随 DocLibrary 迁出至 Doctheca 仓库，ADR-0012。）
