# Deployment — 部署文档

## 镜像构建

API Dockerfile 位于 `backend/AssistantWebApi/Dockerfile`，构建上下文使用仓库根目录；共享客户端的外部合同文件与相对路径要求见 [Docker 构建输入](../../../ruoyu.common/docs/bff-shared/MistakeBff.HttpClients.md#docker-构建输入)。

```bash
# 从仓库根目录构建后端镜像
bash script/build-script/40-assistant-portal-api.build.sh

# 构建前端镜像
bash script/build-script/41-assistant-portal-web.build.sh
```

## 容器启动

```bash
# Assistant API 所在主机
CONSUL_HTTP_ADDR=192.168.100.10:8500 ./start-api.sh

# Assistant Web 所在主机；先将 conf/nginx.conf 中的假内网地址替换为实际 API 地址
./start-web.sh
```

仓库中的 `192.168.100.10` 是不可直接用于生产的假内网示例。部署人员必须在服务器实际脚本、Consul live KV 和 `conf/nginx.conf` 中替换为真实地址。

## 网络与端口

| 资源 | 端口 | 网络 |
|------|------|------|
| Assistant Portal API | 容器 5021 / 宿主机 5021 | 使用宿主机发布端口，不依赖 `ruoyu-net` |
| Assistant Portal Frontend | 5176 (dev) / 容器 80（宿主机映射 8003） | 使用 Docker 默认 bridge，不依赖 `ruoyu-net`；通过 LAN IP 访问 API |

### Nginx 子路径访问

生产前端通过 `start-web.sh` 将部署目录下的 `conf/nginx.conf` 挂载到容器 `/etc/nginx/nginx.conf`。该文件中的 `upstream api_backend` 必须指向 Assistant API 的真实 LAN IP 和端口；API 地址变化时只需修改外挂配置并重启 Web 容器，无需重建镜像。

前端 nginx 同时支持根路径和 `/assistant/` 子路径访问（与 teacher_portal `/teacher/` 模式一致）：

| 访问路径 | 说明 |
|----------|------|
| `/` | 根路径访问（局域网直连） |
| `/assistant/` | 子路径访问（反向代理/同主机多站点场景） |
| `/assistant/api/` | API 反向代理（剥离 `/assistant` 前缀） |
| `/assistant/api/console/` | 管理端 API（ADR-0030，**不剥离**前缀：SignaCore 回调路径须与注册的 redirect URI 一致；`/assistant/api/console/auth/` 只记录路径） |
| `/assistant/console/` | 管理端页面（`no-store`、`X-Frame-Options: DENY`） |
| `/assistant/assets/` | 静态资源 |
| `/assistant/health` | 健康检查代理 |

镜像内 `frontend/nginx.conf` 与外挂 `conf/nginx.conf` 只允许 `upstream api_backend` 地址不同；User Web 的外挂配置为 `/assistant/api/console/auth/` 只记录路径，并以 `$console_forwarded_proto` 传递 `X-Forwarded-Proto`。`python3 tests/deployment/test-console-nginx.py` 检查这些要求，详见[管理端](../modules/AdminConsole.md)。

前端 `vite.config.ts` 使用 `base: './'`（相对路径），`apiUrl()` 基于 `import.meta.env.BASE_URL` 拼接，因此子路径和根路径访问均可正常工作。

补充说明：

- 当前 `/assistant` 子路径访问由前端 Nginx 代理实现，不依赖后端 `Deployment:BasePath` 配置。
- Nginx 会将 `/assistant/api/` 反代到后端裸 `/api/`，因此除管理端 `/assistant/api/console/*`（不剥离前缀）外，后端无需感知 `/assistant` 前缀。

### 通过 User Web 暴露公网路径

Assistant Web 可以部署在局域网独立宿主机，由保留在公网入口侧的 User Web 统一代理。User Web 的 `conf/nginx.conf` 通过 LAN 地址访问 Assistant Web 的 host 映射端口，公网 Nginx 只需访问 User Web，不需要直连 Assistant Web 所在宿主机。

两层代理都必须保留原始 `/assistant/` 前缀：`proxy_pass` 只写 upstream，不附加结尾 `/`。完整的 User Web 和公网 Nginx 配置见 [User Portal 部署文档](../../../user_portal/docs/development/Deployment.md#portal-web-统一边缘代理)。

跨主机迁移顺序：

1. 在目标宿主机准备镜像、`start-web.sh` 和 `conf/nginx.conf`，将 API upstream 改为实际 LAN 地址。
2. 先启动新 Assistant Web，验证 `/assistant/` 与 `/assistant/health`。
3. 在 User Web 外挂配置中加入新 Assistant Web upstream，验证配置后重启或重新创建 User Web，使单文件 bind mount 重新加载。
4. 先从 User Web 的 host 端口验证 `/assistant/`，再切换公网 Nginx。
5. 完成登录和常用业务验证后停止旧 Assistant Web；稳定后再清理旧容器。

## 环境变量

| 变量名 | 说明 | 示例 |
|--------|------|------|
| `CONSUL_HTTP_ADDR` | Consul 地址，由 `start-api.sh` 注入容器 | `192.168.100.10:8500`（仓库假内网示例） |
| `ConnectionStrings__Default` | PostgreSQL 连接串（dev 兜底，生产由 Consul `PostgreSql:*` + `Database:Name` 合成） | `Host=192.168.100.10;Database=ruoyu_assistant;...` |
| `Database__Name` | 数据库名（与 Consul 共享配置合成连接串） | `ruoyu_assistant` |
| `IdentityService__Authority` | Identity 服务地址（实际由 Consul提供） | `http://192.168.100.10:5002`（仓库假内网示例） |
| `IdentityService__AppId` | Assistant Portal 在 Identity 注册的 AppId | （部署时获取） |
| `IdentityService__AppSecret` | Assistant Portal 在 Identity 注册的 AppSecret | （部署时获取） |
| `MistakeService__Url` | Mistake 服务地址（实际由 Consul提供） | `http://192.168.100.10:5007`（仓库假内网示例） |
| `MistakeService__ApiKey` | Caller credential for Emenda Standalone, sent as `X-Emenda-Api-Key` | （空） |
| `StudentService__Url` | Student 服务地址 | `http://192.168.100.10:5005`（示例内网地址） |
| `DocLibraryService__Url` | 规划中文档模块的下游地址；原 DocLibrary 已迁出为外部仓库 Doctheca（ADR-0012），模块未实现，此键为保留占位 | `http://192.168.100.10:5012`（历史占位示例） |
| `QuestionBankService__Url` | 规划中题库模块的下游地址；原 QuestionBank 已迁出为外部仓库 Quaestura（ADR-0011），模块未实现，此键为保留占位 | `http://ruoyu-questionbank:5007`（历史占位，当前不可达） |
| `Cors__AllowedOrigins__0` | 前端 origin | `http://localhost:5176` |

下游地址由 Consul `config/ruoyu/service-endpoints.json` 提供，环境变量可覆盖。仓库 seed 只用于首次初始化：已有 Consul live KV 不会因为修改 seed 或重启 Consul 而自动覆盖。跨主机迁移时必须显式更新 live KV，再重启 Assistant Portal API 使新值生效。

### 管理员令牌

Assistant Portal 不再接受 Ruoyu.Admin 的管理员令牌：只供 Ruoyu.Admin 调用的 `api/admin/*`（助教管理）端点、`IdentityService__AdminAudience` / `IdentityService__AdminApiStrictAudience` 部署输入（`IDENTITY_ADMIN_APP_ID` / `IDENTITY_ADMIN_API_STRICT`）已按 [ADR-0030](../../../../docs/adr/0030-portal-hosted-administration.md) 第 3 步删除。助教管理在本 Portal 的管理端完成（[AdminConsole](../modules/AdminConsole.md)），它用自己的会话 Cookie，不经 Bearer。教师侧 `/api/admin/vocabulary/*` 等路由是教师业务端点，不属于管理员接口。

## Console client networks (IKTPSM)

The console is closed until both the API and every Web proxy hop explicitly allow the administrator's originating network. Ordinary Portal routes are unaffected. See the shared [network boundary contract](../../../ruoyu.common/docs/bff-shared/AdminConsole.md#network-boundary) for proxy trust and failure semantics.

- API: set `ASSISTANT_CONSOLE_ALLOWED_NETWORKS=192.168.50.0/24,fd12:3456::/48` in the deployment environment, substituting the actual client CIDRs. `assistant_portal/start-api.sh` and the deployment caller pass this as indexed `AdminConsole__AllowedNetworks__0`, `AdminConsole__AllowedNetworks__1`, etc. Direct container configuration uses the indexed keys. An empty or invalid list denies every console API/login request with `503 sign_in_unavailable`; a missing network never stops ordinary Portal startup. Restart the API after changes.
- Web: add those client CIDRs with value `1` inside the existing `geo $console_client_allowed` block in `conf/nginx.conf` (or `frontend/nginx.conf` when using the image configuration). For example, `192.168.50.0/24 1;`. The repository defaults to no allowed client networks and returns `403` with `no-store`. Keep the API upstream address, run `nginx -t`, and recreate Web to rebind the updated file. Do not mistake the block's trusted `proxy` ranges for client permissions.
- Edge: configure the same client permissions on User Web when it forwards staff console paths, as well as the relevant staff Web. The outer ingress must set `X-Forwarded-For $remote_addr`; private internal hops append with `$proxy_add_x_forwarded_for`. Direct API ports and internal Web hops remain behind this trusted network boundary.
- Rollout: existing consoles will be unavailable until both layers are configured. From an allowed network verify the console document and hosted login; from a denied network verify Web `403`, and API `503` where directly reachable for validation. A signed-in administrator must still be denied from a disallowed network.

## 部署顺序

```
基础设施 → Identity → Mistake/Student → Assistant Portal
```

Assistant Portal 必须在 Identity 之后启动（依赖 Identity 签发 Token）。

## 联调验证

For the console page, update both `frontend/nginx.conf` and the deployed
`conf/nginx.conf`. A rebuilt image cannot override the latter's bind mount.
Preserve the deployment's real API upstream address, replace the deployed config,
and recreate Assistant Web to rebind the file. The console index uses `root` with
`try_files /console/index.html =404`; a file `alias` at `/assistant/console/` returns
500 on nginx 1.30 even when `nginx -t` passes. Run the
[staff console HTTP regression](../../../../tests/integration/docs/pre-commit-check.md#staff-console-http-regression)
before rollout, then check `/assistant/console/` through the deployed public entry
from an explicitly allowed client network for HTTP 200, the console document and its
`no-store`/`DENY` headers; a denied client must receive 403.

部署完成后的服务存活、认证和跨服务业务验证统一见 [`docs/deploy-test/`](../../../../docs/deploy-test/README.md)。生产同构 E2E case 见 [`tests/e2e/`](../../../../tests/e2e/README.md)。

## Identity AppId/AppSecret 注册

部署 Assistant Portal 后，需通过 Identity 的 `POST /api/auth/callback/register` 接口注册：

```http
POST /api/auth/callback/register
X-Admin-AppId: <Assistant Portal AppId>
X-Admin-AppSecret: <Assistant Portal AppSecret>
Content-Type: application/json

{
  "callbackUrl": "http://192.168.100.10:5021/api/auth/callback",
  "ttlSeconds": -1
}
```

HTTP 200 不代表业务注册成功，必须确认响应 JSON 中 `success` 为 `true`。详见 Identity 服务文档。

## 登录页激励语 AI（可选）

管理端的“激励语”可调用 OpenAI 兼容服务生成候选（`LoginQuoteAi:ApiKey` / `BaseUrl` / `Model`，环境变量 `LoginQuoteAi__*`）。`start-api.sh` 从 `LOGIN_QUOTE_AI_API_KEY` / `_BASE_URL` / `_MODEL` 传入，未设置时沿用错题分析的 `VL_API_KEY` / `VL_API_BASE_URL` / `VL_MODEL`；没有可用的 key、地址和模型时服务照常启动，只能手动添加。规则见 [LoginQuotes.Shared](../../../ruoyu.common/docs/bff-shared/LoginQuotes.md)。
