# Deployment — 部署文档

## 镜像构建

```bash
# 从仓库根目录构建后端镜像
bash script/build-script/40-assistant-portal-api.build.sh

# 构建前端镜像
bash script/build-script/41-assistant-portal-web.build.sh
```

## 容器启动

```bash
# Assistant API 所在主机
CONSUL_HTTP_ADDR=192.168.100.10:8500 ./start-api.sh

# Assistant Web 所在主机；先将 conf/nginx.conf 中的假内网地址替换为实际 API 地址
./start-web.sh
```

仓库中的 `192.168.100.10` 是不可直接用于生产的假内网示例。部署人员必须在服务器实际脚本、Jenkins 环境变量、Consul live KV 和 `conf/nginx.conf` 中替换为真实地址。

## 网络与端口

| 资源 | 端口 | 网络 |
|------|------|------|
| Assistant Portal API | 容器 5021 / 宿主机 5021 | 使用宿主机发布端口，不依赖 `ruoyu-net` |
| Assistant Portal Frontend | 5176 (dev) / 容器 80（宿主机映射 8003） | 使用 Docker 默认 bridge，不依赖 `ruoyu-net`；通过 LAN IP 访问 API |

### Nginx 子路径访问

生产前端通过 `start-web.sh` 将部署目录下的 `conf/nginx.conf` 挂载到容器 `/etc/nginx/nginx.conf`。该文件中的 `upstream api_backend` 必须指向 Assistant API 的真实 LAN IP 和端口；API 地址变化时只需修改外挂配置并重启 Web 容器，无需重建镜像。

前端 nginx 同时支持根路径和 `/assistant/` 子路径访问（与 teacher_portal `/teacher/` 模式一致）：

| 访问路径 | 说明 |
|----------|------|
| `/` | 根路径访问（局域网直连） |
| `/assistant/` | 子路径访问（反向代理/同主机多站点场景） |
| `/assistant/api/` | API 反向代理（剥离 `/assistant` 前缀） |
| `/assistant/assets/` | 静态资源 |
| `/assistant/health` | 健康检查代理 |

前端 `vite.config.ts` 使用 `base: './'`（相对路径），`apiUrl()` 基于 `import.meta.env.BASE_URL` 拼接，因此子路径和根路径访问均可正常工作。

补充说明：

- 当前 `/assistant` 子路径访问由前端 Nginx 代理实现，不依赖后端 `Deployment:BasePath` 配置。
- Nginx 会将 `/assistant/api/` 反代到后端裸 `/api/`，因此后端当前无需感知 `/assistant` 前缀。

### 通过 User Web 暴露公网路径

Assistant Web 可以部署在局域网独立宿主机，由保留在公网入口侧的 User Web 统一代理。User Web 的 `conf/nginx.conf` 通过 LAN 地址访问 Assistant Web 的 host 映射端口，公网 Nginx 只需访问 User Web，不需要直连 Assistant Web 所在宿主机。

两层代理都必须保留原始 `/assistant/` 前缀：`proxy_pass` 只写 upstream，不附加结尾 `/`。完整的 User Web 和公网 Nginx 配置见 [User Portal 部署文档](../../../user_portal/docs/development/Deployment.md#assistant-web-统一边缘代理)。

跨主机迁移顺序：

1. 在目标宿主机准备镜像、`start-web.sh` 和 `conf/nginx.conf`，将 API upstream 改为实际 LAN 地址。
2. 先启动新 Assistant Web，验证 `/assistant/` 与 `/assistant/health`。
3. 在 User Web 外挂配置中加入新 Assistant Web upstream，验证配置后重启或重新创建 User Web，使单文件 bind mount 重新加载。
4. 先从 User Web 的 host 端口验证 `/assistant/`，再切换公网 Nginx。
5. 完成登录和常用业务验证后停止旧 Assistant Web；稳定后再清理旧容器。

## 环境变量

| 变量名 | 说明 | 示例 |
|--------|------|------|
| `CONSUL_HTTP_ADDR` | Consul 地址，由 `start-api.sh` 注入容器 | `192.168.100.10:8500`（仓库假内网示例） |
| `ConnectionStrings__Default` | PostgreSQL 连接串（dev 兜底，生产由 Consul `PostgreSql:*` + `Database:Name` 合成） | `Host=192.168.100.10;Database=ruoyu_assistant;...` |
| `Database__Name` | 数据库名（与 Consul 共享配置合成连接串） | `ruoyu_assistant` |
| `IdentityService__Authority` | Identity 服务地址（实际由 Consul提供） | `http://192.168.100.10:5002`（仓库假内网示例） |
| `IdentityService__AppId` | Assistant Portal 在 Identity 注册的 AppId | （部署时获取） |
| `IdentityService__AppSecret` | Assistant Portal 在 Identity 注册的 AppSecret | （部署时获取） |
| `MistakeService__Url` | Mistake 服务地址（实际由 Consul提供） | `http://192.168.100.10:5007`（仓库假内网示例） |
| `StudentService__Url` | Student 服务地址 | `http://192.168.100.10:5005`（示例内网地址） |
| `DocLibraryService__Url` | DocLibrary 服务地址 | `http://192.168.100.10:5012`（仓库假内网示例） |
| `QuestionBankService__Url` | QuestionBank 服务地址 | `http://ruoyu-questionbank:5007` |
| `Cors__AllowedOrigins__0` | 前端 origin | `http://localhost:5176` |

下游地址由 Consul `config/ruoyu/service-endpoints.json` 提供，环境变量可覆盖。仓库 seed 只用于首次初始化：已有 Consul live KV 不会因为修改 seed 或重启 Consul 而自动覆盖。跨主机迁移时必须显式更新 live KV，再重启 Assistant Portal API 使新值生效。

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
- API Pipeline 通过 `CONSUL_HTTP_ADDR`、`IDENTITY_URL`、`ASSISTANT_PORTAL_URL` 接收实际 LAN 地址；仓库默认值仅为假内网示例

### Identity 测试凭据注入

CI 环境通过 Jenkins Credentials 注入 Identity 测试凭据，避免在代码库中硬编码：

| Jenkins Credential ID | 类型 | 用途 |
|----------------------|------|------|
| `identity-test-app-id` | Secret Text | 测试应用 AppId |
| `identity-test-app-secret` | Secret Text | 测试应用 AppSecret |

> **凭据值**：与 Identity 服务 `start.sh` 中 `TEACHER_PORTAL_APP_ID/SECRET` 一致。CI 环境中 Teacher Portal 和 Assistant Portal 复用同一组凭据（Identity 的 `GatewayValidationService` 不绑定具体业务系统）。
>
> **首次配置**：需在 Jenkins → Manage Credentials 中手动添加这两个凭据。

### CI 管理密钥（ADMIN_API_KEY）

Assistant Portal 的 `POST /api/admin/assistants/by-user` 端点（用于注册助教）受 `X-Admin-Key` 头保护。`start-api.sh` 读取 `ADMIN_API_KEY` 环境变量并注入容器 `Admin__ApiKey`。

| 配置项 | CI 环境值 | 说明 |
|--------|---------|------|
| `ADMIN_API_KEY` | `ci-admin-key-2026` | 硬编码 CI 管理密钥，与 Teacher Portal 保持一致 |

> **Jenkinsfile-api 配置**：`ADMIN_API_KEY` 在 `environment` 块硬编码，并在 Deploy 阶段通过环境变量传递给 `start-api.sh`。Smoke Test 前置步骤使用 `X-Admin-Key: ci-admin-key-2026` 头注册助教账号。

### Smoke Test 联调验证

CI Smoke Test 不仅验证 `/health` 端点，还完成以下联调验证：

1. **JWKS 获取验证**：BFF 启动后从 Identity 获取 JWKS 公钥（验证 BFF → Identity 链路）
2. **认证流程验证**：通过 BFF 的 `/api/auth/send-sms-code` + `/api/auth/sms-login` 完成 SMS 登录（使用 `SMS_BYPASS_CODE=666666`）
3. **受保护接口验证**：用获取的 JWT 调用受保护接口，期望 200（非 401）

#### 前置步骤（深度2 之前必须执行）

sms-login 要求 JWT 中包含 `assistant` 角色，该角色由 Identity 通过回调机制注入。因此 Smoke Test 在深度2 之前必须完成以下前置步骤：

1. **注册回调 URL**：`POST {Identity}/api/auth/callback/register`，注册 Identity 主机可达的 Assistant API 地址；仓库假内网示例为 `http://192.168.100.10:5021/api/auth/callback`（TTL=-1 永不过期，幂等可重复执行，并校验响应 `success=true`）
2. **Identity Admin 登录**：`POST {Identity}/api/admin/session/login`，获取 Admin Cookie
3. **创建/查找助教 Identity 账户**：`POST {Identity}/api/admin/users/phone`（phone=13800003333），失败时通过 Gateway API 搜索已存在账户
4. **注册助教**：`POST {AssistantPortal}/api/admin/assistants/by-user`，Header `X-Admin-Key: ci-admin-key-2026`，Body `{userId, phone, subjects:[1], username}`（200/400 均视为成功，幂等）

> **与 Teacher Portal 一致**：Assistant Portal 的回调机制和助教注册流程与 Teacher Portal 完全对称（`teachers/by-user` vs `assistants/by-user`），仅端点路径和角色名不同。

#### send-sms-code 失败降级

CI 容器默认 Production 环境，`ISmsSender` 注册为 `ThrowingSmsSender`，`send-sms-code` 端点会抛异常。`SMS_BYPASS_CODE=666666` 只在 `sms-login` 校验阶段生效，不作用于 `send-sms-code`。因此 Jenkinsfile-api 中 `send-sms-code` 失败降级为 WARNING，不阻断后续验证。

Smoke Test 脚本内联在 `Jenkinsfile-api` 的 `Smoke Test` stage 中。

## Identity AppId/AppSecret 注册

部署 Assistant Portal 后，需通过 Identity 的 `POST /api/auth/callback/register` 接口注册：

```http
POST /api/auth/callback/register
X-Admin-AppId: <Assistant Portal AppId>
X-Admin-AppSecret: <Assistant Portal AppSecret>
Content-Type: application/json

{
  "callbackUrl": "http://192.168.100.10:5021/api/auth/callback",
  "ttlSeconds": -1
}
```

HTTP 200 不代表业务注册成功，必须确认响应 JSON 中 `success` 为 `true`。详见 Identity 服务文档。
