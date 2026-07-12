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
| Assistant Portal API | 5021（容器内） | ruoyu-net |
| Assistant Portal Frontend | 5176 (dev) / 80 (prod nginx，宿主机映射 8003) | ruoyu-net |

### Nginx 子路径访问

前端 nginx 同时支持根路径和 `/assistant/` 子路径访问（与 teacher_portal `/teacher/` 模式一致）：

| 访问路径 | 说明 |
|----------|------|
| `/` | 根路径访问（局域网直连） |
| `/assistant/` | 子路径访问（反向代理/同主机多站点场景） |
| `/assistant/api/` | API 反向代理（剥离 `/assistant` 前缀） |
| `/assistant/assets/` | 静态资源 |
| `/assistant/health` | 健康检查代理 |
| `/oss/` | SeaweedFS 代理（预签名 URL 直连） |

前端 `vite.config.ts` 使用 `base: './'`（相对路径），`apiUrl()` 基于 `import.meta.env.BASE_URL` 拼接，因此子路径和根路径访问均可正常工作。

补充说明：

- 当前 `/assistant` 子路径访问由前端 Nginx 代理实现，不依赖后端 `Deployment:BasePath` 配置。
- Nginx 会将 `/assistant/api/` 反代到后端裸 `/api/`，因此后端当前无需感知 `/assistant` 前缀。

## 环境变量

| 变量名 | 说明 | 示例 |
|--------|------|------|
| `ConnectionStrings__Default` | PostgreSQL 连接串 | `Host=ruoyu-postgres;Database=ruoyu_assistant;...` |
| `IdentityService__Authority` | Identity 服务地址 | `http://ruoyu-identity:5002` |
| `IdentityService__AppId` | Assistant Portal 在 Identity 注册的 AppId | （部署时获取） |
| `IdentityService__AppSecret` | Assistant Portal 在 Identity 注册的 AppSecret | （部署时获取） |
| `MistakeService__BaseUrl` | Mistake 服务地址 | `http://ruoyu-mistake:5007` |
| `StudentService__Url` | Student 服务地址 | `http://ruoyu-student:5005` |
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
