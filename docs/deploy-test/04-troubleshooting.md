# 故障排查指南

> 按"现象 → 根因 → 修复命令"组织。每条都附识别命令和修复脚本引用。

---

## 一、容器层问题

### 1.1 容器启动失败

**现象**：`docker ps` 看不到容器，或状态为 `Exited`。

**排查**：
```bash
# 看所有容器（包括已退出）

> **迁出说明（2026-09-24）**：本文中的 `src/admin_portal` / `admin_portal` 路径已随 Admin Portal 迁出为外部仓库 [Ruoyu.Admin](https://github.com/philfanzhou/Ruoyu.Admin)（[ADR-0010](../../docs/adr/0010-extract-ruoyu-admin.md)），在本仓库已不存在；Ruoyu.Admin 本身也已按 [ADR-0030](../../docs/adr/0030-portal-hosted-administration.md) 停用。本文保留原始描述作为历史记录，不作为当前运行手册使用。

docker ps -a --filter "name=ruoyu-"

# 看退出码和日志
docker logs <container-name>
```

**常见原因**：

| 退出码 | 含义 | 修复 |
|--------|------|------|
| 139 | SIGSEGV（段错误） | 检查是否连不上 DB（如 127.0.0.1:5432 Connection refused） |
| 137 | OOM Killed | `docker stats` 看内存，限制调大 |
| 1 | 应用异常 | 看 `docker logs` 的 stack trace |

**典型场景**：Admin Portal 启动报 139，日志显示 `Failed to connect to 127.0.0.1:5432` → 触发 N2，环境变量键名错误（✅ 已代码修复：`admin_portal/start.sh` 已将 `StudentGrpcService__Address` 改为 `StudentService__Url`，重建镜像即可）。

### 1.2 容器状态 Restarting

**现象**：`docker ps` 显示 `Restarting (139) Less than a second ago`。

**排查**：
```bash
docker logs --tail 30 <container-name>
```

通常是启动时抛未处理异常（如 DB 连接失败、配置缺失）。修配置后重启容器。

### 1.3 端口冲突

**现象**：`docker run` 报 `bind: address already in use`。

**排查**：
```bash
# 找占用端口的进程
sudo lsof -i :<port>   # Linux
sudo netstat -tlnp | grep <port>
```

**注意**：Mistake 已发布 host 端口 5007。（原 QuestionBank 亦监听 5007，现已迁出为外部仓库 Quaestura，ADR-0011；本环境不再部署它，该端口冲突已消解。）

---

## 二、网络层问题

### 2.1 容器间无法通信

**现象**：服务 A 调用服务 B 报 `Connection refused` 或 `Name resolution failed`。

**排查**：
```bash
# 确认容器网络模式和已发布端口
docker inspect <container-a> | grep -A 20 "Networks"
docker inspect <container-b> | grep -A 20 "Networks"

# 从调用方宿主机访问目标服务的 host 端口
curl -s -o /dev/null -w "%{http_code}" http://<target-host>:<host-port>/
```

**同机 Docker/服务通信的常见原因**：
- 服务没有发布目标 host 端口
- Consul KV 中的地址或端口错误
- 目标端口不对（参见端口映射表）

跨主机服务不能使用 Docker 容器名。应从调用方宿主机和调用方容器分别检查 Consul 中的局域网地址：

```bash
curl -fsS http://192.168.100.10:<host-port>/health
docker exec <caller> sh -c 'cat /app/data/consul/cache.json'
```

`192.168.100.10` 只是仓库示例，执行时替换为实际地址。

### 2.2 宿主机无法访问端口

**现象**：`curl http://localhost:<port>/` 超时或 000。

**排查**：
```bash
# 看端口映射
docker ps --format "table {{.Names}}\t{{.Ports}}" | grep <port>

# 确认端口监听
sudo ss -tlnp | grep <port>
```

**原因**：
- 容器无 `-p` 映射（内部端口只能容器间访问）
- 端口未启动（容器还在初始化）

---

## 三、数据库问题

### 3.1 数据库不存在

**现象**：服务启动报 `database "ruoyu_study_xxx" does not exist`（错误码 3D000）。

**修复**：
```bash
docker exec -i ruoyu-postgres psql -U postgres <<'SQL'
CREATE DATABASE ruoyu_study_xxx;
SQL
```

或一次性创建所有业务数据库，见 [01-runbook.md 1.3 节](./01-runbook.md#13-创建业务数据库)。

### 3.2 表不存在

**现象**：服务运行时报 `relation "xxx" does not exist`（错误码 42P01）。

**识别具体表**：
```bash
docker logs <container> 2>&1 | grep "does not exist" | head -3
```

**按场景修复**：

| 服务 | 缺失表 | 修复 |
|------|--------|------|
| SignaCore | `security_keys` 等 | 检查实际镜像 ID、bootstrap 文件中的数据库目标、数据库权限和 migration 失败原因；不要注入旧 Identity 的 AutoMigrate 开关 |
| Homework | `homework` 等 4 张 | ✅ 已代码修复（DatabaseInitializer 拓扑排序，N6） |
| DocLibrary | `document_parses` 等 5 张 | ✅ 已代码修复（DatabaseInitializer 拓扑排序，N6） |
| Admin | `OssAuditRecords` | ✅ 已代码修复（Program.cs switch 补全 case，N3） |

> 所有缺失表问题（N3/N6）已通过代码修复解决，服务启动时会自动按 FK 依赖顺序创建表，不再需要手动建表脚本。

### 3.3 DB 连接失败

**现象**：服务启动报 `Failed to connect to 127.0.0.1:5432` 或 `Connection refused`。

**根因**：环境变量配置键名错误，导致服务读到默认值 `localhost`。

**典型场景**：
- Admin Portal：start.sh 用 `ConnectionStrings__AuditDb`（正确），代码读 `GetConnectionString("AuditDb")`
- 修复脚本中误写成 `ConnectionStrings__AuditDatabase`（错误）→ 服务读不到，回退到默认 `localhost`

**排查**：
```bash
# 看容器实际生效的环境变量
docker exec <container> env | grep -i connection
docker exec <container> env | grep -i database
```

对比 Program.cs 的 `Configuration["KeyName"]` 或 `GetConnectionString("xxx")`。

---

## 四、认证问题

### 4.1 unsupported_grant_type

**现象**：`POST /api/auth/token` 返回 `{"success":false,"message":"unsupported_grant_type"}`。

**根因**：JSON 字段名错误。Identity 用 **camelCase**，不是 OAuth2 标准的 snake_case。

**正确写法**：
```json
{"grantType":"password","username":"admin","password":"<signacore-admin-password-from-secret-store>"}
```

**错误写法**：
```json
{"grant_type":"password","username":"admin","password":"<signacore-admin-password-from-secret-store>"}
```

支持的 grantType：`password`, `sms`, `wechat_code`, `refresh_token`

### 4.2 SMS 登录失败

**现象**：`{"success":false,"message":"Invalid verification code"}` 或类似。

**排查**：
```bash
# 确认 SignaCore 数据库设置版本和 SMS 配置状态（管理页面不回传 secret 明文）
docker logs --tail 100 signacore | grep -E "ConfigurationVersion|Installation"
```

**修复**：在 SignaCore 认证管理页面配置 SMS profile、OTP HMAC key、旁路码与白名单，保存后按提示重启所有 SignaCore 实例。旁路码只允许隔离测试环境使用；这些值属于数据库设置，不再由容器环境变量注入。

### 4.3 BFF 调用下游报 401

**现象**：BFF 日志报 `WWW-Authenticate: Bearer` 或 `401 Unauthorized`。

**根因**：JWT 验证失败。可能原因：
- Identity JWKS 端点不可达
- BFF 未配置 `IdentityService:Authority`
- 时间不同步（JWT `iat`/`exp` 校验失败）

**排查**：
```bash
# 确认 Identity OIDC 发现端点
curl https://identity.test.ruoyu.study/.well-known/openid-configuration | python3 -m json.tool

# 确认 JWKS 端点
curl https://identity.test.ruoyu.study/.well-known/jwks | python3 -m json.tool

# 确认容器时间
docker exec signacore date
docker exec ruoyu-user-api date
```

### 4.4 Portal/DocLibrary 启动报 IdentityService 未配置

**现象**：日志报 `IdentityService:AppId and IdentityService:AppSecret must be configured`。

**根因**：start.sh 中 `IDENTITY_APP_ID=""` 和 `IDENTITY_APP_SECRET=""` 为空。

**修复**：按 [部署入口](./README.md#部署命令) 从 secret 注入四个 Portal 与 DocLibrary 的五组独立凭据；注册脚本校验回调、短信策略、Shared audience 和凭据有效性后再重启容器。

### 4.5 SignaCore live 但不 ready

**现象**：`/health/live` 返回 200，`/health/ready` 或兼容 `/health` 返回 503，Ruoyu 重建脚本以状态 2 停止。

**含义**：这不是容器崩溃。缺少 `signacore.bootstrap.json` 时处于 Bootstrap Configuration Mode；数据库已连接但应用设置未完成时处于 first-run application setup。两种状态都会阻止 discovery、JWKS、token 和普通管理 API，Ruoyu 下游不得启动或接收流量。

**处理**：

1. 确认 `SIGNACORE_CONFIG_DIR` 持久化、读写挂载到 `/app/config`，且容器运行身份可写；
2. 从 `docker logs signacore` 取得仅显示一次的一次性 code，不要写入工单；
3. 打开 SignaCore 页面完成当前阶段；
4. 确认 `/health/ready` 返回 200 后重跑 Ruoyu 部署脚本。

不要把 config 挂载改为只读，不要用 `RSA_MASTER_KEY`、`Jwt__*` 或 `Endpoints__PublicBaseUrl` 环境变量绕过设置流程。

---

## 五、配置问题

### 5.1 服务监听错误端口

**现象**：容器 Up，但目标端口无响应。

**识别**：
```bash
docker logs <container> 2>&1 | grep "Now listening on"
```

如果显示的端口和预期不符，说明被 appsettings 中的 Kestrel 配置覆盖。

**修复**：
- 方案 A：重启容器加 `-e Kestrel__Endpoints__Http__Url="http://*:<port>"`
- 方案 B：方案 A 不行时加 `-e ASPNETCORE_URLS="http://+:<port>"` 并移除 Kestrel 配置段

### 5.2 BFF 调用下游用错配置键

**现象**：BFF 日志显示调用 `localhost:<port>` 而非容器名。

**识别**：
```bash
docker logs <bff-container> 2>&1 | grep "localhost:"
```

**典型场景**：Admin Portal 调用 `localhost:5005`（N2），应改为 Consul `StudentService:Url` 中配置的可达地址；跨主机示例为 `http://192.168.100.10:5005`。

**修复**：用正确的环境变量名重启容器。关键对照表：

| 服务 | start.sh 错误键名 | Program.cs 正确键名 |
|------|------------------|---------------------|
| Admin Portal | `StudentGrpcService__Address` | `StudentService:Url` |
| Admin Portal | `MistakeService__Url`（正确，旧名 `MistakeService__BaseUrl`，已改为 `Url`） | `MistakeService:Url` |
| Admin Portal | `ConnectionStrings__AuditDb`（正确） | `ConnectionStrings:AuditDb` |
| Admin Portal | `Oss__BucketName`（正确） | `Oss:BucketName` |

### 5.3 容器内 curl 不存在

**现象**：`docker exec <container> curl ...` 报 `executable file not found`。

**根因**：.NET runtime 镜像不含 curl/wget。

**修复**：直接从目标机或调用方宿主机访问已发布端口：
```bash
curl -s -o /dev/null -w "%{http_code}" http://<target-host>:<host-port>/
```

### 5.4 前端 Nginx 在 API 容器重建后返回 502

**现象**：API 的 host 端口直连正常，公网 `/api/` 返回 502，Loki 中没有对应 API 请求。

**根因**：前端 Nginx 在启动时解析了 Docker 上游容器名；API 容器重建后 IP 改变，Nginx 仍缓存旧地址。

**修复**：确认新 API 健康后重启对应前端容器，让 Nginx 重新解析上游。User、Teacher、Assistant Portal 均适用。若前端直接代理局域网 API，应在部署目录的 Nginx 配置中使用实际 host 地址。

---

## 六、Consul 问题

### 6.1 服务读不到 Consul 配置

**现象**：服务用了错误的配置值（如 OpenSearch URL 不对）。

**排查**：
```bash
# 看 Consul KV 实际值
curl -s http://localhost:8500/v1/kv/config/ruoyu?recurse=true | python3 -m json.tool

# 确认 Consul start.sh 使用只初始化缺失键的 seed 逻辑
grep -i "seed_kv" /mnt/data1/Ruoyu.Study/script/env-script/06-consul/start.sh
```

**注意**：Consul start.sh 使用 `cas=0`，已有 KV 会保留。仓库 `config/kv/*.json` 只负责首次初始化；后续手动修改不会在重启时被覆盖。

### 6.2 Consul 服务列表为空

**现象**：`curl http://localhost:8500/v1/catalog/services` 返回 `{}`。

**结论**：调用链从 KV 获取地址，不依赖 Catalog；部分服务可能注册实例。Catalog 为空本身不能证明故障，应检查 live KV、目标 host 端口和调用方本地缓存。

---

## 七、构建问题

### 7.1 NuGet 还原失败

**现象**：`00-all.build.sh` 报 `Unable to load the service index` 或 DNS 解析失败。

**修复**：
```bash
# 检查网络
ping nuget.org

# 用国内镜像（如需）
export NUGET_SOURCE=https://nuget.cdn.azure.cn/v3/index.json
```

### 7.2 缺少 Consul.Shared COPY

**现象**：构建 DocLibrary/Homework/Mistake 时报 `CS0234: The type or namespace name 'Consul' does not exist`。

**根因**：Dockerfile 缺少 `COPY` Consul.Shared 项目。

**修复**：不要回退已有修复。检查 Dockerfile 应包含：
```dockerfile
COPY src/services/ruoyu.consul.shared/*.csproj ./src/services/ruoyu.consul.shared/
# ... dotnet restore ...
COPY src/services/ruoyu.consul.shared/ ./src/services/ruoyu.consul.shared/
```

### 7.3 前端 npm install 失败

**现象**：npm install 报 `engine` 不匹配或网络错误。

**修复**：
```bash
# 确认 Node 版本
node --version  # 应 ≥ 20.19

# 用国内镜像
npm config set registry https://registry.npmmirror.com
```

---

## 八、通用排查流程

遇到未知问题时按此顺序排查：

1. **看容器状态**：`docker ps -a --filter "name=ruoyu-"`
2. **看容器日志**：`docker logs --tail 50 <container>`
3. **看环境变量**：`docker exec <container> env | grep -iE "url|service|connection"`
4. **看数据库**：在 PostgreSQL 宿主机执行 `docker exec ruoyu-postgres psql -U postgres -l`，或从调用方使用 `psql -h <postgres-host> -p 5432`
5. **看网络**：检查容器的默认 bridge、Consul 地址、host 端口和防火墙；不要为 E2E 临时创建自定义 Docker 网络
6. **看 Consul KV**：`curl -s http://localhost:8500/v1/kv/config/ruoyu?recurse=true | python3 -m json.tool`
7. **跑生产同构 E2E**：先按 [`tests/e2e/README.md`](../../tests/e2e/README.md) 配置账号，再执行 `bash tests/e2e/run.sh`

---

## 九、何时停下来问用户

根据任务约束，遇到以下情况**停下问用户**，不要在错误路径上反复重试：

- 代码路径不对（找不到 `PROJECT.md` 或 `start.sh`）
- Docker 数据目录不在 /mnt/data1
- 关键服务（Identity / PostgreSQL / Consul）起不来
- 需要修改 repo 代码才能继续（任务约束不允许）
- 需要执行 `git commit` / `git push`（任务约束不允许）
- 凭据失效或权限不足
- 测试用例需要业务数据准备（如 T4/T5）
