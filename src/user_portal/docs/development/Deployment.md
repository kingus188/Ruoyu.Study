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
    "Authority": "http://ruoyu-identity:5002"
  },
  "StudentService": {
    "Url": "http://ruoyu-student:5005"
  },
  "MistakeService": {
    "Url": "http://ruoyu-mistake:5007"
  },
  "TeacherPortal": {
    "Url": "http://ruoyu-teacher-portal-api:5004",
    "PublicUrl": "https://ry.zhoufan.asia",
    "SsoPath": "/api/auth/sso"
  }
}
```

> **`TeacherPortal:Url` vs `TeacherPortal:PublicUrl`**：
> - `Url`：user_portal 后端 → teacher_portal 后端的服务间 HTTP 调用地址（如 `CheckTeacher`），使用 docker 网络内部主机名。
> - `PublicUrl`：返回给前端用于跨源 SSO 表单 POST 的公开 URL（如 `https://ry.zhoufan.asia`）。生产环境必须配置，否则前端将退化为相对路径模式导致 SSO 失败（详见 `docs/modules/Auth/TeacherCheck/03-DESIGN.md`）。
> - 两者必须分开配置，不能混用。`PublicUrl` 不应以 `/` 结尾，`SsoPath` 必须以 `/` 开头，前端构造的 SSO URL 是 `${PublicUrl}${SsoPath}`。

## 健康检�?

- 无独立健康检查端点（�?BFF 代理，无独立数据库）
