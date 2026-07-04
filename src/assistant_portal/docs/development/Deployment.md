# Deployment — 部署文档

## 镜像构建

```bash
# 后端镜像
docker build -f backend/AssistantWebApi/Dockerfile -t ruoyu.assistant:20260704 .

# 前端镜像
docker build -f frontend/Dockerfile -t ruoyu.assistant-web:20260704 .
```

## 容器启动

```bash
./start.sh
```

## 网络与端口

| 资源 | 端口 | 网络 |
|------|------|------|
| Assistant Portal API | 5021 | ruoyu-net |
| Assistant Portal Frontend | 5176 (dev) / 80 (prod nginx) | ruoyu-net |

## 环境变量

| 变量名 | 说明 | 示例 |
|--------|------|------|
| `ConnectionStrings__Default` | PostgreSQL 连接串 | `Host=ruoyu-postgres;Database=ruoyu_assistant;...` |
| `IdentityService__Authority` | Identity 服务地址 | `http://ruoyu-identity:5002` |
| `IdentityService__AppId` | Assistant Portal 在 Identity 注册的 AppId | （部署时获取） |
| `IdentityService__AppSecret` | Assistant Portal 在 Identity 注册的 AppSecret | （部署时获取） |
| `MistakeService__GrpcUrl` | Mistake 服务地址 | `http://ruoyu-mistake:5006` |
| `DocLibrary__Url` | DocLibrary 服务地址 | `http://ruoyu-doclibrary:5012` |
| `QuestionBank__Url` | QuestionBank 服务地址 | `http://ruoyu-questionbank:5007` |
| `Cors__AllowedOrigins__0` | 前端 origin | `http://localhost:5176` |

## 部署顺序

```
基础设施 → Identity → Mistake/Student/DocLibrary/QuestionBank → Assistant Portal
```

Assistant Portal 必须在 Identity 之后启动（依赖 Identity 签发 Token）。

## Identity AppId/AppSecret 注册

部署 Assistant Portal 后，需通过 Identity 的 `POST /api/auth/callback/register` 接口注册：

```http
POST /api/auth/callback/register
{
  "appId": "<Assistant Portal AppId>",
  "appSecret": "<Assistant Portal AppSecret>",
  "callbackUrl": "http://ruoyu-assistant:5021/api/auth/callback"
}
```

详见 Identity 服务文档。
