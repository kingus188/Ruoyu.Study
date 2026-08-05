# 部署与运维

## 构建与部署

- API Dockerfile：`backend/Dockerfile`
- 前端 Dockerfile：`frontend/Dockerfile`
- API 部署脚本：`start-api.sh`
- 前端部署脚本：`start-web.sh`
- 前端运行时 Nginx 配置：`conf/nginx.conf`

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
    "Url": "http://192.168.100.10:5004",
    "SsoPath": "/api/auth/sso"
  }
}
```

下游地址变化时必须同时维护：

1. 仓库 seed：`script/env-script/06-consul/config/kv/service-endpoints.json`。
2. Consul live KV：`config/ruoyu/service-endpoints.json`。
3. 读取这些配置的运行中服务；修改 live KV 后重启 User Portal API 才会加载新值。

只修改 seed 文件不会覆盖已经存在的 live KV。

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

## SSO 跳转

`teacher-portal-config` 端点返回 `url=""`，前端基于当前 host 使用相对路径 `/teacher/api/auth/sso` 构造表单 POST。生产环境的外层反向代理必须把 `/teacher/` 路由到 Teacher Portal，并保持 User Portal 与 Teacher Portal 同域部署，以便浏览器同源存储可用。

## 健康检查

- API：`GET /health`，默认端口 5003，成功返回 HTTP 200。
- Web：`GET /`，默认 host 端口 8001，成功返回 HTTP 200。

## Jenkins 参数

`Jenkinsfile-api` 支持以下部署参数：

| 参数 | 仓库示例默认值 | 用途 |
|------|----------------|------|
| `CONSUL_HTTP_ADDR` | `192.168.100.10:8500` | API 启动时访问 Consul |
| `USER_PORTAL_URL` | `http://192.168.100.10:5003` | API Smoke Test 地址 |

在实际 Jenkins 环境中必须用真实局域网地址覆盖这些示例值。
