# QuantumZhou.Identity (身份与鉴权微服务)

## 1. 项目概述

本项目为 QuantumZhou 系统中的统一身份与鉴权微服务（Identity Provider）。
它的核心职责是集中处理所有用户的认证请求，并在验证通过后签发标准化的 JWT (JSON Web Token)。下游各业务微服务通过解析该 Token 来获取用户身份和权限。

**设计原则：原生、无依赖、高扩展性。**
本服务完全基于 .NET 8 原生的 `System.IdentityModel.Tokens.Jwt` 和 ASP.NET Core 原生的认证体系构建，不依赖任何第三方臃肿的 Auth 框架，保持轻量级和纯粹性。

---

## 2. 核心架构设计

本架构采用 **“中心化认证颁发 + 去中心化无状态校验”** 的标准微服务安全模式。

### 2.1 网络边界与暴露策略 (隐藏在网关后的 BFF 模式)

`Auth` 作为一个核心且敏感的微服务，其安全级别要求极高。因此，在本架构中，`Auth` 是一个**纯内部的 gRPC 服务，绝对不暴露给公网**。

- **调用流程**：前端浏览器（或 App）调用 WebApi（网关）的对外接口（如 `POST /api/login`）。WebApi 接收到请求并进行初步校验后，在内网发起 gRPC 调用，请求 `Auth` 服务的 `GetToken` 方法。`Auth` 服务签发 JWT 返回给 WebApi，WebApi 再将该 JWT 传递给浏览器。
- **核心优势**：
  1. **极度安全**：Identity 服务（及其背后的密码库、RSA 私钥）完全隔离在内网 VPC 中，从物理网络层面免疫了来自公网的直接端口扫描和 DDoS 攻击。
  2. **避免跨域 (CORS)**：前端只需和单一的 WebApi 网关域名打交道，无需处理复杂的跨域凭证问题。
  3. **流量管控**：WebApi 网关可以作为第一层防线，执行 IP 封禁、高频限流等操作，确保只有干净的请求才能触达内网的 Identity 服务。

**唯一例外**：Identity 服务暴露的公钥发现接口 `/.well-known/jwks`，可以配置为允许内网所有微服务（包括 WebApi）免鉴权读取，但不暴露给外网。

---

**【重要隔离声明：零代码引用】**
业务微服务（如订单系统、商品服务等）**绝对不会、也完全不需要**在项目依赖（csproj）中引用 `Auth` 服务的任何 Assembly（程序集）。
它们之间唯一的联系，仅仅是业务微服务在启动时，通过标准的 HTTP 协议去请求 Identity 服务暴露的一个公开的 JSON 格式接口（`/.well-known/jwks`），以此来拉取公钥。在此之后，业务微服务完全依靠自己内部的 .NET 8 原生组件来校验 JWT 签名。这种设计保证了服务之间 100% 的物理与代码隔离。

### 2.2 数据源与签发决策 (谁来告知 Identity 服务如何签发)

**Identity 服务必须拥有独立的数据库访问权限，它是系统中唯一掌握“本地用户画像与权限映射”的真理之源 (Source of Truth)。**

即使系统支持多种外部登录方式（如微信扫码、手机验证码、OAuth2），Identity 服务依然需要有自己的数据库，原因在于**“身份认证 (Authentication)”可以外包，但“系统权限 (Authorization)”必须自己管**。

它的核心数据流如下：
1. **认证阶段 (Authentication)**：
   - *如果是账密登录*：Identity 服务直接去 `Users` 表查密码 Hash。
   - *如果是微信登录*：Identity 服务拿着 Code 去调微信接口，拿到微信 `OpenId`，然后去本地的 `UserLogins` 映射表里查这个 `OpenId` 绑定的是哪个本地用户。
2. **授权装配阶段 (Authorization Payload)**：无论用户是怎么证明“我是用户A”的，只要确认了他是本地的 `UserId: 1001`，Identity 服务就会去本地的 `UserRole` 和 `RolePermission` 表里查出该用户在**本系统内**的业务权限（如 `Admin`, `order:create`）。外部系统（如微信）不可能知道该用户在你的电商系统里有什么权限。
3. **签发阶段**：Identity 服务将查出的全部权限碎片打包进统一格式的 JWT，用自己的私钥签名，返回给网关。

这种设计的核心在于：**权限的查询在登录瞬间完成并快照（Snapshot）在 Token 中，下游业务微服务只认 Token，不查数据库。**

### 2.3 业务解耦：如何让 Identity 服务成为通用基座 (Zero-Code Change)

为了让 `Auth` 服务能支持多个完全不同的业务系统（例如一个用来管学习错题，另一个用来管电商），而不必每次新增业务 Rule 都去修改 Identity 服务的代码，我们采用**“通用权限模型 + 动态装配”**的设计：

1. **抽象数据模型**：Identity 数据库中的权限表不应该硬编码具体的业务逻辑，而是采用通用的键值对设计：
   - `UserClaims` 表：`UserId`, `ClaimType`, `ClaimValue` (例如 `ClaimType="Rule", ClaimValue="mistake:upload"`)
2. **基于配置的 Scope 过滤**：客户端（如网关）在请求 Login 时，可以带上当前系统的标识（例如 `Scope = "study_system"` 或 `AppId = "app_1"`）。Identity 服务在签发 JWT 时，只去数据库拉取与该 `Scope` 关联的通用的 Claims 集合，原封不动地塞进 JWT。
3. **业务系统主动注册与回调注入 (高级扩展/解耦)**：如果连权限数据都不想存在 Identity 数据库里，完全交还给业务系统自己管，Identity 服务可以实现一套**“动态回调注册中心”**机制。这也是现代微服务架构中**服务发现 (Service Discovery)** 思想的一种应用：
   - **动态接入注册**：Identity 服务不应在数据库中硬编码或静态配置各业务系统的回调地址。相反，业务系统（如 `study_system` 或 `ecommerce_system`）在启动时，或通过定时心跳机制，主动调用 Identity 服务的注册接口（如 `POST /api/register_callback`），向 Identity 提交自己的 `AppId`、用于防伪造的安全密钥 `AppSecret`，以及动态生成的内部回调地址（`CallbackUrl`）。Identity 收到后，将其缓存在内存或高速缓存（如 Redis）中，并设定一定的 TTL（生存时间）。
   - **防非法调用与鉴权**：网关在请求登录或获取 Token 时，必须携带 `AppId` 和通过 `AppSecret` 计算的签名（或直接作为 Header 传递）。如果身份不合法，Identity 服务直接拒绝，防止未授权的外部系统“蹭”登录服务。
   - **动态回调与降级容错**：Identity 服务验证账号成功后，检查该 `AppId` 是否有当前存活的回调注册记录。
     - *如果有存活记录且调用成功*：Identity 将请求转发到业务系统注册的 `CallbackUrl`，业务系统返回包含用户具体业务权限的 JSON 数组（如 Rule、自定义 Role 等），Identity 服务将这些内容全部追加到 JWT 的 Claims 中。
     - *如果未注册、注册过期或者回调超时/失败*：Identity 服务实施**优雅降级 (Graceful Degradation)**，跳过外部权限注入。此时签发的 JWT 仅包含最基础的身份信息（如 `UserId`、基础系统 `Role`），但不包含任何细粒度的业务自定义 Claim。业务系统拿到这个基础 Token 后，只能进行最基本的登录状态确认，无法通过更严格的业务策略拦截。

通过这种“动态主动注册 + 安全校验 + 动态回调容错”的模式，Identity 服务彻底变成了一个安全、干净、健壮的**“纯粹的基础设施”**。无论未来公司扩展出多少个全新的业务线，Identity 服务都**不仅不用改一行代码，连配置文件和数据库记录都不用改**。业务系统自己控制着何时、如何把自己的规则注入到 Token 中，实现了完全的解耦。

```mermaid
sequenceDiagram
    participant Client as 客户端 (浏览器/App)
    participant WebApi as WebApi / 网关层
    participant Auth as Identity 微服务 (中心化认证)
    participant Microservice as 业务微服务 (如 Mistake)

    Note over Client,Auth: 1. 认证与颁发凭证
    Client->>WebApi: 发起登录请求 (如账密/验证码)
    WebApi->>Auth: gRPC 调用对应的 Login 接口
    Auth->>Auth: 验证凭据，签发标准 JWT
    Auth-->>WebApi: 返回 JWT 字符串
    WebApi-->>Client: 200 OK, 返回 Token

    Note over Client,Microservice: 2. 业务请求透传与去中心化校验
    Client->>WebApi: HTTP 请求携带 Header [Authorization: Bearer Token]
    WebApi->>WebApi: 自动提取 Token
    WebApi->>Microservice: gRPC 调用 (将 Token 放入 Metadata 透传)
    Microservice->>Microservice: 本地原生 JwtBearer 中间件校验签名 (无需请求 Auth)
    Microservice->>Microservice: [Authorize] 拦截器校验权限并提取 UserId
    Microservice-->>WebApi: 返回业务数据
```

---

## 3. 多种鉴权方式的扩展性支持

当前架构原生支持未来向**多种鉴权方式（Multi-Authentication Methods）**的演进。无论未来引入何种登录方式，架构都能保持高度的一致性和扩展性：

### 3.1 统一的凭证出口与接入点 (基于 GrantType 模式)
为了避免“每增加一种登录方式就增加一个新接口（如 LoginByPassword, LoginByWeChat）”这种不优雅的硬编码设计，Identity 服务对外只暴露**唯一的一个通用 Token 接口**（如 `POST /connect/token` 或 gRPC 的 `GetToken`）。

这借鉴了 OAuth 2.0 的 `grant_type` 设计思想。客户端在请求时，通过传入不同的 `grant_type` 来告诉 Identity 服务当前使用的是哪种认证方式：
- **账密登录**：`grant_type = "password"`, 携带 `username` 和 `password`。
- **微信扫码**：`grant_type = "wechat_code"`, 携带微信的 `code`。
- **短信验证码**：`grant_type = "sms"`, 携带 `phone` 和 `code`。
- **刷新 Token**：`grant_type = "refresh_token"`, 携带旧的 `refresh_token`。

在 Identity 服务内部，采用**策略模式 (Strategy Pattern)**：
定义一个 `IIdentityValidator` 接口，每新增一种登录方式，只需新增一个实现了该接口的验证类（如 `WeChatValidator`）。Identity 服务根据 `grant_type` 自动路由到对应的验证器。
这样，Identity 服务的接口协议被完全固化，新增登录方式符合**开闭原则 (OCP)**，只需增加扩展类，无需修改核心路由与发证逻辑。

最终，不管哪个 Validator 验证成功，它们都会返回一个内部统一的 `LocalUserId`。然后 Identity 服务接管后续的权限查询（或 Webhook 调用）并统一签发标准 JWT。下游的业务微服务完全不感知登录方式的差异。

### 3.2 灵活的 Claim 声明机制
如果未来需要区分不同的客户端类型（如 App 端、Web 端、第三方开放 API），Identity 服务可以在签发 JWT 时，通过追加不同的 `Claim`（例如 `ClientType`, `AuthMethod`, `Scope`）来进行标记。下游微服务可以利用 ASP.NET Core 原生的**基于策略的授权 (Policy-based Authorization)** 进行精细化拦截。

### 3.3 多重认证方案共存 (Authentication Schemes)
如果在极少数场景下，某些微服务除了接受内部签发的 JWT，还需要接受外部系统（如直接接受微信的 AccessToken，或 API Key 调用），ASP.NET Core 原生支持注册多个 Authentication Scheme：
```csharp
builder.Services.AddAuthentication(defaultScheme: "Bearer")
    .AddJwtBearer("Bearer", options => { /* 内部 JWT 配置 */ })
    .AddJwtBearer("ExternalOIDC", options => { /* 外部 OIDC 配置 */ })
    .AddApiKeySupport("ApiKey", options => { /* API Key 配置 */ });
```
通过 `[Authorize(AuthenticationSchemes = "Bearer,ApiKey")]` 即可轻松实现多方案并存。

---

## 4. 基于 RSA + JWKS 的高安全鉴权落地指南

为追求极致的安全性与架构的优雅性，本架构采用 **启动时动态生成 RSA 密钥对 + JWKS (JSON Web Key Set) 动态发现** 的机制。
这种方式下，私钥永远不落地、不离开 Identity 服务的内存，下游微服务也无需配置任何密钥，通过标准的 OIDC 协议自动拉取公钥验证。

### 4.1 Identity 微服务：动态生成密钥与发布 JWKS

在 `QuantumZhou.Identity` 启动时，自动生成 RSA 密钥对，并暴露 `/.well-known/jwks` 接口供其他服务拉取公钥。

```csharp
// Identity 服务的 Program.cs (简化示例)
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;

var builder = WebApplication.CreateBuilder(args);

// 1. 启动时在内存中生成 RSA 密钥对
var rsa = RSA.Create(2048);
var rsaKey = new RsaSecurityKey(rsa) { KeyId = Guid.NewGuid().ToString() };

// 2. 注册为单例，供发证时使用
builder.Services.AddSingleton(rsaKey);

var app = builder.Build();

// 3. 暴露 JWKS 公钥发现接口
app.MapGet("/.well-known/jwks", (RsaSecurityKey key) =>
{
    var jwk = JsonWebKeyConverter.ConvertFromRSASecurityKey(key);
    jwk.Use = "sig";
    return Results.Ok(new { keys = new[] { jwk } });
});

// 4. 模拟登录并签发包含 Rule (角色/权限) 的 Token
app.MapPost("/api/login", (RsaSecurityKey key) =>
{
    // 假设这是从数据库查出的用户信息与权限集合
    var userId = "student_12345";
    var roles = new[] { "Student", "PremiumMember" }; 
    var rules = new[] { "mistake:upload", "mistake:delete_own", "question:view" }; // 细粒度权限标识

    // 构造 Claims (身份碎片)
    var claims = new List<Claim>
    {
        new Claim(JwtRegisteredClaimNames.Sub, userId),
        new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
    };

    // 写入 Roles (角色)
    foreach (var role in roles)
    {
        claims.Add(new Claim(ClaimTypes.Role, role));
    }

    // 写入 Rules (细粒度权限/规则)，也可以自定义 ClaimType 如 "Rule" 或 "Permission"
    foreach (var rule in rules)
    {
        claims.Add(new Claim("Permission", rule));
    }

    var credentials = new SigningCredentials(key, SecurityAlgorithms.RsaSha256);
    var token = new JwtSecurityToken(
        issuer: "QuantumZhou.Identity",
        audience: "QuantumZhou.microservices",
        claims: claims,
        expires: DateTime.UtcNow.AddHours(2),
        signingCredentials: credentials);

    return Results.Ok(new { token = new JwtSecurityTokenHandler().WriteToken(token) });
});

app.Run();
```

### 4.2 业务微服务：零密钥配置自动发现

下游业务微服务（如订单服务）的 `appsettings.json` 中**不需要配置任何 SecretKey**。只需配置 Identity 服务的地址，JwtBearer 中间件会自动去拉取并缓存公钥。

```csharp
// 业务微服务的 Program.cs
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        // 指向 Identity 服务的 JWKS 地址
        options.MetadataAddress = "http://identity-service-address/.well-known/jwks";
        options.RequireHttpsMetadata = false; // 开发环境可设为 false

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = "QuantumZhou.Identity",
            ValidateAudience = true,
            ValidAudience = "QuantumZhou.microservices",
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true
            // 注意：这里不需要手动配置 IssuerSigningKey，中间件会通过 JWKS 自动解析公钥
        };
    });
builder.Services.AddAuthorization(); 

var app = builder.Build();

// 必须放在 MapGrpcService 之前
app.UseAuthentication();
app.UseAuthorization();
```

### 4.4 在 WebApi 网关层的前置拦截 (可选优化)

除了在最底层的微服务中进行拦截，为了提升系统性能和安全性，通常建议在流量入口处——即 `WebApi` 网关层，就进行第一道防线的拦截。

由于 WebApi 也处于 .NET 8 生态中，它的配置方式与下游微服务**完全一致**：
1. WebApi 同样配置 `AddJwtBearer` 并将 `MetadataAddress` 指向 Identity 服务。
2. 在 WebApi 的 Controller 上，直接使用 `[Authorize]` 或 `[Authorize(Policy = "...")]`。

**优势**：
如果一个非法用户（Token 过期或权限不足）尝试调用接口，请求在 WebApi 网关层就会被直接拒绝返回 `401/403`，根本不会发起对底层 gRPC 微服务的内网调用，极大地节省了内网带宽和底层微服务的计算资源。

在业务微服务中，业务代码完全不受密钥管理方式的影响。你不仅可以使用基于**角色 (Role)** 的拦截，更可以通过配置策略来实现基于**规则/细粒度权限 (Rule/Permission)** 的拦截。

首先，在业务微服务的 `Program.cs` 中注册策略 (Policy)：

```csharp
// 业务微服务 (如 Mistake) 的 Program.cs
builder.Services.AddAuthorization(options =>
{
    // 定义一个策略：要求 Token 中必须包含 "Permission" Claim，且值为 "mistake:delete_own"
    options.AddPolicy("CanDeleteMistake", policy => 
        policy.RequireClaim("Permission", "mistake:delete_own"));
        
    // 你还可以组合多个规则
    options.AddPolicy("MustBePremiumOrAdmin", policy =>
        policy.RequireAssertion(context => 
            context.User.HasClaim(ClaimTypes.Role, "Admin") || 
            context.User.HasClaim("Rule", "IsPremium")));
});
```

接着，在 gRPC 的 Service 实现类中，使用原生的 `[Authorize]` 标签即可：

```csharp
using Microsoft.AspNetCore.Authorization;

[Authorize] // 基础拦截器：没带合法 Token 的请求直接拒绝
public class MistakeServiceImpl : MistakeGrpcService.MistakeGrpcServiceBase
{
    public override async Task<MistakeDto> UploadMistake(UploadMistakeRequest request, ServerCallContext context)
    {
        // 从 Context 原生提取 JWT 里的真实用户 ID
        var realStudentId = context.GetHttpContext().User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        
        // 业务逻辑...
    }

    // 粗粒度：基于角色拦截
    [Authorize(Roles = "Teacher,Admin")] 
    public override async Task<BoolResponse> MarkMistakeProcessed(...) { ... }

    // 细粒度：基于你自定义的 Rule/Policy 拦截
    [Authorize(Policy = "CanDeleteMistake")]
    public override async Task<BoolResponse> DeleteMistake(...) { ... }
}
```