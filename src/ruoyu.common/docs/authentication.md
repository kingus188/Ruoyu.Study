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
| `AdminAudience` | 否 | Admin AppId 受众（Teacher/Assistant 管理端与 Mistake，见下）；可列出多个应用 id（逗号、分号或空白分隔，例如 Ruoyu.Admin 的 `ADMIN` 应用与各 Portal 管理端应用，ADR-0030），每个都须精确匹配；空白视为未配置 |
| `AdminApiStrictAudience` | 否 | 收紧开关（默认 `false`，见下）：`true` 时 `RuoyuAdminApi` 策略只保留 Admin AppId 受众 scheme，共享受众令牌不再通过管理端；布尔语义由配置绑定判定，非法值启动失败 |
| `MistakeApiStrictAuth` | 否 | Mistake 入站认证收紧开关（默认 `false`，见下）：`true` 时 Mistake 的 `/api/*` 端点组要求已认证主体；非法值启动失败 |
| `MistakeApiResourceAuth` | 否 | Mistake 逐资源授权开关（默认 `false`，见下，ADR-0013）：`true` 时在已认证主体之上实施学生归属 + 教职代办的端点 × 主体矩阵；要求 `MistakeApiStrictAuth=true`，否则启动失败；非法值启动失败 |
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

默认和 Admin scheme 仅以 `Issuer` 与 `AdditionalValidIssuers` 的去空、去重列表按 Ordinal 精确校验 token issuer。Authority 的 discovery metadata 用于获取签名密钥，不自动增加可接受的 issuer；保持真实 Authority 而单独误配 Issuer 时，该真实 token 仍被拒绝（除非其 issuer 已显式列入迁移窗口）。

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

## Admin AppId 受众兼容窗口（IKJ8PJ）

Teacher Portal 与 Assistant Portal 的管理控制器（`api/admin/*`，实际 Admin 消费方为外部仓库 Ruoyu.Admin 的代理转发）以及 Mistake 的 `/api`（Portal 管理端转发管理员令牌，ADR-0030）通过 `AddRuoyuAdminAudienceJwtBearer` 额外注册 `RuoyuAdminAudience` JWT Bearer scheme 和 `RuoyuAdminApi` 授权策略。策略按顺序尝试默认共享受众 scheme 与 Admin AppId 受众 scheme，仍统一要求 `role=admin`；两条路径都完整执行既有 Authority/Issuer/JWKS 签名、有效期与 ClockSkew 校验。

- 新受众值来自 `IdentityService:AdminAudience`（部署上取 `register-apps.sh` 签发的 `IDENTITY_APP_ID_ADMIN`；裸键 `IDENTITY_APP_ID_ADMIN` 也可作为配置来源，`AdminAudience` 优先）。它可以列出多个应用 id：Portal 管理端（ADR-0030）以管理员自己的 SignaCore 访问令牌调用 Mistake，令牌受众是该管理端应用，因此 Mistake 须同时列出 `ADMIN` 与管理端应用。只接受逐个精确匹配：通配、任意应用 AppId、未验证自报 header 或仅凭 `role` 都不能通过。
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

## Mistake 入站认证兼容窗口（IKJEIC）

Mistake Host 通过 `AddRuoyuJwtBearer` + `AddRuoyuAdminAudienceJwtBearer` 接入同一共享信任快照，是第七个共享认证组件消费者（ADR-0008 第 2、7 条的 2026-09-30 修订）。与 Portal 不同，Mistake 不设全局 `RequireAuthenticatedUser` fallback policy：`/api/*` 全部 18 个业务端点默认处于匿名兼容窗口，由 `IdentityService:MistakeApiStrictAuth`（环境键 `IdentityService__MistakeApiStrictAuth`）在启动快照中收紧。

| 配置 | 端点 | 请求 | 结果 |
|---|---|---|---|
| strict=false（默认） | `/api/*` | 匿名或任意令牌 | 到达端点；行为与基线一致（令牌验证失败视为匿名，不拒绝请求） |
| strict=false | `/api/*` | 有效共享受众或 Admin AppId 受众令牌 | 到达端点，主体解析入 `HttpContext.User`，无任何角色/归属判定 |
| strict=true | `/api/*` | 匿名 | 401 |
| strict=true | `/api/*` | issuer/受众/签名/寿命任一无效 | 401 |
| strict=true | `/api/*` | 有效共享受众令牌，或有效 Admin AppId 受众令牌（已配置 `AdminAudience`） | 到达端点（认证-only 策略 `MistakeApiAuthenticatedUser`，无角色要求） |
| 任意 strict | `/`（根）与后续健康端点 | 任意 | 匿名 |
| strict=false | 启动 | 未配置或不完整的 `IdentityService` | 正常启动、不校验、不访问 JWKS（Local 模式无需 Identity 亦可启动） |
| strict=true | 启动 | Authority/Issuer/Audience 任一缺失 | 启动显式失败，错误只引用配置键（不产生静默全 401 面） |

`MistakeApiStrictAuth` 非法值（非 `true`/`false`）在数据库访问前以键名拒绝启动。开关为启动快照，变更须重启；回滚 = 置 `false` 重启即恢复匿名窗口，无数据迁移。强制启用时点不在本窗口范围内。

## Mistake 逐资源授权窗口（IKJEPZ，ADR-0013）

在 strict 认证之上，`IdentityService:MistakeApiResourceAuth`（环境键 `IdentityService__MistakeApiResourceAuth`，默认 `false`，启动快照）为全部 18 个 `/api` 端点叠加学生归属 + 教职代办的逐资源授权矩阵，请求参数（`studentId`、`reviewerId`、对象路径）不再赋权。

| 配置 | 结果 |
|---|---|
| resource=false（默认） | 全部端点行为与基线 `91fb253e` 逐字节一致（strict 语义保持切片①原样），无任何授权判定 |
| resource=true 且 MistakeApiStrictAuth=false | 启动显式失败，错误仅引用两个配置键（资源授权以已认证主体为前提） |
| resource=true 且信任配置缺失/不完整 | 启动显式失败（沿用切片①校验） |
| resource=true | 主体分类（role 声明，大小写不敏感，两个已接受 scheme 同规则）：Admin（`admin`）/ Staff（`teacher` 或 `assistant`）/ Learner-side（其余已认证主体，含无 role 声明令牌） |

Learner-side 的允许学生集经 `IUploadSourceGateway` 调 Student `GetStudentsByIdentityAccountId(sub)` 按请求解析、不缓存；归属解析不可用（Student 能力禁用、调用失败或超时）时学生范围请求失败关闭返回明确不可用（503 语义），绝不回退为空集合放行；映射为空账号的学生范围访问 403。授权失败一律 403；端点 × 主体 × 结果矩阵、启用前置与回滚由 `src/services/ruoyu.mistake/docs/development/Deployment.md` 安全矩阵承载。

调用方令牌透传：共享 `Ruoyu.Study.MistakeBff.HttpClients` 的 `AddMistakeHttpClient` 注册 `MistakeBearerPassThroughHandler`——仅当 Portal 当前请求携带 `Authorization: Bearer` 头时向 Mistake 透传同一 Bearer；无则不附加任何头；不缓存、不改写、不落盘，非 Bearer scheme 不透传。三个 Portal 无需代码改动即获得该行为。消费者 claim 映射与 Portal 现行选择一致（默认 inbound claim 映射，`sub`/`role` 可经 `ClaimTypes.NameIdentifier`/`ClaimTypes.Role` 读取）。

Exception accepted by the maintainer on 2026-11-04 (tracker [IKSU9H](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKSU9H)): User Portal's AI Tutor learning callbacks arrive without the student's Bearer, so the BFF keeps the originating chat's `Authorization` value in its in-memory capability lease for at most five minutes (never past the login token's expiry) and sets it on the inbound request only while one callback read runs. The handler itself still does not cache it. See [AI Tutor learning tools](../../user_portal/docs/modules/AiTutor/LearningTools.md).

真实管线验收测试（真实 JwtBearer 管线 + 测试签名密钥 + WebApplicationFactory，含 strict=true/strict=false 正负矩阵与主体解析断言）位于 `src/services/ruoyu.mistake/src/Tests/Ruoyu.Study.Mistake.Service.Tests/MistakeApiStrictAuthTests.cs`；逐资源授权矩阵测试（18 端点 × Learner/Staff/Admin、主体绑定、失败关闭、列表缺省范围）位于同目录 `MistakeApiResourceAuthTests.cs`；启动快照与无 JWKS 访问的子进程测试位于同目录 `MistakeApiStrictAuthStartupTests.cs` 与 `MistakeApiResourceAuthStartupTests.cs`；透传测试位于 `src/ruoyu.common/test/Ruoyu.Study.MistakeBff.HttpClients.Tests/MistakeBearerPassThroughHandlerTests.cs`。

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
- **第二层防护**：Mistake 自身的逐资源授权（`MistakeApiResourceAuth`，见上节）仍默认关闭，本规则不依赖它。
- **部署与回退**：两个 Portal API 可按任意顺序部署；没有数据、迁移或配置变化，回退时重新部署旧版本即可（旧版本恢复旧的较弱校验）。

过滤器单元测试位于 `src/ruoyu.common/test/Ruoyu.Study.PortalAuthBff.Shared.Tests/StaffPortalAuthorizationFilterTests.cs`；实际 Program 的端点矩阵测试位于 `src/teacher_portal/backend/Tests/SharedMistakeStaffAuthorizationTests.cs` 与 `src/assistant_portal/backend/Tests/SharedMistakeStaffAuthorizationTests.cs`。

## 测试

`Ruoyu.Study.Common.Tests/Authentication/IdentityAuthenticationOptionsTests.cs` 覆盖必填字段、显式 HTTP opt-in、新旧 Issuer、错误 issuer/audience/signature、过期/未生效 Token、Issuer 去重、Cookie/Header 优先级和两种 claim 映射。（原 DocLibrary 测试另外证明中间件与手动验证共享迁移期 Issuer 规则；该测试已随 DocLibrary 迁出至 Doctheca 仓库，ADR-0012。）
