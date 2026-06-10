# 获取当前用户 — 测试计划 (TESTS)

当前无测试文件。

## 建议补充的测试场景

### UT-01 Me_WithValidToken_ShouldReturnUserInfo
- **Given**：合法 Bearer Token
- **When**：调用 Me
- **Then**：返回完整用户信息

### UT-02 Me_WithNoSubject_ShouldReturnWarningMessage
- **Given**：教师未分配科目
- **When**：调用 Me
- **Then**：Message 包含"尚未分配科目"

### UT-03 Me_WithStudentServiceDown_ShouldDegrade
- **Given**：Student Service 不可用
- **When**：调用 Me
- **Then**：返回用户信息，HasStudent=false
