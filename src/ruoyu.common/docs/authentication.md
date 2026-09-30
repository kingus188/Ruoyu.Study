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
| `AdminAudience` | 否 | Admin AppId 受众兼容窗口（仅 Teacher/Assistant 管理端，见下）；空白视为未配置 |
| `AdminApiStrictAudience` | 否 | 收紧开关（默认 `false`，见下）：`true` 时 `RuoyuAdminApi` 策略只保留 Admin AppId 受众 scheme，共享受众令牌不再通过管理端；布尔语义由配置绑定判定，非法值启动失败 |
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

## Admin AppId 受众兼容窗口（IKJ8PJ）

Teacher Portal 与 Assistant Portal 的管理控制器（`api/admin/*`，实际 Admin 消费方为外部仓库 Ruoyu.Admin 的代理转发）通过 `AddRuoyuAdminAudienceJwtBearer` 额外注册 `RuoyuAdminAudience` JWT Bearer scheme 和 `RuoyuAdminApi` 授权策略。策略按顺序尝试默认共享受众 scheme 与 Admin AppId 受众 scheme，仍统一要求 `role=admin`；两条路径都完整执行既有 Authority/Issuer/JWKS 签名、有效期与 ClockSkew 校验。

- 新受众值来自 `IdentityService:AdminAudience`（部署上取 `register-apps.sh` 签发的 `IDENTITY_APP_ID_ADMIN`；裸键 `IDENTITY_APP_ID_ADMIN` 也可作为配置来源，`AdminAudience` 优先）。只接受精确匹配：通配、任意应用 AppId、未验证自报 header 或仅凭 `role` 都不能通过。
- 未配置或空白值时新受众路径失败关闭（该受众令牌一律 401），现有共享受众路径保持可用；不会从 `AppId`/`AppSecret` 或其他键回退。
- 范围严格限于两个 Portal 的 `[Roles=admin]` 管理端：Admin AppId 不进入默认 JWT 受众，普通 `[Authorize]` 教师/助教业务、身份与回调端点对 Admin AppId 受众令牌仍返回 401。
- 其余应用（USER/TEACHER/ASSISTANT/DOCLIBRARY）的共享受众配置与行为不变。ADR-0008 第 6 条的 Shared 决定由 2026-09-30 修订限定为：仅 ADMIN 应用规划改用独立受众。

### 收紧开关（IKJE0J）

`IdentityService:AdminApiStrictAudience`（环境键 `IdentityService__AdminApiStrictAudience`，部署接线 `IDENTITY_ADMIN_API_STRICT`）默认 `false`，即上表双受众兼容窗口。置 `true` 后 `RuoyuAdminApi` 策略只注册 `RuoyuAdminAudience` scheme，两个受众路径的既有校验（Authority/Issuer/JWKS 签名、有效期、ClockSkew、`role=admin`）完全不变。收紧是启动快照：修改后须重启，不产生运行中切换的中间状态；回滚只需去掉开关（或置 `false`）重启，即恢复双受众窗口。

| 配置 | 端点 | 令牌 | 结果 |
|---|---|---|---|
| strict=false（默认） | 管理端 `api/admin/*` | 共享受众或 Admin AppId（均需 role=admin） | 通过（与现状一致） |
| strict=true | 管理端 `api/admin/*` | 共享受众（任意角色） | 401 |
| strict=true | 管理端 `api/admin/*` | Admin AppId + role=admin | 通过 |
| strict=true | 管理端 `api/admin/*` | 无 admin 角色 / 错 issuer / 坏签名 / 过期 / 其他受众 | 401/403 |
| 任意 strict | 普通 `[Authorize]` 端点 | 共享受众师生令牌 | 通过（不受收紧影响） |
| 任意 strict | 普通 `[Authorize]` 端点 | Admin AppId 令牌 | 401（现状不变） |
| strict=true 且 `AdminAudience` 未配置/空白 | 启动 | — | `OptionsValidationException` 显式失败（消息只含配置键），不产生全部 401 的静默管理面 |

真实管线的兼容窗口验收测试（测试签名密钥签发 JWT，经真实 JwtBearer 中间件验证正负向矩阵，含 strict=true 矩阵）位于 `src/teacher_portal/backend/Tests/AdminAudienceAuthorizationTests.cs` 与 `src/assistant_portal/backend/Tests/AdminAudienceAuthorizationTests.cs`；scheme/策略/启动校验与配置绑定单元断言位于 `src/ruoyu.common/test/Ruoyu.Study.Common.Tests/Authentication/AdminAudienceWindowTests.cs`。

## 测试

`Ruoyu.Study.Common.Tests/Authentication/IdentityAuthenticationOptionsTests.cs` 覆盖必填字段、显式 HTTP opt-in、新旧 Issuer、错误 issuer/audience/signature、过期/未生效 Token、Issuer 去重、Cookie/Header 优先级和两种 claim 映射。（原 DocLibrary 测试另外证明中间件与手动验证共享迁移期 Issuer 规则；该测试已随 DocLibrary 迁出至 Doctheca 仓库，ADR-0012。）
