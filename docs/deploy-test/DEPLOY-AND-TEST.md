# 远程部署与联调测试执行指南

> 本档供 AI Agent 在远程 Debian 测试机上执行**全栈部署 + 联调测试**时 follow。
> Agent 读取本档后，按章节顺序执行即可，无需用户在对话中补充业务信息。
> SSH 连接信息（IP / 用户 / 密码或密钥）由用户在对话中临时提供，**不写入本档、不提交 repo**。
>
> 📖 **配套实战手册**：本档是**入口指南**，详细的踩坑、修复脚本和可执行测试用例沉淀在
> 同目录下的其他文件：
> - [README.md](./README.md) — 本目录总入口索引
> - [01-runbook.md](./01-runbook.md) — 实战执行手册（步骤 + 踩坑警告）
> - [02-test-cases.md](./02-test-cases.md) — T1-T7 测试用例规格
> - [03-known-issues.md](./03-known-issues.md) — 已知问题清单（含修复状态）
> - [04-troubleshooting.md](./04-troubleshooting.md) — 故障排查指南
> - [TEST-PLAN.md](./TEST-PLAN.md) — 自动测试验收契约
> - [TestEnvironment.md](./TestEnvironment.md) — 测试环境接入手册
> - [scripts/](./scripts/) — 可执行 bash 脚本（`rebuild-and-test.sh` 等）
>
> **首次执行建议**：先通读本档 1-4 节建立认知，遇到问题时查阅同目录下对应章节。

---

## 0. 角色与目标

你是一名 DevOps/SRE Agent。任务：

1. SSH 连接到 Debian 虚拟机（代码已就位于 `/mnt/data1/Ruoyu.Study`）
2. 部署全部基础设施 + 7 个微服务 + 4 个 BFF 门户
3. 执行联调测试，验证服务间调用链路
4. 输出一份 Markdown 部署 + 测试报告

**行为约束（贯穿全程）**：

- 不修改 repo 内代码（任务是部署 + 测试，不是改 bug），发现问题写进报告
- 不执行 `git commit` / `git push`（仅 `git pull` 更新代码）
- SSH 凭据只用于连接，不写入任何文件、不提交 repo
- 所有数据（Docker volume、容器卷挂载、日志、构建产物）必须落在 `/mnt/data1`，禁止写系统盘
- 长字符串（如公钥）写入文件用 `nano` 编辑器，**不要**用 echo / heredoc / tee 拼命令行（详见 `TEST-PLAN.md` 0×00 节）
- 遇到阻塞（代码路径不对、Docker 数据目录不在 /mnt/data1、关键服务起不来）先停下问用户，不要在错误路径上反复重试

---

## 1. 环境前置认知

### 1.1 仓库位置与工作目录

- 代码根目录：`/mnt/data1/Ruoyu.Study`（下文简称 `$REPO`）
- 若实际路径不同，先 `ls /mnt/data1` 确认

### 1.2 容器与端口映射表（以各服务 start.sh 为准）

> ⚠️ **重要**：本表以各服务 `start.sh` / `start-api.sh` / `start-web.sh` 的实际 `-p` 参数为准。
> `PROJECT.md` 中的端口分配表部分已过时（Vocabulary 端口、Admin Portal 宿主机端口等），
> **以本档为准**。若发现 start.sh 与本档不符，以 start.sh 为最终事实源并回头修正本档。

**映射到宿主机的端口（从宿主机 localhost 可直达）**：

| 服务 | 容器名 | 宿主机端口 | 容器内端口 | 启动脚本 |
|------|--------|-----------|-----------|---------|
| Identity | ruoyu-identity | 5002 | 5002 | 独立仓库 `start.sh` |
| Admin Portal (API) | ruoyu-admin | 10901 | 5020 | `src/admin_portal/start.sh` |
| User Portal Web (前端) | ruoyu-user-web | 8001 | 80 | `src/user_portal/start-web.sh` |
| Teacher Portal Web (前端) | ruoyu-teacher-web | 8002 | 80 | `src/teacher_portal/start-web.sh` |
| Assistant Portal Web (前端) | ruoyu-assistant-web | 8003 | 80 | `src/assistant_portal/start-web.sh` |

**局域网独立宿主机服务**：

| 服务 | 容器名 | 对外端口 | 启动脚本 |
|------|--------|---------|---------|
| Homework | ruoyu-homework | 5009 | `src/services/ruoyu.homework/start.sh` |
| DocLibrary | ruoyu-doclibrary | 5012 | `src/services/ruoyu.doclibrary/start.sh` |

**内部端口（无 -p 映射，只能通过容器名在 ruoyu-net 网络内访问）**：

| 服务 | 容器名 | 容器内端口 | 协议 | 启动脚本 |
|------|--------|-----------|------|---------|
| Student | ruoyu-student | 5005 | HTTP（gRPC 已下线） | `src/services/ruoyu.student/start.sh` |
| Mistake | ruoyu-mistake | 5007 | HTTP（gRPC :5006 已下线） | `src/services/ruoyu.mistake/start.sh` |
| QuestionBank | ruoyu-questionbank | 5007 | HTTP | `src/services/ruoyu.questionBank/start.sh` |
| Vocabulary | ruoyu-vocabulary | 5008 | HTTP | `src/services/ruoyu.vocabulary/start.sh` |
| User Portal API | ruoyu-user-api | 5003 | HTTP | `src/user_portal/start-api.sh` |
| Teacher Portal API | ruoyu-teacher-api | 5004 | HTTP | `src/teacher_portal/start-api.sh` |
| Assistant Portal API | ruoyu-assistant-api | 5021 | HTTP | `src/assistant_portal/start-api.sh` |

**基础设施**（均有 -p 映射，宿主机可达）：

| 组件 | 容器名 | 宿主机端口 | 启动脚本 |
|------|--------|-----------|---------|
| PostgreSQL 15 | ruoyu-postgres | 5432 | `script/env-script/01-postgres/start.sh` |
| SeaweedFS (S3) | ruoyu-seaweedfs | 8333 | `script/env-script/02-seaweedfs/start.sh` |
| OpenSearch | ruoyu-opensearch | 9200 | `script/env-script/03-opensearch/start.sh` |
| Loki（可选） | ruoyu-loki | 3100 | `script/env-script/04-loki/start.sh` |
| Grafana（可选） | ruoyu-grafana | 3000 | `script/env-script/05-grafana/start.sh` |
| Consul | ruoyu-consul | 8500 | `script/env-script/06-consul/start.sh` |

DocLibrary 和 Homework 部署在局域网独立宿主机。仓库示例地址分别为 `http://192.168.100.10:5012` 和 `http://192.168.100.10:5009`；执行检查时通过 `DOCLIBRARY_URL`、`HOMEWORK_URL` 覆盖为实际地址。

其余同机容器通过 `ruoyu-net` Docker 桥接网络互通，用容器名解析（如 `http://ruoyu-student:5005`）。

### 1.3 数据库对应表

| 数据库名 | 类型 | 所属服务 | 备注 |
|---------|------|---------|------|
| ruoyu_identity | PostgreSQL | Identity | |
| ruoyu_study_student | PostgreSQL | Student | |
| ruoyu_study_mistake | PostgreSQL | Mistake | |
| ruoyu_study_homework | PostgreSQL | Homework | |
| ruoyu_study_questionbank | PostgreSQL | QuestionBank | |
| ruoyu_study_vocabulary | PostgreSQL | Vocabulary | ⚠️ 实际用 PostgreSQL（与 PROJECT.md 描述不符，以实际为准） |
| ruoyu_study_doclibrary | PostgreSQL | DocLibrary | |
| ruoyu_teacher | PostgreSQL | Teacher Portal | |
| ruoyu_assistant | PostgreSQL | Assistant Portal | |
| ruoyu_admin | PostgreSQL | Admin Portal | |

### 1.4 关键概念与已知陷阱（必读）

1. **构建脚本 vs 启动脚本（最重要的区分）**：
   - `script/build-script/NN-xxx.build.sh` —— **只构建 Docker 镜像，不启动容器**
   - `<服务目录>/start.sh`（或 `start-api.sh` + `start-web.sh`）—— **启动容器**
   - 部署流程必须先 build 后 start，二者不能混淆

2. **Consul 配置**：`script/env-script/06-consul/start.sh` 使用 `cas=0`，只初始化不存在的 KV，不覆盖已经人工维护的条目。已有环境从旧 OSS 字段迁移时必须手动更新 `config/ruoyu/shared.json`

3. **Consul.Shared 依赖**：DocLibrary / Homework / Mistake 三个服务的 Dockerfile 已包含对 `Ruoyu.Study.Consul.Shared` 的 COPY 语句，不要回退

4. **Identity 服务**：纯 HTTP 服务（gRPC 已移除），`start.sh` 用环境变量注入 admin 账户（`admin` / `Qwer1234`）和 SMS 旁路码（`666666`）

5. **Student / Mistake / Homework 已迁移为纯 HTTP**：
   - Student 原 gRPC :5005 → HTTP :5005（端口不变，协议变）
   - Mistake 原 gRPC :5006 → HTTP :5007（端口变了）
   - Homework 原 gRPC :5008 → HTTP :5009（端口变了）

6. **⚠️ 已知配置不一致（部署后可能导致 BFF 调用下游失败，写进报告但不改代码）**：
   - `src/teacher_portal/start-api.sh` 仍引用 `MISTAKE_GRPC_ADDR="ruoyu-mistake:5006"`，但 Mistake 已迁移到 HTTP :5007
   - `src/user_portal/start-api.sh` 同样引用 `MISTAKE_GRPC_ADDR="ruoyu-mistake:5006"`
   - `src/assistant_portal/start-api.sh` 引用 `MISTAKE_GRPC_ADDR="ruoyu-mistake:5006"` 和 `STUDENT_GRPC_ADDR="ruoyu-student:5005"`
   - 这些 BFF 门户可能需要代码层适配才能调用已迁移的下游服务，**遇到调用失败时优先排查此点**

7. **Mistake 与 QuestionBank 端口冲突**：两者容器内都监听 5007。mistake 通过 `-p ${Port}:5007` 映射到 host 端口（默认 5007），QuestionBank 无 `-p` 映射，容器间通过容器名访问不冲突（`ruoyu-mistake:5007` vs `ruoyu-questionbank:5007`）。

8. **Mistake start.sh 端口配置**：`src/services/ruoyu.mistake/start.sh` 已于 2026-07-18 移除 `Endpoints__Grpc` 和 `Endpoints__Http` 环境变量。HTTP 监听端口固定为 5007（`Program.cs` 硬编码），host 端口映射通过 `Port` 变量控制（`-p ${Port}:5007`）。

9. **已知限制（不作为 bug 上报）**：
   - Vocabulary 的 `GetWordsAsync` 未实现，返回空列表
   - Student 大文件去重（>50MB）可能有静默错误，测试文件保持 <50MB

---

## 2. 部署执行步骤

### 阶段 0：环境前置检查

```bash
# 确认代码位置
ls /mnt/data1/Ruoyu.Study/PROJECT.md

# 更新代码到最新
cd /mnt/data1/Ruoyu.Study && git pull

# 确认 Docker 可用
docker --version && docker info | head -5

# 确认磁盘空间（/mnt/data1 至少 50G 可用）
df -h /mnt/data1

# 确认 Docker 数据目录在 /mnt/data1（若不在，停下来问用户是否迁移）
docker info | grep "Docker Root Dir"
```

### 阶段 1：启动基础设施（严格按编号顺序）

```bash
cd /mnt/data1/Ruoyu.Study/script/env-script

./01-postgres/start.sh       # PostgreSQL，其他服务依赖，必须先起
./02-seaweedfs/start.sh      # SeaweedFS S3 对象存储
./03-opensearch/start.sh     # OpenSearch 搜索
./04-loki/start.sh           # 日志聚合（可选，失败不阻塞）
./05-grafana/start.sh        # 监控可视化（可选，失败不阻塞）
./06-consul/start.sh         # Consul 服务发现 + KV 配置，微服务依赖
```

**注意事项**：

- 每个脚本执行后，用 `docker ps --filter "name=ruoyu-"` 确认容器进入 running 状态
- 若脚本卡住（部分脚本末尾有 `docker logs -f` 跟随日志），Ctrl+C 退出跟随即可，容器仍在后台运行

**验证 Consul**：

```bash
curl -s http://localhost:8500/v1/kv/config/ruoyu?recurse=true | head -c 500
curl -s http://localhost:8500/v1/catalog/services
```

**验证 PostgreSQL**：

```bash
docker exec -it ruoyu-postgres pg_isready
# 默认凭据：postgres/postgres
```

**创建业务数据库**（若服务启动时报数据库不存在）：

```bash
docker exec -it ruoyu-postgres psql -U postgres -c "
CREATE DATABASE ruoyu_identity;
CREATE DATABASE ruoyu_study_student;
CREATE DATABASE ruoyu_study_mistake;
CREATE DATABASE ruoyu_study_homework;
CREATE DATABASE ruoyu_study_questionbank;
CREATE DATABASE ruoyu_study_vocabulary;
CREATE DATABASE ruoyu_study_doclibrary;
CREATE DATABASE ruoyu_teacher;
CREATE DATABASE ruoyu_assistant;
CREATE DATABASE ruoyu_admin;
"
```

### 阶段 2：构建所有服务 Docker 镜像

```bash
cd /mnt/data1/Ruoyu.Study
sudo bash script/build-script/00-all.build.sh
```

该脚本按编号顺序执行所有 `NN-*.build.sh`，遇到第一个失败立即停止。

**常见失败原因**：

- NuGet 还原失败 → 检查网络 / DNS
- Dockerfile 缺少 Consul.Shared COPY → 不要回退已有修复
- 前端 npm install 失败 → 检查 Node 版本 ≥ 20.19

Identity 需从独立仓库构建：`sudo bash "$IDENTITY_REPO_DIR/build.sh"`。

### 阶段 3：启动所有微服务容器

**重要**：每个服务的 `start.sh` 在**服务自己目录下**，不在 build-script 里。按依赖顺序启动：

```bash
cd /mnt/data1/Ruoyu.Study
export IDENTITY_REPO_DIR=/mnt/data1/QuantumZhou.Identity

# 1. Identity（其他服务认证依赖它）
bash "$IDENTITY_REPO_DIR/start.sh" &

# 2. 各微服务（可并行启动，但建议依次确认）
bash src/services/ruoyu.student/start.sh &
bash src/services/ruoyu.mistake/start.sh &
bash src/services/ruoyu.homework/start.sh &
bash src/services/ruoyu.questionBank/start.sh &
bash src/services/ruoyu.vocabulary/start.sh &
bash src/services/ruoyu.doclibrary/start.sh &

# 3. BFF 门户后端 API
bash src/admin_portal/start.sh &
bash src/teacher_portal/start-api.sh &
bash src/user_portal/start-api.sh &
bash src/assistant_portal/start-api.sh &

# 4. BFF 门户前端
# 启动 User Web 前先准备 src/user_portal/conf/nginx.conf；其中 /oss/ 的
# proxy_pass 指向 SeaweedFS 实际 IP:端口，并保留 proxy_set_header Host $host。
bash src/teacher_portal/start-web.sh &
bash src/user_portal/start-web.sh &
bash src/assistant_portal/start-web.sh &
```

**注意**：

- 有些 `start.sh` 末尾有 `docker logs -f`，会阻塞当前 shell。用 `&` 后台运行，或 Ctrl+C 退出日志跟随（容器继续在后台运行）
- Admin Portal 的 `start.sh` 已包含 API（端口 10901→5020），无独立 start-web.sh

### 阶段 4：健康检查与服务发现验证

**宿主机直达端口的健康检查**：

```bash
# 这些端口有 -p 映射，从宿主机可直接 curl
for port in 5002 8500 9200 8333 10901 8001 8002 8003; do
  echo -n "Host port $port: "
  curl -s -o /dev/null -w "%{http_code}\n" --max-time 5 http://localhost:$port/ 2>/dev/null || echo "unreachable"
done

# Identity JWKS 端点（BFF 认证依赖）
curl -s http://localhost:5002/.well-known/openid-configuration | head -c 300
```

**内部服务的健康检查（同机服务通过 Docker 网络，Homework 和 DocLibrary 通过局域网地址访问）**：

```bash
# 方法 1：docker exec 进入容器内 curl
for svc in ruoyu-student:5005 ruoyu-mistake:5007 \
           ruoyu-questionbank:5007 ruoyu-vocabulary:5008 \
           ruoyu-user-api:5003 ruoyu-teacher-api:5004 ruoyu-assistant-api:5021; do
  name="${svc%%:*}"
  port="${svc##*:}"
  echo -n "$name:$port: "
  docker exec "$name" curl -s -o /dev/null -w "%{http_code}\n" --max-time 5 "http://localhost:$port/health" 2>/dev/null || echo "unreachable"
done

# Homework 已部署到独立宿主机；仓库地址仅为示例，执行时覆盖 HOMEWORK_URL
HOMEWORK_URL="${HOMEWORK_URL:-http://192.168.100.10:5009}"
curl -fsS "${HOMEWORK_URL%/}/"

DOCLIBRARY_URL="${DOCLIBRARY_URL:-http://192.168.100.10:5012}"
curl -fsS "${DOCLIBRARY_URL%/}/health"

# 方法 2：从 ruoyu-net 网络内的容器访问其他容器
docker run --rm --network ruoyu-net curlimages/curl \
  curl -s -o /dev/null -w "%{http_code}" http://ruoyu-student:5005/health
```

**Consul 共享配置检查**：

```bash
# 当前应用读取 Consul KV，不依赖 Catalog 注册；检查 Homework 和 DocLibrary 实际地址
curl -s -H "X-Consul-Token: ${CONSUL_HTTP_TOKEN}" \
  "http://localhost:8500/v1/kv/config/ruoyu/service-endpoints.json?raw" \
  | python3 -m json.tool

# 查看所有容器状态
docker ps --format "table {{.Names}}\t{{.Status}}\t{{.Ports}}" | grep -E "ruoyu|portal"
```

**常见启动问题排查**：

| 现象 | 可能原因 | 排查命令 |
|------|---------|---------|
| 容器启动失败 | 端口冲突、镜像构建失败 | `docker logs <container>` |
| 服务间调用失败 | BFF start.sh 仍引用旧 gRPC 地址（见 1.4 节第 6 点） | 查看对应 BFF 日志 |
| DB 连接失败 | Postgres 未起 / 数据库未创建 / 密码不对 | `docker exec -it ruoyu-postgres pg_isready` |
| 数据库不存在 | 业务库未创建 | 见阶段 1 的 CREATE DATABASE 命令 |
| OSS 上传失败 | SeaweedFS S3 端口未访问 | `curl localhost:8333` |
| Identity JWT 校验失败 | 证书未挂载、时间不同步 | 查看 Identity 启动日志 |
| Migration 未执行 | 启动时 DB 连接超时 | 查看对应服务的 dotnet 启动日志 |
| 容器内 curl 不存在 | 镜像未含 curl | 用方法 2（临时 curl 容器）或 `docker exec <name> wget -qO- ...` |

---

## 3. 联调测试计划

### 3.1 测试账号

| 角色 | 登录方式 | 标识 | 凭证 |
|------|---------|------|------|
| 管理员 | 用户名密码 | `admin` | `Qwer1234`（Identity bootstrap）|
| 学生 | 手机验证码 | `13800001111` | 旁路码 `666666` |
| 教师 | 手机验证码 | `13800002222` | 旁路码 `666666` |

### 3.2 测试用例集

**用例 T1：Identity 认证冒烟（宿主机直达 :5002）**

```bash
# 管理员登录
curl -s -X POST http://localhost:5002/api/auth/login \
  -H "Content-Type: application/json" \
  -d '{"username":"admin","password":"Qwer1234"}' | python3 -m json.tool
# 预期：返回 accessToken（JWT）
```

**用例 T2：前端门户可达性（宿主机直达 Web 端口）**

```bash
# User Portal Web
curl -s -o /dev/null -w "%{http_code}" http://localhost:8001/
# Teacher Portal Web
curl -s -o /dev/null -w "%{http_code}" http://localhost:8002/
# Assistant Portal Web
curl -s -o /dev/null -w "%{http_code}" http://localhost:8003/
# Admin Portal API
curl -s -o /dev/null -w "%{http_code}" http://localhost:10901/
```

**用例 T3：Admin Portal 代理 Identity**

```bash
# 通过 Admin Portal API（宿主机 :10901）代理访问 Identity（验证 BFF → Identity 链路）
# 具体路径见 src/admin_portal/docs/api.md
curl -s http://localhost:10901/api/auth/...
```

**用例 T4：Student 图片上传链路（User Portal → Student → SeaweedFS）**

```bash
# 1. 学生登录获取 token（Identity 宿主机 :5002）
TOKEN=$(curl -s -X POST http://localhost:5002/api/auth/sms-login \
  -H "Content-Type: application/json" \
  -d '{"phone":"13800001111","code":"666666"}' \
  | python3 -c "import sys,json;print(json.load(sys.stdin).get('accessToken',''))")

echo "Token: ${TOKEN:0:30}..."

# 2. User Portal API 是内部端口 5003，从宿主机不可直达
#    两种方式访问：
#    a) 通过 User Portal Web 的 nginx 代理（宿主机 :8001）
#    b) docker exec 进入 ruoyu-user-api 容器内 curl
#    具体 endpoint 见 src/user_portal/docs/api.md
#    和 tests/integration/e2e/lib/test_helpers.py 的 upload_image() 函数

# ⚠️ 注意：若 User Portal 调用 Mistake 失败，检查 1.4 节第 6 点的 gRPC 地址不一致问题
```

**用例 T5：错题审核全链路（Admin → Mistake → Student → 教师 Portal 审核）**

这是核心联调场景，参考 `tests/integration/docs/e2e/01-manual-assignment.md`：

1. 学生上传图片 → User Portal → Student 服务
2. Admin Portal 分配错题 → Mistake 服务
3. Teacher Portal 审核错题 → Mistake 服务
4. 审核通过触发图片迁移 `uploads/` → `mistakes/`（Mistake → SeaweedFS）

⚠️ 此链路涉及多个 BFF 调用下游服务，若失败优先排查 1.4 节第 6 点的 gRPC/HTTP 地址不一致问题。

**用例 T6：DocLibrary 文档上传 + 搜索（局域网独立宿主机）**

```bash
# 仓库地址仅为示例，执行时覆盖 DOCLIBRARY_URL
DOCLIBRARY_URL="${DOCLIBRARY_URL:-http://192.168.100.10:5012}"
# 上传文档 → 触发解析 → 写入 OpenSearch 索引 → 精确搜索
# 见 src/services/ruoyu.doclibrary/docs/overview/KeyFlows.md
curl -s "${DOCLIBRARY_URL%/}/..."
```

**用例 T7：Homework / QuestionBank / Vocabulary 冒烟（内部服务，需 docker exec）**

```bash
# Homework（内部 :5009）
docker exec ruoyu-homework curl -s http://localhost:5009/

# QuestionBank（内部 :5007）
docker exec ruoyu-questionbank curl -s http://localhost:5007/

# Vocabulary（内部 :5008）
docker exec ruoyu-vocabulary curl -s http://localhost:5008/
```

### 3.3 可选：跑仓库自带的 E2E 测试脚本

若手动用例受限，可跑仓库自带 E2E（注意：这套测试用 PostgreSQL 测试数据库 + MockS3 / MockIdentity，与真实部署环境不同，**仅作补充**）：

```bash
cd /mnt/data1/Ruoyu.Study
./tests/integration/scripts/run-e2e.sh --no-build
```

---

## 4. 报告要求

测试结束后，输出一份 Markdown 报告，包含：

1. **环境信息**：VM IP（脱敏）、Docker 版本、磁盘使用情况、Docker Root Dir
2. **部署结果表**：每个容器名称 / 状态 / 宿主机端口 / 容器内端口 / 启动耗时
3. **健康检查汇总**：宿主机直达端口探测结果 + 内部服务探测结果
4. **Consul 服务注册清单**：哪些服务注册成功
5. **联调测试结果**：每个用例 T1-T7 的通过/失败 + 关键日志摘要
6. **已知问题**：区分「本档已知陷阱（1.4 节）」和「新发现问题」
7. **下一步建议**：哪些服务需要修复、哪些需要补测

> 🛠️ **自动化**：执行 [`scripts/run-all-tests.sh`](./scripts/run-all-tests.sh)
> 会自动完成 T1-T7 测试并生成报告到 `/mnt/data1/deployment-report.md`，覆盖上述 1/2/3/5 项。
> Consul 清单、已知问题归类仍需人工补充。

---

## 5. 回滚与重置

### 5.1 重启某服务（镜像不变）

```bash
docker restart <container-name>
# 示例：docker restart ruoyu-student
```

### 5.2 重新构建并启动某服务

```bash
cd /mnt/data1/Ruoyu.Study
bash script/build-script/<编号>-<name>.build.sh   # build 脚本会自动停止/删除旧容器
# 然后到服务目录执行 start.sh
bash src/services/<name>/start.sh
```

### 5.3 清理重建（慎用）

```bash
# 停止并删除所有 ruoyu-* 容器（不删数据 volume）
docker ps -a --filter "name=ruoyu-" --format "{{.Names}}" | xargs -r docker rm -f

# 重新执行 00-all.build.sh + 各 start.sh
```

### 5.4 销毁数据（测试环境重置）

```bash
# 删除 Postgres volume 数据（谨慎！所有业务数据清空）
sudo rm -rf /mnt/data1/Ruoyu.Study/script/env-script/01-postgres/data/*
# 重启 Postgres 后会自动从空库初始化
```

---

## 6. 附录：相关文档索引

| 文档 | 用途 |
|------|------|
| `PROJECT.md` | 仓库级项目事实索引（服务清单、技术栈、端口分配，部分端口已过时，以本档 1.2 节为准） |
| `TEST-PLAN.md` | 自动测试验收契约（含 SSH 接入实战经验，同目录） |
| `TestEnvironment.md` | 测试环境接入手册（同目录） |
| `README.md` | 本目录总入口索引（同目录） |
| `01-runbook.md` / `02-test-cases.md` / `03-known-issues.md` / `04-troubleshooting.md` | 实战配套手册（同目录） |
| `prompt-run-deploy-test.md` | 启动测试的 Agent prompt（同目录，可直接 copy 给 Agent） |
| `../env/consul.md` | Consul 接入细节 |
| [QuantumZhou.Identity Deployment](https://github.com/philfanzhou/QuantumZhou.Identity/blob/main/docs/development/Deployment.md) | Identity 部署与运维细节 |
| 各服务 `docs/modules/<模块>.md` | 模块内部业务逻辑描述 |
| `../../tests/integration/docs/README.md` | 集成测试指南 |

---

**维护约定**：

- 本档描述**部署流程 + 联调测试用例**，结构变化时必须同步更新
- 服务端口 / 启动脚本路径变化时，同步更新本档（以 start.sh 为最终事实源）
- 新增服务时，在本档 1.2 节追加表格行
- 发现 PROJECT.md 与实际 start.sh 不一致时，以 start.sh 为准并回头修正本档
