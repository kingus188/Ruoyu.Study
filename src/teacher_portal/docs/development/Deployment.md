# 部署与运维

## 构建与部署

- API Dockerfile：`backend/TeacherWebApi/Dockerfile`
- 前端 Dockerfile：`frontend/Dockerfile`
- API 部署脚本：`start-api.sh`
- 前端部署脚本：`start-web.sh`
- 前端运行时 Nginx 配置：`conf/nginx.conf`

API 镜像从仓库根目录构建；共享客户端的外部合同文件与相对路径要求见 [Docker 构建输入](../../../ruoyu.common/docs/bff-shared/MistakeBff.HttpClients.md#docker-构建输入)。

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

### Admin AppId 受众兼容窗口（IKJ8PJ）

Teacher Portal 的管理控制器（`api/admin/*`，即 Ruoyu.Admin 代理消费的 `[Roles=admin]` 端点）在既有共享受众之外，额外接受 `aud` 精确等于 `IdentityService:AdminAudience`（环境键 `IdentityService__AdminAudience`，值取 `register-apps.sh` 签发的 `IDENTITY_APP_ID_ADMIN`）且 `role=admin` 的令牌。两个受众路径都完整执行既有 Authority/Issuer/JWKS 签名与有效期校验；仅接受配置中的精确值，不接受通配、任意 AppId 或仅凭角色绕过。

- 未配置或值为空白时，新受众路径失败关闭（该受众令牌一律 401），共享受众 admin 令牌不受影响；普通 `[Authorize]` 教师/业务端点始终只认共享受众，Admin AppId 令牌访问仍被拒绝。
- 其余应用（USER/TEACHER/ASSISTANT/DOCLIBRARY）的共享受众配置不变；SignaCore 的 AudienceMode 与 `register-apps.sh` 注册不因本切片改变，`ADMIN` 切换为 `PerApplication` 属父项 [IKJ8MO](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKJ8MO) 的后续步骤。
- 信任配置为启动快照：修改后必须重启 Teacher Portal。启动日志的 Identity trust 行只记录 `AdminAudienceConfigured` 布尔值，不输出 AppSecret 或受众值。共享规则见 [`authentication.md`](../../../../src/ruoyu.common/docs/authentication.md)。

#### 收紧开关（IKJE0J）

旧共享 admin 令牌过期后，可将管理端收紧为仅接受 Admin AppId 受众：`start-api.sh` 以非空 `IDENTITY_ADMIN_API_STRICT` 启动（映射为容器环境 `IdentityService__AdminApiStrictAudience`，为空不传、行为不变；布尔语义由 .NET 配置绑定判定，非法值启动显式失败）。收紧后 `api/admin/teachers` 只接受 Admin AppId 受众且 `role=admin` 的令牌，共享受众令牌一律 401；普通 `[Authorize]` 业务端点不受影响。`IdentityService:AdminApiStrictAudience=true` 且 `AdminAudience` 未配置/空白时启动抛 `OptionsValidationException`（消息只含配置键）。收紧与回滚（去掉 `IDENTITY_ADMIN_API_STRICT` 或置 `false` 重启）都是启动快照，不产生运行中切换的中间状态；启动日志的 Identity trust 行只追加 `AdminApiStrictAudience` 布尔值。完整语义矩阵见 [`authentication.md`](../../../../src/ruoyu.common/docs/authentication.md)。

## 跨主机部署

Teacher Portal API 可以部署到独立局域网宿主机。`start-api.sh` 不创建或加入 `ruoyu-net`，通过 `-p 5004:5004` 发布服务，并通过 `CONSUL_HTTP_ADDR` 访问 Consul。仓库默认值 `192.168.100.10:8500` 是假内网示例，实际部署时必须替换为可达地址。

Teacher Web 可以与 API 部署在同一台局域网宿主机，也可以独立部署。`start-web.sh` 使用 Docker 默认网络，不加入 `ruoyu-net`，通过 `-p 8002:80` 发布前端，并将同目录的 `conf/nginx.conf` 挂载到 `/etc/nginx/nginx.conf`。部署前必须把其中 `upstream api_backend` 的示例地址改为 Teacher Portal API 的实际局域网 IP 和端口。修改外挂配置后需要重新创建前端容器才能稳定加载。

生产环境通常由原公网入口侧的 User Web 统一代理教师和助教前端：

```text
公网 Nginx -> User Web :8001 -> Teacher Web :8002 -> Teacher API :5004
                              -> Assistant Web :8003 -> Assistant API :5021
```

User Web 的外挂 `conf/nginx.conf` 中，`/teacher/` 必须使用 Teacher Web 的实际局域网地址，并保留路径前缀（`proxy_pass http://teacher_web;` 末尾不加 `/`）。公网 Nginx 只需把 `/teacher/` 转发到 User Web 的 8001 端口，同样不能在 `proxy_pass` 后附加 `/`。管理端（ADR-0030）还要求：Teacher Web 的 `conf/nginx.conf` 与镜像内 `frontend/nginx.conf` 都含 `/teacher/api/console/`（不剥离前缀转发）、`/teacher/api/console/auth/`（只记录路径）和 `= /teacher/console/` 三个 location，两份文件只允许 `upstream api_backend` 地址不同；User Web 的 `conf/nginx.conf` 含 `/teacher/api/console/auth/` 的只记路径日志，并以 `$console_forwarded_proto` 向 `/teacher/` 传递 `X-Forwarded-Proto`；公网 Nginx 须设置 `X-Forwarded-Proto`。`python3 tests/deployment/test-console-nginx.py` 检查这些要求。修改配置后先执行 Nginx 配置检查，再重启承载外挂配置的现有 User Web 容器；不需要重建镜像。

Teacher Web 迁移顺序如下：

1. 在目标宿主机准备同版本镜像、`start-web.sh` 和 `conf/nginx.conf`，将 `api_backend` 改为 Teacher API 的局域网地址。
2. 启动目标 Teacher Web，验证 `http://<teacher-web-ip>:8002/`、`/teacher/` 和 `/health`。
3. 修改原 User Web 的外挂 Nginx 配置，将 `/teacher/` 指向目标 Teacher Web；执行 `nginx -t` 后重新创建 User Web 容器以重新建立配置文件挂载。
4. 修改公网 Nginx，将 `/teacher/` 转发到 User Web，验证页面、资源、健康检查、教师登录和业务流程。
5. 确认新链路稳定后，再停止旧 Teacher Web 容器；旧镜像、脚本和配置保留至回滚窗口结束。

本次仅迁移 Web 时，Teacher API 的 Identity callback、Consul 服务地址和数据库配置均不需要变化；只有 Teacher API 地址发生变化时，才按下文同步 callback、Consul seed/live KV 和相关服务。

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

## 联调验证

部署完成后的服务存活、认证和跨服务业务验证统一见 [`docs/deploy-test/`](../../../../docs/deploy-test/README.md)。生产同构 E2E case 见 [`tests/e2e/`](../../../../tests/e2e/README.md)。

## 数据库备份与恢复

```bash
# 备份
docker exec ruoyu-postgres pg_dump -U postgres ruoyu_teacher | gzip > backup_teacher_$(date +%Y%m%d_%H%M%S).sql.gz

# 恢复
gunzip -c backup_teacher_20240101_020000.sql.gz | docker exec -i ruoyu-postgres psql -U postgres -d ruoyu_teacher
```

## 登录页激励语 AI（可选）

管理端的“激励语”可调用 OpenAI 兼容服务生成候选（`LoginQuoteAi:ApiKey` / `BaseUrl` / `Model`，环境变量 `LoginQuoteAi__*`）。`start-api.sh` 从 `LOGIN_QUOTE_AI_API_KEY` / `_BASE_URL` / `_MODEL` 传入，未设置时沿用错题分析的 `VL_API_KEY` / `VL_API_BASE_URL` / `VL_MODEL`；没有可用的 key、地址和模型时服务照常启动，只能手动添加。规则见 [LoginQuotes.Shared](../../../ruoyu.common/docs/bff-shared/LoginQuotes.md)。
