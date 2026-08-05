# 部署与运维

## 构建与部署

- API Dockerfile：`backend/Dockerfile`
- 前端 Dockerfile：`frontend/Dockerfile`
- API 部署脚本：`start-api.sh`
- 前端部署脚本：`start-web.sh`
- 前端运行时 Nginx 配置：`conf/nginx.conf`

## 配置项

### 数据库连接

Teacher Portal 通过 `SharedPostgreSqlConnectionStringFactory.BuildOrFallback` 组装连接串：生产环境由 Consul `PostgreSql:Host/Port/Username/Password` 与本地 `Database:Name=ruoyu_teacher` 合成；未配置 Consul 时回退到 `ConnectionStrings:Default`。

```json
{
  "Database": { "Name": "ruoyu_teacher" },
  "ConnectionStrings": {
    "Default": "Host=localhost;Port=5432;Database=ruoyu_teacher;Username=phil"
  }
}
```

> 容器部署下 `ConnectionStrings:Default` 仅作兜底；生产连接串由 Consul 共享配置 + `Database:Name` 合成，`start.sh` 不再硬编码完整连接串。

### 服务端口

| 端口 | 协议 | 用途 |
|------|------|------|
| 5004（容器内固定） | HTTP | 教师门户后端 + 健康检查 |
| host 映射端口 | — | host 访问容器服务的映射端口（`start-api.sh` 的 `Port` 变量，`-p ${Port}:5004`） |
| 8002（host 映射） | HTTP | 教师门户前端容器的对外端口；容器内监听 80 |

> **HTTP 监听端口固定为 5004**：硬编码在 `Program.cs` 的 `ConfigureKestrel` 中，不通过 `ASPNETCORE_URLS` 环境变量控制，Dockerfile 也不再设置 `ENV ASPNETCORE_URLS`。host 端口映射通过 `start-api.sh` 的 `Port` 变量控制。

## 跨主机部署

Teacher Portal API 可以部署到独立局域网宿主机。`start-api.sh` 不创建或加入 `ruoyu-net`，通过 `-p 5004:5004` 发布服务，并通过 `CONSUL_HTTP_ADDR` 访问 Consul。仓库默认值 `192.168.100.10:8500` 是假内网示例，实际部署时必须替换为可达地址。

Teacher Web 可以保留在原宿主机。`start-web.sh` 将同目录的 `conf/nginx.conf` 挂载到 `/etc/nginx/nginx.conf`；部署前必须把其中 `upstream api_backend` 的示例地址改为 Teacher Portal API 的实际局域网 IP 和端口。修改外挂配置后需要重新创建前端容器才能稳定加载。

API 地址变化时还必须同步：

1. Consul seed 文件 `script/env-script/06-consul/config/kv/service-endpoints.json` 中的 `TeacherPortal:Url`；
2. Consul live KV `config/ruoyu/service-endpoints.json` 中的 `TeacherPortal:Url`；
3. Identity 中现有 Teacher 应用的 callback URL；
4. 所有读取 `TeacherPortal:Url` 的服务。更新 live KV 后应重启这些服务以加载新值。

只修改 seed 文件不会覆盖 Consul 中已经存在的 live KV。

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

#### 前置步骤：更新 Identity 回调 URL

联调前必须在 Identity 管理端更新现有 Teacher 应用，不能新建应用或重置 AppSecret。callback 必须是 Identity 容器可达的 Teacher API host 地址，例如 `http://192.168.100.10:5004/api/auth/callback`。

使用 Identity 管理 API 更新时，`PUT /api/admin/apps/{appId}/callback` 的请求体必须同时包含全部字段：

```json
{
  "callbackUrl": "http://192.168.100.10:5004/api/auth/callback",
  "ttlSeconds": -1,
  "isActive": true
}
```

遗漏 `isActive` 或 `ttlSeconds` 可能导致应用被禁用或回调过期。更新后必须回读应用状态，确认 `isActive=true`、callback 地址正确且 `callbackExpiresAt=null`。该配置持久化后不需要重启 Identity。

联调脚本位于 `tests/integration/scripts/ci-smoke-test.sh`。

## 数据库备份与恢复

```bash
# 备份
docker exec ruoyu-postgres pg_dump -U postgres ruoyu_teacher | gzip > backup_teacher_$(date +%Y%m%d_%H%M%S).sql.gz

# 恢复
gunzip -c backup_teacher_20240101_020000.sql.gz | docker exec -i ruoyu-postgres psql -U postgres -d ruoyu_teacher
```
