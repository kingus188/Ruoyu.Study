# 部署与运维

## 构建与部署

- API Dockerfile：`scripts/10.user-portal/1.build.api/Dockerfile`
- 前端 Dockerfile：`scripts/10.user-portal/2.build.web/Dockerfile`
- API 部署脚本：`scripts/10.user-portal/3.deploy.api/start.sh`
- 前端部署脚本：`scripts/10.user-portal/4.deploy.web/start.sh`

## 配置项

### 服务端口

| 端口 | 协议 | 用途 |
|------|------|------|
| (动态) | HTTP | 用户门户后端 |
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

## 健康检查

- 无独立健康检查端点（纯 BFF 代理，无独立数据库）
