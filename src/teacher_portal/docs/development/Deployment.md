# 部署与运维

## 构建与部署

- API Dockerfile：`backend/Dockerfile`
- 前端 Dockerfile：`frontend/Dockerfile`
- API 部署脚本：`scripts/8.teacher-portal/3.deploy.api/start.sh`
- 前端部署脚本：`scripts/8.teacher-portal/4.deploy.web/start.sh`

## 配置项

### 数据库连接

Teacher Portal 通过 `SharedPostgreSqlConnectionStringFactory.BuildOrFallback` 组装连接串：生产环境由 Consul `PostgreSql:Host/Port/Username/Password` 与本地 `Database:Name=ruoyu_study_teacher` 合成；未配置 Consul 时回退到 `ConnectionStrings:Default`。

```json
{
  "Database": { "Name": "ruoyu_study_teacher" },
  "ConnectionStrings": {
    "Default": "Host=localhost;Port=5432;Database=ruoyu_study_teacher;Username=phil"
  }
}
```

> 容器部署下 `ConnectionStrings:Default` 仅作兜底；生产连接串由 Consul 共享配置 + `Database:Name` 合成，`start.sh` 不再硬编码完整连接串。

### 服务端口

| 端口 | 协议 | 用途 |
|------|------|------|
| 5004（容器内固定） | HTTP | 教师门户后端 + 健康检查 |
| host 映射端口 | — | host 访问容器服务的映射端口（`start-api.sh` 的 `Port` 变量，`-p ${Port}:5004`） |
| 5174 | HTTP | 教师门户前端（独立容器） |

> **HTTP 监听端口固定为 5004**：硬编码在 `Program.cs` 的 `ConfigureKestrel` 中，不通过 `ASPNETCORE_URLS` 环境变量控制，Dockerfile 也不再设置 `ENV ASPNETCORE_URLS`。host 端口映射通过 `start-api.sh` 的 `Port` 变量控制。

### 下游服务配置

| 依赖服务 | 地址 | 协议 |
|----------|------|------|
| Identity 服务 | `http://192.168.100.10:5002`（仓库假内网示例） | HTTP |
| Student 服务 | `http://192.168.100.10:5005`（示例内网地址） | HTTP |
| Mistake 服务 | `http://192.168.100.10:5007`（仓库假内网示例） | HTTP |

Student 地址来自 Consul `StudentService:Url`。跨主机迁移时需要同时更新 seed/live KV，并重启 Teacher Portal API 才会加载新值。

## 健康检查

- 端点：`/health`（端口 5004）

## CI/CD 配置

### Jenkins Pipeline

- Pipeline 定义：`Jenkinsfile-api`（API）/ `Jenkinsfile-web`（前端）
- 触发方式：`pollSCM('H/5 * * * *')`（每 5 分钟轮询 SCM）
- 仓库路径：`/mnt/data1/Ruoyu.Study`（CI 服务器主仓库，bind-mount）

### Identity 测试凭据注入

CI 环境通过 Jenkins Credentials 注入 Identity 测试凭据，避免在代码库中硬编码：

| Jenkins Credential ID | 类型 | 用途 |
|----------------------|------|------|
| `identity-test-app-id` | Secret Text | 测试应用 AppId |
| `identity-test-app-secret` | Secret Text | 测试应用 AppSecret |

> **凭据值**：与 Identity 服务 `start.sh` 中 `TEACHER_PORTAL_APP_ID/SECRET` 一致（见 Identity 部署文档）。
>
> **首次配置**：需在 Jenkins → Manage Credentials 中手动添加这两个凭据。

### Smoke Test 联调验证

CI Smoke Test 不仅验证 `/health` 端点，还完成以下联调验证：

1. **JWKS 获取验证**：BFF 启动后从 Identity 获取 JWKS 公钥（验证 BFF → Identity 链路）
2. **认证流程验证**：通过 BFF 的 `/api/auth/send-sms-code` + `/api/auth/sms-login` 完成 SMS 登录（使用 `SMS_BYPASS_CODE=666666`）
3. **受保护接口验证**：用获取的 JWT 调用 `/api/mistake/pending-reviews`，期望 200（非 401）

#### 前置步骤：回调 URL 注册

深度2之前必须完成回调 URL 注册，否则 `sms-login` 会返回 `教师权限验证失败`：

- 端点：`POST http://192.168.100.10:5002/api/auth/callback/register`（仓库假内网示例）
- 请求头：`X-Admin-AppId` / `X-Admin-AppSecret`（从 Jenkins Credentials 读取）
- 请求体：`{"callbackUrl":"http://192.168.100.20:5004/api/auth/callback","ttlSeconds":-1}`（仓库假内网示例；部署时替换为 Identity 容器可达的 Teacher API host 地址）
- 行为：幂等，TTL=-1 永不过期；Identity 重启后内存中的回调注册会丢失，因此每次 Smoke Test 都需重新注册
- 目的：Identity 签发 JWT 时通过回调注入 `teacher` 角色（由 `PortalSsoControllerBase` 基类提供）

联调脚本位于 `tests/integration/scripts/ci-smoke-test.sh`。

## 数据库备份与恢复

```bash
# 备份
docker exec ruoyu-postgres pg_dump -U postgres ruoyu_study_teacher | gzip > backup_teacher_$(date +%Y%m%d_%H%M%S).sql.gz

# 恢复
gunzip -c backup_teacher_20240101_020000.sql.gz | docker exec -i ruoyu-postgres psql -U postgres -d ruoyu_study_teacher
```
