# 短信登录 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
现有测试文件：test/TeacherWebApi.Tests/AuthControllerTests.cs
测试基类：TestBase

## 单元测试 — Given-When-Then 格式

### UT-01 SendSmsCode_WithValidPhone_ShouldReturnSuccess
- **Given**：手机号为 "13800138000"
- **When**：调用 SendSmsCode
- **Then**：返回 200

### UT-02 SendSmsCode_WithInvalidPhone_ShouldReturnBadRequest
- **Given**：手机号为空字符串
- **When**：调用 SendSmsCode
- **Then**：返回 400

### UT-03 SmsLogin_WithEmptyPhoneOrCode_ShouldReturnBadRequest
- **Given**：手机号和验证码均为空
- **When**：调用 SmsLogin
- **Then**：返回 400

## 遗漏的测试场景

- 非教师手机号登录 → 返回"无教师权限"
- Identity gRPC 调用失败 → 返回 502
- Identity 返回角色不包含 teacher → 返回"教师权限验证失败"
- 登录成功后 user_id 更新
- Student Service 不可用时降级处理
- 登录成功返回完整响应结构验证
