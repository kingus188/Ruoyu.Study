# 短信登录 — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/
├── Controllers/
│   └── AuthController.cs          # 认证相关 API 入口
├── Models/
│   └── AuthModels.cs              # SmsLoginRequest, LoginResponse, UserInfo, StudentInfo
└── Program.cs                     # gRPC 客户端注册、JWT 认证配置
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
```

## 依赖的数据库表/字段/索引

本服务不拥有数据库。相关数据由下游服务管理：
- Identity Service：用户账户表
- Student Service：学生档案表

## 数据流/调用链

```
POST /api/auth/sms-login
  → AuthController.SmsLogin()
    → AuthGrpcService.GetToken(sms credential)
    → StudentManagementGrpcService.GetStudentsByIdentityAccountId()
    → Mappings.GradeToName() 枚举映射
    → 返回 LoginResponse
```

## 关键设计决策和取舍理由

1. **Student Service 降级**：登录时学生查询失败不阻塞登录，因为用户可能尚未关联学生。这是业务需求而非技术妥协。
2. **send-sms-code 仅做格式校验**：当前不接入真实短信网关，仅校验手机号格式后返回 success=true。验证码的生成和验证由 Identity Service 在 sms-login 时完成，user_portal 不参与验证码的存储或校验。
3. **JWT Claims 提取**：同时检查 ClaimTypes.NameIdentifier 和 "sub" claim，兼容不同 Identity Provider 的 Token 格式。
