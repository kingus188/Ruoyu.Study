# 短信登录 — 设计说明 (DESIGN)

> **共享库文档引用**：SendSmsCode / SmsLogin 中调用的 Identity HTTP 服务（验证码发送、token 交换）和学生列表拉取由共享库 `Ruoyu.Study.PortalAuthBff.Shared` 提供（`IIdentitySmsService` / `IIdentityTokenExchange` / `IStudentInfoFetcher`），单一事实源位于 [common BFF 共享库文档 — PortalAuthBff](../../../../../services/ruoyu.common/docs/bff-shared/PortalAuthBff.md)。本文档仅保留 teacher_portal 子类特有的设计取舍。

## 本功能在项目中的目录与文件结构

```
backend/
├── Controllers/AuthController.cs          # teacher_portal 子类（继承 PortalSsoControllerBase）
├── Database/TeacherDbService.cs           # 数据服务：IsTeacherByPhone, UpdateUserId, GetSubjectsByUserId
├── Services/TeacherRoleStore.cs           # IRoleStore 实现，包装 TeacherDbService
└── Program.cs                             # 注册共享服务（IIdentitySmsService / IIdentityTokenExchange / IStudentInfoFetcher / IRoleStore）
```

## 关键接口签名和数据结构定义

```csharp
// AuthController.cs（teacher_portal 子类）
[HttpPost("send-sms-code")]
[AllowAnonymous]
async Task<IActionResult> SendSmsCode(SmsSendCodeRequest request)  // 调用 _smsService.SendAsync(phone, "teacher")

[HttpPost("sms-login")]
[AllowAnonymous]
async Task<IActionResult> SmsLogin(SmsLoginRequest request, CancellationToken ct)  // 调用 _tokenExchange + RoleStore + _fetcher

// TeacherRoleStore.cs（IRoleStore 实现）
Task<bool> IsRoleByUserIdAsync(string userId, CancellationToken ct)   // 包装 TeacherDbService.IsTeacherByUserId
Task<bool> IsRoleByPhoneAsync(string phone, CancellationToken ct)     // 包装 TeacherDbService.IsTeacherByPhone
Task UpdateUserIdAsync(string phone, string userId, CancellationToken ct)  // 包装 TeacherDbService.UpdateUserId

// 请求模型（teacher_portal 本地）
class SmsSendCodeRequest { string Phone }
class SmsLoginRequest { string Phone; string Code }
class TeacherLoginResponse { bool Success; string? Token; string? RefreshToken; string? UserId; List<StudentInfo> Students; ... }
```

## 依赖的数据库表/字段/索引

- [teacher_accounts](../../database/tables/teacher_accounts.md)：通过 phone 查询教师记录，更新 user_id
- [teacher_subjects](../../database/tables/teacher_subjects.md)：通过 user_id 查询教师科目

## 数据流/调用链

```
Frontend
  │
  ├─ POST /api/auth/send-sms-code ──> AuthController.SendSmsCode
  │                                    └─ IIdentitySmsService.SendAsync(phone, "teacher")  [共享库]
  │
  └─ POST /api/auth/sms-login ─────> AuthController.SmsLogin
                                       ├─ TeacherRoleStore.IsRoleByPhoneAsync (local DB)
                                       ├─ IIdentityTokenExchange.ExchangeAsync(...)  [共享库]
                                       ├─ TeacherRoleStore.UpdateUserIdAsync (local DB)
                                       ├─ TeacherDbService.GetSubjectsByUserId (local DB)
                                       └─ IStudentInfoFetcher.FetchAsync(userId)  [共享库]
```

## 关键设计决策和取舍理由

1. **teacher_portal 子类继承 PortalSsoControllerBase**：共享基类提供 SSO/Callback/CheckTeacher 端点，子类提供 `Role="teacher"` / `LocalStoragePrefix="teacher"` / `DefaultOrigin` / `RoleFieldName="isTeacher"` 四个抽象属性。
2. **TeacherRoleStore 包装 TeacherDbService**：实现共享库 `IRoleStore` 接口，将本地 DB 调用包装为统一接口。
3. **Student Service 降级处理**：`IStudentInfoFetcher.FetchAsync` 内部捕获 RpcException 返回空列表，不阻塞教师登录。
4. **user_id 延迟绑定**：允许先通过手机号创建教师，首次登录时通过 `TeacherRoleStore.UpdateUserIdAsync` 自动绑定 Identity userId。
5. **clientType 参数透传**：`IIdentitySmsService.SendAsync` 接受 `clientType: "teacher"`，Identity Service 据此区分不同 Portal 的验证码发送。
