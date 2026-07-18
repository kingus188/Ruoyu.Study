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
    "AdminApiKey": "",
    "SsoPath": "/api/auth/sso"
  }
}
```

## 健康检�?

- 无独立健康检查端点（�?BFF 代理，无独立数据库）
