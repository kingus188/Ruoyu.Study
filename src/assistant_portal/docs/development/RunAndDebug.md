# RunAndDebug — 运行与调试

## IDE 调试

打开 `backend/AssistantPortal.sln`，F5 启动调试。

## 日志

- 控制台：Serilog 直接输出
- Loki：通过 `LOKI_URI` 环境变量配置后自动推送
- Grafana：`http://localhost:3000`，数据源 `ruoyu-loki:3100`

## 关键排查

### Token 中没有 assistant 角色

1. 检查 Identity 是否调用了 `/api/auth/callback`（看 Assistant Portal 日志）
2. 检查 `assistant_accounts` 表是否有该用户的 `user_id`（首次登录后才会有）
3. 检查 Identity AppId 是否注册了正确的 CallbackUrl

### JWT 验证失败 401

1. 检查 `IdentityService:Authority` 配置是否正确
2. 检查 Identity 是否可达：`curl http://<identity>/.well-known/openid-configuration`
3. 检查时钟偏差（`ClockSkew = 30s`）

### 教师身份互斥校验失败

1. 检查 `TeacherPortal:InternalUrl` 和 `TeacherPortal:AdminApiKey` 配置
2. 检查 Teacher Portal 是否可达
3. 查看是否该账户已在 `teacher_accounts` 表中

## 单元测试

```bash
cd src/assistant_portal/backend
dotnet test Tests/AssistantWebApi.Tests.csproj
```
