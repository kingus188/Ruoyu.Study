# 部署与运�?

## 构建与部�?

- API Dockerfile：`backend/Dockerfile`
- 前端 Dockerfile：`frontend/Dockerfile`
- API 部署脚本：`scripts/10.user-portal/3.deploy.api/start.sh`
- 前端部署脚本：`scripts/10.user-portal/4.deploy.web/start.sh`

## 配置�?

### 服务端口

| 端口 | 协议 | 用途 |
|------|------|------|
| 5003（容器内固定） | HTTP | 用户门户后端 + 健康检查 |
| host 映射端口 | — | host 访问容器服务的映射端口（`start-api.sh` 的 `Port` 变量，`-p ${Port}:5003`） |
| 5173 | HTTP | 用户门户前端（独立容器） |

> **HTTP 监听端口固定为 5003**：硬编码在 `Program.cs` 的 `ConfigureKestrel` 中，不通过 `ASPNETCORE_URLS` 环境变量控制，Dockerfile 也不再设置 `ENV ASPNETCORE_URLS`。host 端口映射通过 `start-api.sh` 的 `Port` 变量控制。

### 部署环境变量

`start-api.sh` 从宿主环境读取以下变量并注入容器，部署前必须设置：

| 环境变量 | 容器配置键 | 用途 |
|---------|-----------|------|
| `IDENTITY_APP_ID` | `IdentityService:AppId` | user_portal 调用 Identity SMS 发送 / token 交换的 X-Admin-AppId 头 |
| `IDENTITY_APP_SECRET` | `IdentityService:AppSecret` | user_portal 调用 Identity SMS 发送 / token 交换的 X-Admin-AppSecret 头 |
| `TEACHER_ADMIN_API_KEY` | `TeacherPortal:AdminApiKey` | user_portal 调用 teacher_portal `/api/auth/check-teacher` 的 X-Admin-Key 头（为空时 check-teacher 自动降级返回 isTeacher=false） |

> **AppId/AppSecret 取值**：在 Identity 服务注册一个独立应用后获取，不要复用 teacher_portal 的凭据。`TEACHER_ADMIN_API_KEY` 需与 teacher_portal `start-api.sh` 的 `ADMIN_API_KEY` 一致。

> **启动强制校验**：`Program.cs` 在启动时强校验 `IdentityService:AppId` 和 `IdentityService:AppSecret`，未配置或为空时直接抛 `InvalidOperationException` 拒绝启动（与 teacher_portal 一致），避免"启动成功但 SMS 登录运行时失败"的隐性 bug。

### 下游服务配置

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
  "TeacherPortal": {
    "Url": "http://ruoyu-teacher-portal-api:5004",
    "SsoPath": "/api/auth/sso"
  }
}
```

`192.168.100.10` 是仓库假内网示例。Identity、Student 和 Mistake 的实际地址来自 Consul，部署时必须同时维护 seed/live KV，并在地址变化后重启 User Portal API。

`192.168.100.10` 是仓库示例内网地址。Student 跨主机部署时，应在 Consul live KV 中改为实际可达地址并重启 User Portal API；只修改 seed JSON 不会覆盖已有 KV。

> **SSO 跳转说明**：`teacher-portal-config` 端点固定返回 `url=""`，前端基于当前 host 用相对路径 `/teacher/api/auth/sso` 构造表单 POST。生产部署要求外层反向代理把 `/teacher/` 前缀路由到 teacher_portal 后端，且 user_portal 与 teacher_portal 必须同域（同源）部署，以便 localStorage 同源共享。换域名无需改此配置。

### 前端 Nginx 与 OSS 公网入口

User Web 是仓库内唯一的 `/oss/` 代理入口。`start-web.sh` 从脚本同级目录挂载完整配置：

```text
conf/nginx.conf -> /etc/nginx/nginx.conf
```

部署目录中的配置必须满足：

```nginx
location ^~ /oss/ {
    limit_except GET HEAD { deny all; }
    proxy_pass http://<seaweedfs-ip>:8333/;
    proxy_set_header Host $host;
}
```

`proxy_pass` 末尾的 `/` 用于移除公共路径前缀 `/oss/`。`Host` 必须保留公共请求域名，与后端 `Oss:PublicBaseUrl` 的 authority 一致。SeaweedFS 地址变化时，部署人员修改此挂载文件并重启 User Web；该地址不从 Consul 动态渲染。

## 健康检�?

- 无独立健康检查端点（�?BFF 代理，无独立数据库）
