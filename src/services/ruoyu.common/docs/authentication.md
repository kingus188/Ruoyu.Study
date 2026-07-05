# 认证与授权共享组件

本文件描述 `ruoyu.common` 提供的 JWT 认证与授权基础设施。所有微服务（QuestionBank、DocLibrary 等）应复用这些组件，避免在各服务中重复实现或硬编码角色字符串。

源码位置：`src/services/ruoyu.common/src/Ruoyu.Study.Common/Authentication/`

## 1. JWT 体系背景

系统使用 **Identity 服务**（`QuantumZhou.Identity`）签发 JWT：

- **算法**：RS256（RSA 2048 非对称）
- **公钥分发**：通过 OIDC discovery（`/.well-known/openid-configuration`）和 JWKS 端点（`/.well-known/jwks`）发布
- **issuer**：`QuantumZhou.Identity`
- **audience**：`QuantumZhou.microservices`
- **过期**：Access Token 2 小时，Refresh Token 7 天

### JWT Claim 规范

| Claim Key | 来源 | 说明 |
|-----------|------|------|
| `sub` | Identity `ClaimsResolver` | 用户 ID（Guid 字符串） |
| `name` | Identity `ClaimsResolver` | 显示名 |
| `nickname` | Identity `ClaimsResolver`（可选） | 昵称 |
| `auth_method` | Identity `AuthController` | 认证方式（Password/Sms/WeChat/RefreshToken） |
| `role` | Identity `CallbackService` 从各 Portal 回调获取 | 角色（每个角色一个 claim，支持多角色） |
| `Permission` | 同上 | 权限（每个权限一个 claim） |

> 注：代码中用 `ClaimTypes.NameIdentifier` / `ClaimTypes.Role` 写入，但 `JwtSecurityTokenHandler` 自动映射为短名 `sub` / `role`。

### 角色字符串

由 [`RoleConstants`](./constants.md#roleconstants--角色) 统一定义：`student` / `teacher` / `assistant` / `admin`。比较时大小写不敏感。

## 2. ClaimsPrincipalExtensions — 用户身份提取

源码：`Authentication/ClaimsPrincipalExtensions.cs`

为 Controller / Endpoint 提供统一的用户身份提取方法，避免散落的 `User.FindFirst(...)` 写法不一致问题。

| 方法 | 返回类型 | 行为 |
|------|---------|------|
| `GetUserId()` | `string?` | 优先 `ClaimTypes.NameIdentifier`，兜底 `"sub"`；缺失返回 null |
| `GetRequiredUserId()` | `string` | 同上，但缺失抛 `UnauthorizedAccessException` |
| `GetRoles()` | `List<string>` | 同时读 `ClaimTypes.Role` 和 `"role"` claim，去重 |
| `IsInRole(string role)` | `bool` | 大小写不敏感的角色判定 |
| `IsInAnyRole(params string[] roles)` | `bool` | 任一角色匹配即返回 true |
| `IsStaff()` | `bool` | 是否为教职工（teacher/assistant/admin），等价 `IsInAnyRole(RoleConstants.StaffRoles)` |

### 使用示例

```csharp
using Ruoyu.Study.Common.Authentication;

// 在 endpoint 中提取 userId（缺失自动抛 401）
var userId = User.GetRequiredUserId();

// 角色判定
if (!User.IsStaff())
{
    throw new ForbiddenException("Only staff can modify tags");
}

// 修改/删除自己的 tag
if (tag.CreatedBy != User.GetUserId())
{
    throw new ForbiddenException("Can only modify your own tags");
}
```

## 3. RuoyuJwtBearerExtensions — JWT Bearer 配置扩展

源码：`Authentication/RuoyuJwtBearerExtensions.cs`

提供 `AddRuoyuJwtBearer` 扩展方法，封装 `AddAuthentication` + `AddJwtBearer` 的标准配置，避免各服务重复粘贴。

### 配置项

通过 `IConfiguration` 读取，约定键：

| 配置键 | 必填 | 默认值 | 说明 |
|--------|------|--------|------|
| `IdentityService:Authority` | 是 | — | Identity 服务基础 URL（如 `http://ruoyu-identity:8080`），用于 OIDC discovery |
| `IdentityService:Audience` | 否 | `QuantumZhou.microservices` | 预期的 audience |
| `IdentityService:RequireHttpsMetadata` | 否 | `false` | 是否强制 HTTPS 元数据（开发环境 false） |

### 验证参数

- `ValidateIssuer = true`，`ValidIssuer = "QuantumZhou.Identity"`
- `ValidateAudience = true`，`ValidAudience` 取自配置
- `ValidateLifetime = true`，`ClockSkew = 30s`
- `ValidateIssuerSigningKey = true`，密钥通过 OIDC JWKS 自动获取

### 使用示例

```csharp
using Ruoyu.Study.Common.Authentication;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddRuoyuJwtBearer(builder.Configuration);

var app = builder.Build();
app.UseAuthentication();
app.UseAuthorization();
```

### 环境变量映射（Docker）

`start.sh` 中注入：

```bash
-e IdentityService__Authority="http://ruoyu-identity:5002"
```

## 4. 已知未清理的硬编码（后续技术债）

以下位置仍硬编码角色字符串，未引用 `RoleConstants`，作为后续清理任务：

| 位置 | 硬编码内容 |
|------|----------|
| `src/teacher_portal/backend/TeacherWebApi/Controllers/AuthController.cs` | 5 处 `"teacher"` |
| `src/assistant_portal/backend/AssistantWebApi/Controllers/AuthController.cs` | 5 处 `"assistant"` |
| `src/services/ruoyu.common/src/Ruoyu.Study.MistakeReviewBff.Shared/MistakeReviewController.cs` | userId 提取写法不一致（两处） |
| `src/user_portal/backend/WebApi/Program.cs` 等 3 个 BFF | `AddJwtBearer` 配置三份重复，未使用 `AddRuoyuJwtBearer` |

后续应一次性替换为 `RoleConstants` + `ClaimsPrincipalExtensions` + `AddRuoyuJwtBearer`，消除重复。

## 5. 测试覆盖

测试位置：`test/Ruoyu.Study.Common.Tests/`

| 测试文件 | 覆盖范围 |
|----------|---------|
| `Authentication/ClaimsPrincipalExtensionsTests.cs` | GetUserId（有/无 sub/NameIdentifier）、GetRequiredUserId（缺失抛异常）、GetRoles（多角色/无角色）、IsInRole（大小写不敏感）、IsInAnyRole、IsStaff（teacher/assistant/admin/student/null） |
