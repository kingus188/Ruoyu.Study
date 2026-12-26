# 部署与运维

## 构建与部署

- API Dockerfile：`backend/WebApi/Dockerfile`
- 前端 Dockerfile：`frontend/Dockerfile`
- API 部署脚本：`start-api.sh`
- 前端部署脚本：`start-web.sh`
- 前端运行时 Nginx 配置：`conf/nginx.conf`

API 镜像从仓库根目录构建；共享客户端的外部合同文件与相对路径要求见 [Docker 构建输入](../../../ruoyu.common/docs/bff-shared/MistakeBff.HttpClients.md#docker-构建输入)。

## 服务端口

| 端口 | 协议 | 用途 |
|------|------|------|
| 5003（容器内固定） | HTTP | User Portal API 与健康检查 |
| 5003（默认 host 映射） | HTTP | 局域网内访问 User Portal API |
| 8001（host 映射） | HTTP | User Portal Web；容器内监听 80 |

API 的 HTTP 监听端口固定为 5003。宿主机映射由 `start-api.sh` 的 `Port` 变量控制：`-p ${Port}:5003`。

## API 跨主机部署

User Portal API 可以部署到独立的局域网宿主机。`start-api.sh` 不创建或加入 `ruoyu-net`，而是直接发布宿主机端口，并通过 `CONSUL_HTTP_ADDR` 加载下游服务地址。仓库默认值 `192.168.100.10:8500` 是假的内网示例，实际部署时必须替换为容器可达的 Consul 地址。

部署前需要设置以下环境变量：

| 环境变量 | 容器配置键 | 用途 |
|---------|-----------|------|
| `CONSUL_HTTP_ADDR` | Consul 地址 | Consul 的 `host:port`，不含协议前缀 |
| `CONSUL_TOKEN` | Consul Token | 读取 `config/ruoyu/*` 所需的 ACL Token |
| `IDENTITY_APP_ID` | `IdentityService:AppId` | 调用 Identity 时使用的 `X-Admin-AppId` |
| `IDENTITY_APP_SECRET` | `IdentityService:AppSecret` | 调用 Identity 时使用的 `X-Admin-AppSecret` |

`Program.cs` 会在启动时强制校验 Identity AppId 和 AppSecret；缺失时 API 拒绝启动。

迁移时使用以下顺序，保留旧实例直至切换验证完成：

1. 在目标宿主机准备镜像与 `start-api.sh`，替换 Consul 地址并注入凭据。
2. 启动新 API，验证 `http://<new-api-ip>:5003/health`。
3. 从 User Web 容器验证新 API 的局域网地址可达。
4. 修改 User Web 外挂 `conf/nginx.conf` 中的 `upstream api_backend`，执行 `nginx -t` 后重启 User Web。
5. 验证登录、教师跳转、图片上传、错题和作业流程。
6. 停止旧 API；确认稳定后再清理旧容器。

User Web 到 User API 的地址来自外挂 Nginx 配置，不从 Consul 读取。因此仅修改 Consul KV 不会切换 Web 流量。

## 下游服务配置

User Portal API 在进程启动时从 Consul `config/ruoyu/service-endpoints.json` 加载下游地址。仓库 seed 使用假的内网示例：

```json
{
  "IdentityService": {
    "Authority": "http://192.168.100.10:5002"
  },
  "StudentService": {
    "Url": "http://192.168.100.10:5005"
  },
  "MistakeService": {
    "Url": "http://192.168.100.10:5007"
  },
  "HomeworkService": {
    "Url": "http://192.168.100.10:5009"
  },
  "TeacherPortal": {
    "Url": "http://192.168.100.10:5004"
  }
}
```

下游地址变化时必须同时维护：

1. 仓库 seed：`script/env-script/06-consul/config/kv/service-endpoints.json`。
2. Consul live KV：`config/ruoyu/service-endpoints.json`。
3. 读取这些配置的运行中服务；修改 live KV 后重启 User Portal API 才会加载新值。

只修改 seed 文件不会覆盖已经存在的 live KV。

## Optional AI Tutor configuration

Upgrade Studia and deploy AI Tutor with the [stateless title route](../Integration/ManagedTutoring.md#first-turn-title) before the User Portal API. [Student tutoring](../Integration/ManagedTutoring.md) uses the existing Studia and AI Tutor addresses with no additional settings.

Export nonempty `AI_TUTOR_URL` before `start-api.sh` or its existing `rebuild-and-test.sh` caller to override `AiTutorService:Url`. Empty/unset input is omitted and preserves Consul configuration. The seed/appsettings are disabled by default. URL validation, public-port/base-path requirements, startup snapshot/live-KV restart semantics, gateway budgets, compatible v0.1.2 plaintext-solve rollout and paired rollback are defined once in the [AI Tutor adapter guide](../modules/AiTutor/JsonAdapter.md#optional-configuration-and-deployment).

Four optional integer-second budget keys in the same `AiTutorService` section tune the adapter: `OperationTimeoutSeconds` (default 110), `ChatFirstOutputTimeoutSeconds` (default 110), `ChatInactivityTimeoutSeconds` (default 30) and `ChatTotalTimeoutSeconds` (default 165). They use the same precedence chain, live-KV update plus User API restart semantics and startup snapshot behavior as the URL; unset or invalid values keep the defaults instead of disabling the adapter. Chat total-budget semantics are per delivered write: a budget raised above the 175-second edge read/send waits must be matched by raising those waits (and any outer gateway waits) above it. Deploy the [conversation frontend](../modules/AiTutor/Conversation.md#compatible-operator-smoke) with a compatible BFF/provider; record exact deployed frontend/API/provider revisions and perform its User Web page smoke separately from controlled tests.

## Signed Emenda uploads

The learner BFF signs only student identities resolved through the current authenticated account mapping. Provider trust, private-key mount, configuration keys, failure semantics and paired rollout are defined in [signed images-only admission](../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md#signed-images-only-admission). `start-api.sh` validates the configured host key file before stopping the existing container. Store the private PEM outside the checkout and image, mount it read-only, and keep its public verification PEM with the corresponding Emenda caller. Read-only staff BFFs do not need this private key. Verify actual Portal upload/replay and foreign-student rejection through the normal authenticated entry before claiming migration complete.

## User Web 外挂 Nginx 配置

`start-web.sh` 将脚本同级目录中的完整配置挂载到容器：

```text
conf/nginx.conf -> /etc/nginx/nginx.conf
```

部署人员必须将仓库中的假地址替换为实际局域网地址。User API upstream 示例：

```nginx
upstream api_backend {
    server <user-api-ip>:5003;
    keepalive 16;
}
```

User Web 同时是公共 `/oss/` 路径的 SeaweedFS 代理入口：

```nginx
location ^~ /oss/ {
    limit_except GET HEAD { deny all; }
    proxy_pass http://<seaweedfs-ip>:8333/;
    proxy_set_header Host $host;
}
```

`proxy_pass` 末尾的 `/` 用于移除公共路径前缀 `/oss/`。`Host` 必须保留公共请求域名，与后端 `Oss:PublicBaseUrl` 的 authority 一致。API 或 SeaweedFS 地址变化时，修改外挂配置，执行 `nginx -t`，然后重启 User Web；这两个 upstream 都不会从 Consul 动态渲染。

外挂文件如果通过覆盖、补丁或原子替换写入，运行中容器的单文件 bind mount 可能仍指向旧 inode。此时仅执行 `nginx -s reload` 不会读取新文件；应先用相同镜像对宿主机文件执行 `nginx -t`，再重启现有 User Web 容器以重新建立挂载，不需要重建镜像。

### Portal Web 统一边缘代理

User Web 同时承担公网 `/teacher/` 的统一边缘代理。Teacher Web 可以部署在另一台局域网宿主机，公网 Nginx 仍只访问 User Web 的 8001 端口。下方为节选，完整且权威的配置是 `src/user_portal/conf/nginx.conf`：它还定义 `map $http_x_forwarded_proto $console_forwarded_proto`、`log_format console_auth`，以及管理端（ADR-0030）的 `/api/console/auth/`、`/teacher/api/console/auth/`（只记录路径）和 `/console/` location，由 `tests/deployment/test-console-nginx.py` 检查：

```text
公网 Nginx -> User Web :8001 -> Teacher Web :8002 -> Teacher API :5004
```

User Web 外挂配置使用两个 Web 服务的 LAN host 映射地址：

```nginx
upstream teacher_web {
    server <teacher-web-ip>:8002;
    keepalive 16;
}


location /teacher/ {
    proxy_pass http://teacher_web;
    proxy_http_version 1.1;
    proxy_set_header Connection "";
    proxy_set_header Host $host;
    proxy_set_header X-Real-IP $remote_addr;
    proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
    proxy_set_header X-Forwarded-Proto $console_forwarded_proto;
    proxy_request_buffering off;
    proxy_read_timeout 120s;
    proxy_send_timeout 120s;
}

```

User Web 同时负责无尾斜线路径的规范化跳转。由于 User Web 位于 HTTPS 公网网关之后，精确重定向必须关闭绝对 URL，避免内部 HTTP 地址被返回给浏览器：

```nginx
location = /teacher {
    absolute_redirect off;
    return 301 /teacher/$is_args$args;
}

```

公网 Nginx 不再单独处理 Teacher 路径，只需将所有请求转发到 User Web：

```nginx
location / {
    proxy_pass http://<user-web-edge-ip>:8001;
    proxy_set_header Host $host;
    proxy_set_header X-Real-IP $remote_addr;
    proxy_set_header X-Forwarded-For $remote_addr;
    proxy_set_header X-Forwarded-Proto $scheme;
    proxy_request_buffering off;
}
```

公网网关的 `proxy_pass` 不能附加结尾 `/`，以保留 `/teacher/`、`/oss/` 和 `/api/` 等路径。Teacher Web 地址均来自 User Web 外挂 Nginx 配置，不读取 Consul。地址变化后应依次验证 User Web 的 `/teacher/`、`/teacher/health`，再切换公网入口并完成登录和业务验证。

## SSO 跳转

共享 `portalSwitch.ts` 基于当前 host 向相对路径 `/teacher/api/auth/sso` 发送切换请求。生产环境必须把 `/teacher/` 路由到 User Web 的统一边缘代理，并保持 User Portal 与 Teacher Portal 同域部署，以便浏览器同源存储可用。公网网关和 User Web 的代理配置都必须保留路径前缀。

## Console client networks (IKTPSM)

The console is closed until both the API and every Web proxy hop explicitly allow the administrator's originating network. Ordinary Portal routes are unaffected. See the shared [network boundary contract](../../../ruoyu.common/docs/bff-shared/AdminConsole.md#network-boundary) for proxy trust and failure semantics.

- API: set `USER_CONSOLE_ALLOWED_NETWORKS=192.168.50.0/24,fd12:3456::/48` in the deployment environment, substituting the actual client CIDRs. `user_portal/start-api.sh` and the deployment caller pass this as indexed `AdminConsole__AllowedNetworks__0`, `AdminConsole__AllowedNetworks__1`, etc. Direct container configuration uses the indexed keys. An empty or invalid list denies every console API/login request with `503 sign_in_unavailable`; a missing network never stops ordinary Portal startup. Restart the API after changes.
- Web: add those client CIDRs with value `1` inside the existing `geo $console_client_allowed` block in `conf/nginx.conf` (or `frontend/nginx.conf` when using the image configuration). For example, `192.168.50.0/24 1;`. The repository defaults to no allowed client networks and returns `403` with `no-store`. Keep the API upstream address, run `nginx -t`, and recreate Web to rebind the updated file. Do not mistake the block's trusted `proxy` ranges for client permissions.
- Edge: configure the same client permissions on User Web when it forwards staff console paths, as well as the relevant staff Web. The outer ingress must set `X-Forwarded-For $remote_addr`; private internal hops append with `$proxy_add_x_forwarded_for`. Direct API ports and internal Web hops remain behind this trusted network boundary.
- Rollout: existing consoles will be unavailable until both layers are configured. From an allowed network verify the console document and hosted login; from a denied network verify Web `403`, and API `503` where directly reachable for validation. A signed-in administrator must still be denied from a disallowed network.

## 健康检查

- API：`GET /health`，默认端口 5003，成功返回 HTTP 200。
- Web：`GET /`，默认 host 端口 8001，成功返回 HTTP 200。
- Teacher 代理：`GET /teacher/health`，成功时返回 Teacher Web 的健康 JSON。

## 联调验证

部署完成后的服务存活、认证和跨服务业务验证统一见 [`docs/deploy-test/`](../../../../docs/deploy-test/README.md)。生产同构 E2E case 见 [`tests/e2e/`](../../../../tests/e2e/README.md)。
