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

The shared JWT scheme validates the issuer by ordinal comparison against `Issuer` and `AdditionalValidIssuers`. Discovery from `Authority` supplies the signing keys. Each accepted issuer must appear in the configured list.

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

`GetUserId` 与 `IsInAnyRole` 接受可空的 `ClaimsPrincipal`，保持既有容错契约：主体为 null 时分别返回 null 和 false；这不改变认证或授权策略。

`AddRuoyuJwtBearer` 建立 `RequireAuthenticatedUser` fallback policy。健康检查、登录、回调、静态 SPA fallback 等匿名入口必须显式 `.AllowAnonymous()`；Doctheca（原 DocLibrary，已迁出，ADR-0012）额外保留要求 `role=admin` 的 Admin policy。

## 原管理员受众 scheme 与 Mistake 入站认证（历史）

历史上的三个共享认证配置键已随消费方退役删除：`IdentityService:AdminAudience`（管理员受众 scheme，最初为 Ruoyu.Admin 而设、后仅 Mistake 注册）、`IdentityService:MistakeApiStrictAuth`（`/api` 匿名兼容窗口收紧开关，IKJEIC）与 `IdentityService:MistakeApiResourceAuth`（学生归属 + 教职代办的逐资源授权矩阵，IKJEPZ/ADR-0013）。Ruoyu.Admin 按第 3 步停用、Mistake 服务按 [ADR-0031](../../../docs/adr/0031-retire-mistake-to-emenda.md) 迁出为外部 Emenda 后，本仓库不再有任何服务消费这些键；共享库中的 `AddAdminAudienceJwtBearer` scheme、对应 options 属性与 `AdminAudienceWindowTests` 已删除，其实现与真实管线矩阵测试由 Emenda 仓库继承（Emenda legacy Local/Platform 模式仍支持等价开关）。

ADR-0013 的端点 × 主体 × 结果矩阵保留为 Portal BFF 边界授权的对照基线：上游逐资源授权不复存在后，三 Portal 的边界检查（教职过滤器、学生归属校验）即是错题面的授权边界。

调用方凭据（ADR-0031）：共享 `Ruoyu.Study.MistakeBff.HttpClients` 的 `AddMistakeHttpClient(baseAddress, apiKey)` 在 `MistakeService:ApiKey` 非空时由 `MistakeApiKeyHandler` 为每个 Mistake 请求附加 `X-Emenda-Api-Key`，这是外部仓库 Emenda（standalone 产品模式）接受的唯一调用方凭据；空值不附加任何头。类型化客户端（如 Portal 管理端 Console 客户端）通过 `AddMistakeApiKey(apiKey)` 获得相同行为。凭据值不写日志、不接受调用方输入。

历史上的调用方 JWT 透传（`MistakeBearerPassThroughHandler`，IKJEIC）与其 AI Tutor 短时 Bearer 租约（IKSU9H，2026-11-04 维护者接受的过渡例外）已随仓内 Mistake 服务退役一并移除：Portal 不再向错题提供方转发任何用户 Authorization 头，调用方授权职责收敛到 Portal BFF 边界。

历史记录：2026-11-04 维护者曾接受（tracker [IKSU9H](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKSU9H)）AI Tutor 回调的短时 Bearer 租约——BFF 在五分钟内（不超过登录令牌有效期）把 originating chat 的 Authorization 值保存在内存能力租约中，仅在单次回调读取期间设置到入站请求。该机制已随 ADR-0031 退役，历史细节见 git 记录与 [AI Tutor learning tools](../../user_portal/docs/modules/AiTutor/LearningTools.md)。

原 Mistake 服务的 strict/resource 认证与逐资源授权矩阵测试（`MistakeApiStrictAuthTests` 等）已随服务树迁入外部仓库 Emenda 并由其继承；本仓库保留消费侧凭据 wire 测试 `src/ruoyu.common/test/Ruoyu.Study.MistakeBff.HttpClients.Tests/MistakeApiKeyHandlerTests.cs`。

## 教职 Portal 的共享错题端点授权

Teacher Portal 与 Assistant Portal 承载两个共享库的控制器：`Ruoyu.Study.MistakeReviewBff.Shared`（错题审核、查看、重新分析）和 `Ruoyu.Study.MistakeUploadBff.Shared`（图片上传、上传记录、学生待处理列表）。三个 Portal 接受同一个共享 audience，而共享 fallback policy 只要求已认证用户，所以单靠认证无法区分学生和教职人员（IKMFVO）。两个教职 Portal 在 `AddControllers` 中调用 `options.AddStaffPortalAuthorization(...)`，为这两个共享程序集注册 `StaffPortalAuthorizationFilter`（`Ruoyu.Study.PortalAuthBff.Shared/Authorization/`）。

- **适用范围**：控制器定义在上述两个程序集中的全部 action，标记 `[AllowAnonymous]` 的除外（目前只有图片代理 `GET /api/image`）。Portal 自有控制器、`PortalAuthBff.Shared` 的认证/SSO/改密/枚举/默认学生端点以及 `api/admin/*` 不受影响。User Portal 不注册该过滤器，学生侧归属规则见 [User Portal 学生归属校验](../../user_portal/docs/api.md#学生归属校验)。
- **判定方式**：账户 ID 取 `ClaimTypes.NameIdentifier`，缺失时取 `sub`；每次请求都调用 Portal 注册的 `IRoleStore.IsRoleByUserIdAsync` 确认（Teacher Portal 查 `teacher_accounts`，Assistant Portal 查 `assistant_accounts`）。JWT 中的 `role` claim 不单独作为依据，因此学生、另一个 Portal 的教职人员、以及已被移除但令牌尚未过期的教职人员都会被拒绝。

| 情形 | 结果 |
|---|---|
| 无令牌或令牌无效 | 401（不变） |
| 已认证，但不是本 Portal 登记的教职人员，或令牌缺少账户 ID | 403 `{ "success": false, "errorCode": "STAFF_FORBIDDEN", "message": "当前账号不具备该门户的教职权限" }` |
| 教职身份校验抛出异常（调用方取消除外） | 503 `{ "success": false, "errorCode": "STAFF_CHECK_UNAVAILABLE", "message": "权限校验暂不可用，请稍后重试" }`，日志只记录异常类型 |
| 调用方取消请求 | 取消直接透传，不转换为 403 或 503 |
| 本 Portal 登记的教职人员 | 进入 action，继续执行科目规则等原有逻辑 |

被拒绝或无法校验的请求在模型绑定之前结束，不会调用 Mistake 或 Student。过滤器不缓存结果，也不持有共享可变状态，并发请求互不影响。

- **科目规则**：通过教职身份校验后，单条错题的读写还要求错题科目在该教职人员的授权科目内，见 [MistakeReviewBff.Shared 授权模型](./bff-shared/MistakeReviewBff.md#授权模型)。教职人员仍可在本 Portal 和授权科目范围内代任意学生操作，这是现行产品规则。
- **已知边界**：教职记录只有手机号、尚未关联用户 ID（本人从未用短信登录完成关联）时，按用户 ID 校验不通过；这与 Teacher Portal `HomeworkController` 的现有行为一致。关联后（一次短信登录或管理员映射）即可使用。
- **部署与回退**：两个 Portal API 可按任意顺序部署；没有数据、迁移或配置变化，回退时重新部署旧版本即可（旧版本恢复旧的较弱校验）。

过滤器单元测试位于 `src/ruoyu.common/test/Ruoyu.Study.PortalAuthBff.Shared.Tests/StaffPortalAuthorizationFilterTests.cs`；实际 Program 的端点矩阵测试位于 `src/teacher_portal/backend/Tests/SharedMistakeStaffAuthorizationTests.cs` 与 `src/assistant_portal/backend/Tests/SharedMistakeStaffAuthorizationTests.cs`。

## 测试

`Ruoyu.Study.Common.Tests/Authentication/IdentityAuthenticationOptionsTests.cs` 覆盖必填字段、显式 HTTP opt-in、新旧 Issuer、错误 issuer/audience/signature、过期/未生效 Token、Issuer 去重、Cookie/Header 优先级和两种 claim 映射。（原 DocLibrary 测试另外证明中间件与手动验证共享迁移期 Issuer 规则；该测试已随 DocLibrary 迁出至 Doctheca 仓库，ADR-0012。）
