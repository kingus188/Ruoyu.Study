# 部署与运�?

## 构建与部�?

- API Dockerfile：`backend/Dockerfile`
- 前端 Dockerfile：`frontend/Dockerfile`
- API 部署脚本：`scripts/10.user-portal/3.deploy.api/start.sh`
- 前端部署脚本：`scripts/10.user-portal/4.deploy.web/start.sh`

## 配置�?

### 服务端口

| 端口 | 协议 | 用�?|
|------|------|------|
| (动�? | HTTP | 用户门户后端 |
| 5173 | HTTP | 用户门户前端 |

### 下游服务配置

```json
{
  "IdentityService": {
    "GrpcUrl": "http://ruoyu-identity:5001",
    "Authority": "http://ruoyu-identity:5002"
  },
  "StudentService": {
    "GrpcUrl": "http://ruoyu-student:5005"
  },
  "MistakeService": {
    "GrpcUrl": "http://ruoyu-mistake:5006"
  },
  "TeacherPortal": {
    "InternalUrl": "http://ruoyu-teacher-portal-api:5004",
    "AdminApiKey": "",
    "SsoPath": "/api/auth/sso"
  }
}
```

## 健康检�?

- 无独立健康检查端点（�?BFF 代理，无独立数据库）
