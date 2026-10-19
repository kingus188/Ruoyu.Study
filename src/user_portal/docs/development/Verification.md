# 验证与冒烟测试 (Verification)

## 服务健康检查

```bash
# 基础健康检查
curl http://localhost:5003/health
# 预期: 200, "healthy"

# 服务运行检查
curl http://localhost:5003/
# 预期: 200, "User WebApi is running."
```

## 核心接口冒烟测试

以下测试需要下游服务运行。按依赖顺序执行。

### 1. 枚举选项（无需认证，无需下游服务）

```bash
curl http://localhost:5003/api/enum-options
# 预期: 200, JSON 包含 UploadStatuses/Grades/Subjects 等 6 个数组
```

### 2. 发送验证码（无需认证）

```bash
curl -X POST http://localhost:5003/api/auth/send-sms-code \
  -H "Content-Type: application/json" \
  -d '{"phone":"13800138000"}'
# 预期: 200, {"success":true}
```

### 3. SMS 登录（无需认证，需 Identity Service）

```bash
curl -X POST http://localhost:5003/api/auth/sms-login \
  -H "Content-Type: application/json" \
  -d '{"phone":"13800138000","code":"123456"}'
# 预期: 200, 含 accessToken（如果 Identity Service 可用）
```

### 4. 获取用户信息（需认证）

```bash
TOKEN="<从步骤3获取的accessToken>"
curl http://localhost:5003/api/auth/me \
  -H "Authorization: Bearer $TOKEN"
# 预期: 200, 含 userId、students 列表
```

### 5. 图片上传（需认证，需 Student Service）

```bash
# 上传片段
curl -X POST http://localhost:5003/api/image/upload-part \
  -H "Authorization: Bearer $TOKEN" \
  -F "file=@test-image.jpg"
# 预期: 200, 含 partId

# 提交上传
curl -X POST http://localhost:5003/api/image/upload \
  -H "Authorization: Bearer $TOKEN" \
  -H "Content-Type: application/json" \
  -d '{"studentId":"<studentId>","partIds":["<partId>"]}'
# 预期: 200, 含 uploadRecordId
```

### 6. 图片查看（无需认证）

```bash
curl "http://localhost:5003/api/image?path=<ossPath>&size=small" -o thumb.jpg
# 预期: 200, JPEG 图片数据
```

## 单元测试验证

```bash
cd src/user_portal
dotnet test --verbosity normal
```

当前测试覆盖的 Controller：AuthController、ImageController、EnumOptionsController。
未覆盖的 Controller：MistakeController、StudentController、UploadRecordController（见各模块 05-TESTS.md）。

### 共享测试工具迁移

以下测试工具类（原在本项目测试中定义）已迁移到共享测试基础设施项目 `Ruoyu.Study.Testing`：

| 工具类 | 用途 | 迁移说明 |
|--------|------|----------|
| `GrpcMockHelper` | gRPC 客户端 Mock 辅助方法 | 迁移到 `Ruoyu.Study.Testing`，供所有服务共享 |
| `TestAuthHandler` | ASP.NET Core 测试认证 Handler | 迁移到 `Ruoyu.Study.Testing`，配合 `TestJwtHelper` 使用 |
| `CustomWebApplicationFactory` | 集成测试 WebApplicationFactory 基类 | 迁移到 `Ruoyu.Study.Testing`，供所有 Portal 服务共享 |

> 详见 [共享测试基础设施](../../../../tests/integration/docs/README.md#共享测试基础设施)。

## AI Tutor JSON and chat boundary

Run the complete User test project explicitly; the quick wrapper skips it with `--skip-integration`. The [adapter verification guide](../modules/AiTutor/JsonAdapter.md#verification-and-operator-smoke-procedure) lists Release/test/inert deployment checks and the operator-supplied LAN smoke procedure. JSON tests cover plaintext solution projection, unusable responses and exact byte/Unicode boundaries. Chat tests also cover incremental UTF-8, phase deadlines and real downstream cancellation. The same guide specifies the controlled full provider path and the separate operator LAN smoke procedure. For frontend payload/stream/lifecycle and real production-build browser checks, use the [conversation verification](../modules/AiTutor/Conversation.md#interaction-and-verification); its operator smoke records actual frontend/BFF/provider versions through User Web.
