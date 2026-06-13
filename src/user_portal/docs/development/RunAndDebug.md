# 启动与调试 (RunAndDebug)

## 启动后端

```bash
cd src/user_portal/backend
dotnet run
```

服务在 `http://localhost:5003` 启动（由 `Properties/launchSettings.json` 配置）。

### 环境变量覆盖

| 环境变量 | 示例 | 说明 |
|----------|------|------|
| ASPNETCORE_ENVIRONMENT | Development | 运行环境 |
| IdentityService__GrpcUrl | http://identity:5001 | Identity gRPC 地址 |
| StudentService__GrpcUrl | http://student:5005 | Student gRPC 地址 |
| MistakeService__GrpcUrl | http://mistake:5006 | Mistake gRPC 地址 |
| USE_LOCAL_OSS | 1 | 使用本地文件替代 S3 |
| OSS_LOCAL_PATH | data/oss | 本地 OSS 存储路径 |

> 环境变量使用 `__`（双下划线）替代 JSON 中的 `:` 分隔层级。

## 启动前端

```bash
cd src/user_portal/frontend
npm run dev
```

前端在 `http://localhost:5173` 启动。

## 调试

### 后端 IDE 调试

在 VS Code / Rider 中打开 `src/user_portal/UserPortal.sln`，设置启动项目为 `WebApi`，F5 启动调试。

### Swagger UI

开发环境启动后访问 `http://localhost:5003/swagger` 查看交互式 API 文档。

### 健康检查

```bash
curl http://localhost:5003/health
# 预期: "healthy"
```

### 根路径

```bash
curl http://localhost:5003/
# 预期: "User WebApi is running."
```

## 运行测试

```bash
cd src/user_portal
dotnet test
```

### 测试架构

| 组件 | 说明 |
|------|------|
| CustomWebApplicationFactory | 替换所有 gRPC 客户端为 Mock，替换 IOssService 为 Mock |
| TestAuthHandler | 自定义认证处理器，解析 Bearer Token 中的 Claims |
| TestBase | 测试基类，提供 HttpClient 和 JWT Token 生成 |
| GrpcMockHelper | 创建 `AsyncUnaryCall<T>` 包装 Mock 返回值 |

### 测试中模拟认证

```csharp
// 在测试方法中
var token = GenerateJwtToken(userId: "test-user-id", username: "test-user");
Client.DefaultRequestHeaders.Authorization = 
    new AuthenticationHeaderValue("Bearer", token);
```

## 常见问题

| 问题 | 原因 | 解决 |
|------|------|------|
| 启动报 gRPC 连接失败 | 下游服务未启动 | 先启动 Identity/Student/Mistake 服务 |
| 图片上传 400 | OSS 不可用 | 设置 `USE_LOCAL_OSS=1` 或启动 SeaweedFS |
| Swagger 不可访问 | 非 Development 环境 | 确认 ASPNETCORE_ENVIRONMENT=Development |
| CORS 错误 | 前端源不在白名单 | 检查 appsettings.json 的 Cors:AllowedOrigins |
| JWT 验证失败 | Authority 不可达 | 确保 Identity Service 在 5002 端口运行 |
