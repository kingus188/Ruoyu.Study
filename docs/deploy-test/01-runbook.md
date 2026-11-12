# 实战执行手册

> 按章节顺序执行即可完成一次完整部署 + 联调测试。
> 本手册沉淀自 2026-07-12 一次真实执行，每一步都标注**踩坑警告**和**如何识别**。

---

## 0. 前置准备

### 0.1 SSH 连接

```bash
# Windows (PowerShell + Posh-SSH)
Install-Module Posh-SSH -Force -SkipPublisherCheck -Scope CurrentUser
$pwd = ConvertTo-SecureString '<password>' -AsPlainText -Force
$cred = New-Object System.Management.Automation.PSCredential('<user>', $pwd)
$session = New-SSHSession -ComputerName '<ip>' -Credential $cred -AcceptKey

# Linux / macOS
ssh <user>@<ip>
```

### 0.2 验证目标机环境

```bash
# 1. 确认代码位置
ls /mnt/data1/Ruoyu.Study/PROJECT.md

# 2. 更新代码到最新
cd /mnt/data1/Ruoyu.Study && git pull

# 3. 确认 Docker 可用
docker --version && docker info | head -5

# 4. 确认磁盘空间（/mnt/data1 至少 50G 可用）
df -h /mnt/data1

# 5. 确认 Docker 数据目录
docker info | grep "Docker Root Dir"
```

> ⚠️ **踩坑警告 N4：Docker Root Dir 不在 /mnt/data1**
>
> 若 `Docker Root Dir` 显示 `/var/lib/docker`（系统盘），意味着 Docker 镜像/容器数据写系统盘。
> 本次执行中此值为 `/var/lib/docker`，未阻塞测试但属于运维风险。
>
> **修复方法**（如需迁移，需停 Docker 服务，本手册不强制）：
> ```bash
> # 迁移前先停 Docker
> sudo systemctl stop docker
> # 修改 /etc/docker/daemon.json 加 {"data-root": "/mnt/data1/docker"}
> # 迁移数据
> sudo rsync -aP /var/lib/docker/ /mnt/data1/docker/
> sudo systemctl start docker
> ```

---

## 1. 启动基础设施

### 1.1 按编号顺序启动

```bash
cd /mnt/data1/Ruoyu.Study/script/env-script

./01-postgres/start.sh       # PostgreSQL，必须先起
./02-seaweedfs/start.sh      # SeaweedFS S3
./03-opensearch/start.sh     # OpenSearch
./04-loki/start.sh           # 可选，失败不阻塞
./05-grafana/start.sh        # 可选，失败不阻塞
./06-consul/start.sh         # Consul
```

> **注意**：部分脚本末尾有 `docker logs -f`，会阻塞当前 shell。用 `&` 后台运行或 `Ctrl+C` 退出日志跟随（容器继续在后台运行）。

### 1.2 验证基础设施

```bash
# PostgreSQL
docker exec ruoyu-postgres pg_isready
# 预期：/var/run/postgresql:5432 - accepting connections

# Consul KV
curl -s http://localhost:8500/v1/kv/config/ruoyu?recurse=true | head -c 200

# OpenSearch
curl -s http://localhost:9200/_cluster/health | python3 -m json.tool
# 预期：status=green

# SeaweedFS（S3 协议端口）
curl -s -o /dev/null -w "%{http_code}\n" http://localhost:8333/
# 预期：非 000；未签名请求通常返回 403
```

### 1.3 创建业务数据库

> ⚠️ **踩坑警告**：服务启动时报 "database does not exist" 时执行此步。

```bash
docker exec -i ruoyu-postgres psql -U postgres <<'SQL'
CREATE DATABASE ruoyu_identity;
CREATE DATABASE ruoyu_study_student;
CREATE DATABASE ruoyu_study_mistake;
CREATE DATABASE ruoyu_study_homework;
CREATE DATABASE ruoyu_teacher;
CREATE DATABASE ruoyu_assistant;
SQL
```

> **经验**：第一次部署时数据库不会自动创建，必须在启动微服务前先建好。

---

## 2. 构建所有服务 Docker 镜像

> ⚠️ **硬性要求**：每次测试都必须重建所有镜像，不复用旧镜像。

### 2.1 推荐：用一键脚本（构建+启动+测试一条龙）

```bash
cd /mnt/data1/Ruoyu.Study
bash docs/deploy-test/scripts/rebuild-and-test.sh
```

脚本会自动完成：环境检查 → 停业务容器 → 调用 `00-all.build.sh` 重建镜像 → 调用各 `start.sh` 启动服务。部署完成后，按 [`tests/e2e/README.md`](../../tests/e2e/README.md) 单独运行生产同构 E2E。

### 2.2 手动构建（仅调试用）

```bash
cd /mnt/data1/Ruoyu.Study
sudo bash script/build-script/00-all.build.sh
```

**常见失败**：
- NuGet 还原失败 → 检查网络/DNS
- Dockerfile 缺少 Consul.Shared COPY → 不要回退已有修复（DocLibrary/Homework/Mistake 已含）
- 前端 npm install 失败 → 检查 Node 版本 ≥ 20.19

Identity 使用部署侧指定的、满足可编辑 bootstrap 契约的 SignaCore 镜像。部署脚本解析实际 image ID，不依赖同级旧仓库的 build/start 脚本；生产部署应固定版本或 digest。

---

## 3. 启动所有微服务容器

> 如果用了 2.1 的 `rebuild-and-test.sh`，本节已自动完成，可跳到 [第 4 节](#4-健康检查)。
> 本节仅手动执行参考。

### 3.1 启动 SignaCore（其他服务依赖）

```bash
export SIGNACORE_IMAGE=signacore:latest
export SIGNACORE_CONFIG_DIR=/srv/signacore/config
export SIGNACORE_DATA_DIR=/srv/signacore/data
# 管理员、CONSUL_TOKEN、四组 Portal App 与 DocLibrary App 凭据必须由部署 secret 注入；完整清单见 README。
bash docs/deploy-test/scripts/rebuild-and-test.sh
```

脚本先等待 `/health/live`，再等待 `/health/ready`。首次没有 bootstrap 文件时，SignaCore 保持 live、readiness 为 false，普通身份 API 返回 `503 bootstrap_configuration_required`；脚本以状态 2 停止并保留容器。打开 SignaCore 页面，使用容器日志中仅打印一次的 bootstrap code 创建 `signacore.bootstrap.json`，再完成 PublicBaseUrl、HTTP 显式开关、Audience 和初始管理员设置。配置目录以读写方式挂载，文件内只允许 `Database` 与内联 `MasterKey`，必须限制权限并与数据库一起备份。完成后重跑部署脚本。旧 Identity 容器只停止、不删除，直到迁移观察期结束。

### 3.2 启动其他微服务

```bash
# 这些服务使用 Consul 配置，需要先 export CONSUL_TOKEN
export CONSUL_TOKEN='<from-deployment-secret>'

bash src/services/ruoyu.student/start.sh &
bash src/services/ruoyu.homework/start.sh &
```

> Mistake 服务已按 ADR-0031 退役并转接外部仓库 Emenda（standalone 模式，接管 :5007 与既有 `ruoyu_study_mistake` 库）：部署入口是 `rebuild-and-test.sh` 的 3.2c 节（GHCR 镜像 + `EMENDA_*` 环境变量），不再有仓内 start 脚本。

> ✅ **N6 已修复**：`DatabaseInitializer.EnsureSchemaIntegrityAsync` 已新增 `TopologicalSortTables` 方法，按 FK 依赖关系对缺失表做拓扑排序后建表，被依赖的父表先创建。服务启动时会自动建表，无需手动干预。

### 3.3 启动 BFF 门户后端 API

```bash
bash src/teacher_portal/start-api.sh &
bash src/user_portal/start-api.sh &
bash src/assistant_portal/start-api.sh &
```

Ruoyu.Admin 已按 [ADR-0030](../adr/0030-portal-hosted-administration.md) 停用，测试环境不再部署它：`rebuild-and-test.sh` 不再启动 `ruoyu-admin`（若旧部署留有该容器，Phase 1 会将其删除），也不再创建 `ruoyu_admin` 数据库（既有库不删除，去留由运维决定）。管理功能改由各 Portal 的管理端提供（`/console/`、`/teacher/console/`、`/assistant/console/`），E2E 的管理员通道是 User Portal 管理端（见 `tests/e2e/README.md`）。

Lexarbor（原 Vocabulary，外部依赖，IKKT4R）同样不在本仓库构建：`rebuild-and-test.sh` 的 3.2b 节默认拉取 `ghcr.io/philfanzhou/lexarbor:latest` 并启动（`LEXARBOR_IMAGE` 可固定版本；容器名 `lexarbor`，5008 → 5008，数据目录 `data/lexarbor` owner-only 挂载）。镜像不可用或 `/health/ready` 失败只告警不阻断其他服务。其 `LEXARBOR` SignaCore 应用由 `register-apps.sh` 注册/校验（Confidential Code 客户端、PerApplication 受众、精确私网 HTTP 回调）；首次部署后经 SignaCore 托管登录其管理端导入词书，生产部署必须改用 HTTPS 回调——详见 [`README.md`](./README.md) 的「Lexarbor 部署」。

> ✅ **N2 已修复**（历史记录，Ruoyu.Admin 已停用）：原 `admin_portal/start.sh` 已将 `StudentGrpcService__Address` 改为 `StudentService__Url`。

> ✅ **N3 已修复**（历史记录，Ruoyu.Admin 已停用）：原 `Admin.WebApi/Program.cs` 的 switch 语句已补全 `OssAuditRecords` case，服务启动时会自动创建该表。

### 3.4 注册并校验 Portal 与 DocLibrary App

> ⚠️ **踩坑警告**：任一 Portal 或 DocLibrary 启动时若日志报
> `IdentityService:AppId and IdentityService:AppSecret must be configured`，需要先注册 app。

```bash
# 1. 使用首次应用设置创建的管理员登录 Identity admin（cookie 认证）
COOKIE_FILE=/tmp/admin-cookies.txt
curl -c "$COOKIE_FILE" -X POST http://localhost:5002/api/admin/session/login \
  -H "Content-Type: application/json" \
  -d '{"username":"admin","password":"<signacore-admin-password-from-secret-store>"}'

# 2. 注册 Teacher Portal app
TEACHER_RESP=$(curl -b "$COOKIE_FILE" -X POST http://localhost:5002/api/admin/apps \
  -H "Content-Type: application/json" \
  -d '{"appName":"Teacher Portal","callbackUrl":"http://192.168.100.20:5004/api/auth/callback","ttlSeconds":-1}')
TEACHER_APP_ID=$(echo "$TEACHER_RESP" | python3 -c "import sys,json;print(json.load(sys.stdin).get('appId',''))")
TEACHER_APP_SECRET=$(echo "$TEACHER_RESP" | python3 -c "import sys,json;print(json.load(sys.stdin).get('appSecret',''))")
echo "Teacher Portal: AppId=$TEACHER_APP_ID"

# 3. 重启 Teacher Portal 容器时加环境变量
docker stop ruoyu-teacher-api && docker rm ruoyu-teacher-api
# 参考 src/teacher_portal/start-api.sh，追加：
#   -e IdentityService__AppId="$TEACHER_APP_ID" \
#   -e IdentityService__AppSecret="$TEACHER_APP_SECRET" \
# Assistant Portal 同理（仓库示例 callbackUrl=http://192.168.100.20:5021/api/auth/callback）。
# DocLibrary 也使用独立 App，但 callbackUrl 为空且 SMS Disabled；自动脚本会在启动它之前注入凭据。
```

### 3.5 启动 BFF 门户前端

启动前确认 `src/user_portal/conf/nginx.conf` 已存在。其 `/oss/` location 是仓库内唯一的 SeaweedFS 公网代理；`proxy_pass` 应指向实际 SeaweedFS IP 和端口。

```bash
bash src/teacher_portal/start-web.sh &
bash src/user_portal/start-web.sh &
bash src/assistant_portal/start-web.sh &
```

---

## 4. 健康检查

### 4.1 宿主机直达端口

```bash
for port in 5002 8500 9200 8333 8001 8002 8003; do
  code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 http://localhost:$port/ 2>/dev/null || echo "000")
  echo "localhost:$port/ -> HTTP $code"
done
```

预期全部为 200（8333 返回 000 属正常，S3 协议响应）。

### 4.2 内部服务探测

```bash
TEST_HOST="${TEST_HOST:-192.168.55.10}"
for svc in "user-api:5003" "teacher-api:5004" "assistant-api:5021"; do
  name="${svc%%:*}"
  port="${svc##*:}"
  code=$(curl -s -o /dev/null -w "%{http_code}" --max-time 5 "http://$TEST_HOST:$port/" 2>/dev/null || echo "000")
  echo "$TEST_HOST:$port/ -> HTTP $code"
done

IDENTITY_URL="${IDENTITY_URL:-http://192.168.100.10:5002}"
curl -s -o /dev/null -w "${IDENTITY_URL%/}/health/live -> HTTP %{http_code}\n" \
  --max-time 5 "${IDENTITY_URL%/}/health/live"
curl -s -o /dev/null -w "${IDENTITY_URL%/}/health/ready -> HTTP %{http_code}\n" \
  --max-time 5 "${IDENTITY_URL%/}/health/ready"

STUDENT_URL="${STUDENT_URL:-http://192.168.100.10:5005}"
curl -s -o /dev/null -w "${STUDENT_URL%/}/health -> HTTP %{http_code}\n" \
  --max-time 5 "${STUDENT_URL%/}/health"

MISTAKE_URL="${MISTAKE_URL:-http://192.168.100.10:5007}"
curl -s -o /dev/null -w "${MISTAKE_URL%/}/ -> HTTP %{http_code}\n" \
  --max-time 5 "${MISTAKE_URL%/}/"

HOMEWORK_URL="${HOMEWORK_URL:-http://192.168.100.10:5009}"
curl -s -o /dev/null -w "${HOMEWORK_URL%/}/ -> HTTP %{http_code}\n" \
  --max-time 5 "${HOMEWORK_URL%/}/"

DOCLIBRARY_URL="${DOCLIBRARY_URL:-http://192.168.100.10:5012}"
curl -s -o /dev/null -w "${DOCLIBRARY_URL%/}/health -> HTTP %{http_code}\n" \
  --max-time 5 "${DOCLIBRARY_URL%/}/health"

STRUCTADOC_URL="${STRUCTADOC_URL:-http://192.168.100.10:8080}"
curl -s -o /dev/null -w "${STRUCTADOC_URL%/}/health/ready -> HTTP %{http_code}\n" \
  --max-time 5 "${STRUCTADOC_URL%/}/health/ready"
```

`192.168.100.10` 是仓库示例地址，执行前必须通过对应 URL 变量指定实际地址。预期全部为 200 或 401（部分服务需认证）。

### 4.3 Identity OIDC 发现端点

```bash
IDENTITY_URL="${IDENTITY_URL:-http://192.168.100.10:5002}"
curl -s "${IDENTITY_URL%/}/.well-known/openid-configuration" | head -c 300
```

应返回包含 `issuer`、`jwks_uri`、`token_endpoint` 的 JSON。

---

## 5. 联调测试

### 5.1 推荐：一键脚本（已包含此步）

如果用了 2.1 的 `rebuild-and-test.sh`，服务已完成重建和启动；配置 E2E 账号后运行 `bash tests/e2e/run.sh`，再跳到 [第 6 节](#6-关键概念与陷阱速查)。

### 5.2 手动执行测试

只跑测试（不重建镜像，适用于已部署环境）：

```bash
cd /mnt/data1/Ruoyu.Study
bash tests/e2e/run.sh
```

测试用例规格详见 [02-test-cases.md](./02-test-cases.md)。

脚本会依次执行 `tests/e2e/cases/` 下的四个业务 case：单图审核通过、审核退回、多图审核和 Admin 绑定学生。健康检查属于部署验证，不与业务 E2E 混合；执行结果和失败日志由 Agent 汇总。

---

## 6. 关键概念与陷阱速查

### 6.1 端口映射表（以 start.sh 为准）

**宿主机直达**（有 -p 映射）：

| 服务 | 宿主机端口 | 容器内端口 |
|------|-----------|-----------|
| User/Teacher/Assistant Web | 8001/8002/8003 | 80 |

**局域网独立宿主机端口**：Identity 5002、Student 5005、Emenda 5007（外部依赖，原 Mistake，ADR-0031）、Homework 5009、Lexarbor 5008（外部依赖）、DocLibrary 5012、StructaDoc 8080；通过对应 URL 变量指定实际地址。

**可能未发布到宿主机的服务**：

| 服务 | 容器内端口 |
|------|-----------|
| User API | 5003 |
| Teacher API | 5004 |
| Assistant API | 5021 |

### 6.2 Identity Token 端点 JSON 字段命名

> ⚠️ **重要**：Identity 使用 **camelCase**，不是 OAuth2 标准的 snake_case。

```json
// 正确（camelCase）
{"grantType":"password","username":"admin","password":"<signacore-admin-password-from-secret-store>"}
{"grantType":"sms","phone":"13800001111","code":"666666"}

// 错误（snake_case 会被拒绝，报 unsupported_grant_type）
{"grant_type":"password","username":"admin","password":"<signacore-admin-password-from-secret-store>"}
```

支持的 grantType：`password`, `sms`, `wechat_code`, `refresh_token`

### 6.3 curlimages/curl 容器技巧

.NET runtime 镜像不含 curl/wget。测试内部服务时用 `curlimages/curl` 临时容器：

```bash
STUDENT_URL="${STUDENT_URL:-http://192.168.100.10:5005}"
curl -s -o /dev/null -w "%{http_code}" "${STUDENT_URL%/}/health"
```

### 6.4 调用链不依赖 Consul Catalog

跨服务地址从 Consul KV 读取，不依赖 Catalog 查询。部分服务可能注册实例，但 Catalog 是否为空不能作为调用链健康与否的判断标准；应检查 live KV、目标 host 端口和调用方缓存配置。

### 6.5 已知非 bug（不用上报）

- Student 大文件去重（>50MB）可能有静默错误，测试文件保持 <50MB

---

## 7. 本次执行结果（2026-07-12）

### 7.1 测试汇总

| 用例 | 结果 | 说明 |
|------|------|------|
| T1 认证冒烟 | ✅ PASS | admin/学生/教师三种登录均返回 JWT |
| T2 前端门户 | ✅ PASS | 8001/8002/8003/10901 全部 HTTP 200 |
| T3 Admin→Identity | ✅ PASS（修复后） | 5 个 Admin API 端点全部 200 |
| T4 图片上传链路 | ⚠️ PARTIAL | 三端服务存活，端到端业务路径待补测 |
| T5 错题审核链路 | ⚠️ PARTIAL | Mistake 服务 200，完整流程待补测 |
| T6 DocLibrary | ✅ PASS | 服务 + OpenSearch 均 healthy |
| T7 Homework/QB/Vocab | ✅ PASS | 三服务均 HTTP 200 |

### 7.2 本次发现的问题（详见 [03-known-issues.md](./03-known-issues.md)）

| # | 问题 | 修复状态 |
|---|------|---------|
| N2 | Admin Portal start.sh 用错配置键名 | ✅ 已代码修复（`StudentGrpcService__Address`→`StudentService__Url`）；Ruoyu.Admin 已停用 |
| N3 | Admin Portal OssAuditRecords 表缺失 | ✅ 已代码修复（Program.cs 补全 switch case）；Ruoyu.Admin 已停用 |
| N4 | Docker Root Dir 不在 /mnt/data1 | 未修复（运维项） |
| N5 | Identity 需 AutoMigrate=true | ✅ 已代码修复（start.sh 默认 true） |
| N6 | Homework/DocLibrary 表未自动创建 | ✅ 已代码修复（DatabaseInitializer 拓扑排序） |

### 7.3 后续建议

- **所有代码层问题（N1/N2/N3/N5/N6）已修复**，本轮仅需重建镜像即可验证
- **补测**：T4 端到端图片上传、T5 错题审核全流程
- **运维**：Docker data-root 迁移到 /mnt/data1；启用 Loki/Grafana 监控
