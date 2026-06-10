# 用户管理 — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/
├── Host/
│   ├── Controllers/AdminController.cs     # Admin API 控制器
│   ├── Models/AdminModels.cs              # 请求/响应模型
│   ├── AdminBootstrapOptions.cs           # Bootstrap 配置
│   └── AdminWebOptions.cs                 # 管理端配置
├── Domain/
│   ├── Validators/PasswordValidator.cs    # 管理员登录验证
│   ├── Validators/IPasswordPolicy.cs      # 密码策略
│   └── Services/AuditService.cs           # 审计日志
└── Database/
    ├── Entity/AccountEntity.cs
    ├── Entity/PasswordCredentialEntity.cs
    ├── Entity/UserLoginEntity.cs
    └── Repositories/IRepositories.cs
```

## 关键接口签名

```csharp
[HttpPost("session/login")] Task<IActionResult> Login(AdminLoginRequest request);
[HttpGet("session/me")] Task<IActionResult> GetCurrentSession();
[HttpPost("session/logout")] Task<IActionResult> Logout();
[HttpGet("users")] Task<IActionResult> GetUsers(string? username, string? phone, int? page, int? pageSize);
[HttpPost("users")] Task<IActionResult> CreateUser(AdminCreateUserRequest request);
[HttpPost("users/phone")] Task<IActionResult> CreatePhoneUser(AdminCreatePhoneUserRequest request);
[HttpPatch("users/{userId:guid}/remark")] Task<IActionResult> UpdateUserRemark(Guid userId, AdminUpdateRemarkRequest request);
[HttpPatch("users/{userId:guid}/nickname")] Task<IActionResult> UpdateUserNickname(Guid userId, AdminUpdateNicknameRequest request);
[HttpPatch("users/{userId:guid}/status")] Task<IActionResult> UpdateUserStatus(Guid userId, AdminUpdateStatusRequest request);
[HttpGet("users/{userId:guid}/login-history")] Task<IActionResult> GetUserLoginHistory(Guid userId, int? page, int? pageSize);
```

## 依赖的数据库表

- [accounts](../../database/tables/accounts.md)
- [password_credentials](../../database/tables/password_credentials.md)
- [user_logins](../../database/tables/user_logins.md)
- [login_histories](../../database/tables/login_histories.md)
- [audit_logs](../../database/tables/audit_logs.md)
