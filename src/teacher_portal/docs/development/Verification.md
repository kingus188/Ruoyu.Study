# 验证服务运行 (Verification)

## 健康检查

```bash
# 检查服务是否启动
curl http://localhost:5004/api/enum-options
```

如果返回 JSON 包含 `uploadStatuses`、`grades` 等字段，说明服务正常。

## 冒烟测试

### 1. 枚举选项（无需认证）

```bash
curl http://localhost:5004/api/enum-options
```

### 2. 教师身份检查（需 Admin Key）

```bash
curl -H "X-Admin-Key: test-admin-key-2026" \
  "http://localhost:5004/api/auth/check-teacher?phone=13800138000"
```

### 3. 图片代理（AllowAnonymous）

```bash
curl "http://localhost:5004/api/image?path=test.jpg&size=thumbnail"
```

## 运行单元测试

```bash
cd src/teacher_portal/backend
dotnet test Tests/TeacherWebApi.Tests.csproj --configuration Release
```

## 验证下游服务连通性

| 服务 | 验证方式 |
|------|----------|
| Identity Service | 验证密码/短信登录（需教师身份和 teacher 角色，见 [教师登录](../modules/Auth/Login.md)） |
| Student Service | 登录后检查是否返回学生列表 |
| Mistake Service | 查看待审核列表（需教师有科目） |
