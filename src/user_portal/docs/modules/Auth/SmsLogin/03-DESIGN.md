# 短信登录 — 设计说明 (DESIGN)

> **共享库文档引用**：SendSmsCode / SmsLogin 中调用的 Identity HTTP 服务（验证码发送、token 交换）和学生列表拉取由共享库 `Ruoyu.Study.PortalAuthBff.Shared` 提供（`IIdentitySmsService` / `IIdentityTokenExchange` / `IStudentInfoFetcher`），单一事实源位于 [common BFF 共享库文档 — PortalAuthBff](../../../../../services/ruoyu.common/docs/bff-shared/PortalAuthBff.md)。本文档仅保留 user_portal 视角的设计取舍（学生直接登录、不继承 SSO 基类）。

## 本功能在项目中的目录与文件结构

```
backend/
├── Controllers/
│   └── AuthController.cs          # user_portal 本地 Controller（不继承 PortalSsoControllerBase，无 SSO 业务）
├── Models/
│   └── AuthModels.cs              # SmsLoginRequest, LoginResponse, UserInfo, StudentInfo
└── Program.cs                     # 注册共享服务（IIdentitySmsService / IIdentityTokenExchange / IStudentInfoFetcher）
```

## 关键接口签名和数据结构定义

```csharp
// AuthController.cs
[Route("api/auth")]
public class AuthController : ControllerBase
{
    [HttpPost("send-sms-code")] [AllowAnonymous]
    IActionResult SendSmsCode(SmsSendCodeRequest request);

    [HttpPost("sms-login")] [AllowAnonymous]
    Task<IActionResult> SmsLogin(SmsLoginRequest request, CancellationToken ct);

    [HttpGet("me")]
    Task<IActionResult> Me(CancellationToken ct);
}

// AuthModels.cs
public class SmsLoginRequest { string Phone; string Code; }
public class SmsSendCodeRequest { string Phone; }
public class LoginResponse { bool Success; string Message; string? AccessToken; ... }
public class UserInfo { string UserId; string Username; string AuthMethod; }
public class StudentInfo { string Id; string Name; int Grade; string GradeName; bool IsDefault; }

// Identity HTTP 集成 DTO（仅 AuthController 内部使用）
public class IdentityTokenRequest { string GrantType; string? Phone; string? Code; }
public class IdentityTokenResponse { bool Success; string Message; string AccessToken; string RefreshToken; long ExpiresIn; long ExpiresAt; IdentityUserInfo? UserInfo; }
public class IdentityUserInfo { string UserId; string Username; string AuthMethod; }
```

## 依赖的数据库表/字段/索引

本服务不拥有数据库。相关数据由下游服务管理：
- Identity Service：用户账户表
- Student Service：学生档案表

## 数据流/调用链

```
POST /api/auth/sms-login
  → AuthController.SmsLogin()
    → HttpClient POST {IdentityService:Authority}/api/auth/token
        请求头: X-Admin-AppId / X-Admin-AppSecret（来自 IdentityService:AppId/AppSecret 配置，可选）
        请求体: { grant_type: "sms", phone, code }
    → StudentLearningGrpcService.GetStudentsByIdentityAccountId()
    → Mappings.GradeToName() 枚举映射
    → 返回 LoginResponse
```

## 关键设计决策和取舍理由

1. **Student Service 降级**：登录时学生查询失败不阻塞登录，因为用户可能尚未关联学生。这是业务需求而非技术妥协。
2. **send-sms-code 仅做格式校验**：当前不接入真实短信网关，仅校验手机号格式后返回 success=true。验证码的生成和验证由 Identity Service 在 sms-login 时完成，user_portal 不参与验证码的存储或校验。
3. **JWT Claims 提取**：同时检查 ClaimTypes.NameIdentifier 和 "sub" claim，兼容不同 Identity Provider 的 Token 格式。
4. **Identity 去 gRPC Phase 1**：SmsLogin 改用 HTTP `POST /api/auth/token` 调用 Identity，移除 `QuantumZhou.Identity.Contract` 项目引用与 `AuthGrpcService.AuthGrpcServiceClient` gRPC 客户端注册。AppId/AppSecret 通过 `X-Admin-AppId` / `X-Admin-AppSecret` 请求头传递（与 Identity GatewayController 一致），未配置时不发送头部（Identity 端网关验证可选）。HTTP 错误（HttpRequestException / 非 2xx）映射为 502，与原 RpcException 行为一致。Student/Mistake gRPC 客户端不在本次改造范围。
