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

## CI/CD 配置

### Jenkins Pipeline

- Pipeline 定义：`Jenkinsfile-api`（API）/ `Jenkinsfile-web`（前端）
- 触发方式：`pollSCM('H/5 * * * *')`（每 5 分钟轮询 SCM）
- 仓库路径：`/mnt/data1/Ruoyu.Study`（CI 服务器主仓库，bind-mount）

### Identity 测试凭据注入

CI 环境通过 Jenkins Credentials 注入 Identity 测试凭据，避免在代码库中硬编码：

| Jenkins Credential ID | 类型 | 用途 |
|----------------------|------|------|
| `identity-test-app-id` | Secret Text | 测试应用 AppId |
| `identity-test-app-secret` | Secret Text | 测试应用 AppSecret |

> **凭据值**：与 Identity 服务 `start.sh` 中 `TEACHER_PORTAL_APP_ID/SECRET` 一致。CI 环境中 Teacher Portal 和 Assistant Portal 复用同一组凭据（Identity 的 `GatewayValidationService` 不绑定具体业务系统）。
>
> **首次配置**：需在 Jenkins → Manage Credentials 中手动添加这两个凭据。

### Smoke Test 联调验证

CI Smoke Test 不仅验证 `/health` 端点，还完成以下联调验证：

1. **JWKS 获取验证**：BFF 启动后从 Identity 获取 JWKS 公钥（验证 BFF → Identity 链路）
2. **认证流程验证**：通过 BFF 的 `/api/auth/send-sms-code` + `/api/auth/sms-login` 完成 SMS 登录（使用 `SMS_BYPASS_CODE=666666`）
3. **受保护接口验证**：用获取的 JWT 调用受保护接口，期望 200（非 401）

联调脚本位于 `tests/integration/scripts/ci-smoke-test.sh`。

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
