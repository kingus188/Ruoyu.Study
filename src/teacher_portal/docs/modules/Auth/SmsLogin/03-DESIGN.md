# 短信登录 — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/
├── Controllers/AuthController.cs      # API 入口：SendSmsCode, SmsLogin
├── Database/TeacherDbService.cs       # 数据服务：IsTeacherByPhone, UpdateUserId, GetSubjectsByUserId
├── Models/AuthModels.cs               # 请求/响应模型 + Identity HTTP token 响应 DTO
└── Program.cs                         # AddHttpClient("IdentityService") 注册
```

## 关键接口签名和数据结构定义

```csharp
// AuthController.cs
[HttpPost("send-sms-code")]
[AllowAnonymous]
IActionResult SendSmsCode(SmsSendCodeRequest request)

[HttpPost("sms-login")]
[AllowAnonymous]
Task<IActionResult> SmsLogin(SmsLoginRequest request, CancellationToken cancellationToken)

// TeacherDbService.cs
bool IsTeacherByPhone(string phone)
void UpdateUserId(string phone, string userId)
List<int> GetSubjectsByUserId(string userId)

// 请求模型
class SmsSendCodeRequest { string Phone }
class SmsLoginRequest { string Phone; string Code }
```

## 依赖的数据库表/字段/索引

- [teacher_accounts](../../database/tables/teacher_accounts.md)：通过 phone 查询教师记录，更新 user_id
- [teacher_subjects](../../database/tables/teacher_subjects.md)：通过 user_id 查询教师科目

## 数据流/调用链

```
Frontend
  │
  ├─ POST /api/auth/send-sms-code ──> AuthController.SendSmsCode
  │                                    └─ 返回固定成功（占位实现）
  │
  └─ POST /api/auth/sms-login ─────> AuthController.SmsLogin
                                       ├─ TeacherDbService.IsTeacherByPhone (local DB)
                                       ├─ HTTP POST {IdentityService:Authority}/api/auth/token (grant_type=sms)
                                       ├─ TeacherDbService.UpdateUserId (local DB)
                                       ├─ TeacherDbService.GetSubjectsByUserId (local DB)
                                       └─ StudentManagementGrpcService.GetStudentsByIdentityAccountId (Student Service)
```

## 关键设计决策和取舍理由

1. **SendSmsCode 为占位实现**：当前仅记录日志返回成功，实际验证码发送由 Identity Service 处理 [推断]
2. **Student Service 降级处理**：登录时不因学生服务不可用而阻塞教师登录
3. **user_id 延迟绑定**：允许先通过手机号创建教师，首次登录时自动绑定 Identity userId
4. **Identity HTTP 调用**：通过 `IHttpClientFactory("IdentityService")` 创建 HttpClient，附加 `X-Admin-AppId` / `X-Admin-AppSecret` 请求头，请求体 JSON 包含 `grant_type=sms` + `phone` + `code`
