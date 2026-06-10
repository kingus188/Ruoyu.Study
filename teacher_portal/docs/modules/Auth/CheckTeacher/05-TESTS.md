# 教师身份检查 — 测试计划 (TESTS)

当前无测试文件。

## 建议补充的测试场景

### UT-01 CheckTeacher_WithValidAdminKeyAndTeacherUserId
- **Given**：合法 Admin-Key，userId 在教师表中
- **When**：调用 CheckTeacher
- **Then**：返回 { isTeacher: true }

### UT-02 CheckTeacher_WithInvalidAdminKey
- **Given**：无效 Admin-Key
- **When**：调用 CheckTeacher
- **Then**：返回 401
