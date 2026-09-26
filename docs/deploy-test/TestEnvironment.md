# 测试环境接入手册

> 本档为 AI 在远程 Debian 测试环境执行**部署 + 自动测试**的操作指南。
> 连接信息（IP / 账户 / 密码）由用户在对话中提供，不记录在本档。

> **DocLibrary 已迁出为外部仓库 [Doctheca](https://github.com/philfanzhou/Doctheca)（ADR-0012）**：下文容器树/构建顺序/测试目标中涉及 DocLibrary 的条目代表其迁出前状态，本仓库已不再构建或部署它；测试环境中它作为外部服务运行。详见 [README.md](./README.md) 顶部说明。

---

## 1. 登录与权限

| 项 | 说明 |
|----|------|
| 登录方式 | SSH（密钥或密码） |
| 操作用户 | 建议使用有 `docker` 组权限的用户，或可直接 `sudo` 的用户 |
| 工作目录 | 建议在用户主目录下 clone 仓库（例如 `~/Ruoyu-Test/Ruoyu.Study`） |

> ⚠️ 安全提示：凭据只通过对话临时传入，不写入任何文件、不提交到 repo。

---

## 2. 环境拓扑

### 服务部署视图

```
┌─────────────────────── Debian VM ───────────────────────┐
│  Docker 默认 bridge；服务通过 host 端口/Consul 通信          │
│                                                         │
│  基础设施                                                │
│  ├─ ruoyu-postgres      (postgres:15.17-alpine3.22)      │
│  ├─ ruoyu-seaweedfs     (seaweedfs:4.21, S3)              │
│  ├─ ruoyu-opensearch    (opensearch)                       │
│  ├─ ruoyu-consul        (consul)                           │
│  ├─ ruoyu-loki          (loki, 可选)                       │
│  └─ ruoyu-grafana       (grafana, 可选)                    │
│                                                         │
│  微服务 (gRPC)                                           │
│  ├─ signacore           (Identity API + bootstrap/admin SPA)│
│  ├─ ruoyu-student       (ruoyu.study.student)              │
│  ├─ ruoyu-mistake       (ruoyu.study.mistake)              │
│  ├─ ruoyu-homework      (ruoyu.study.homework)             │
│  └─ ruoyu-doclibrary    (ruoyu.doclibrary)                 │
│                                                         │
│  前端 / BFF 代理 (HTTP)                                   │
│  ├─ ruoyu-admin         (外部仓库 Ruoyu.Admin，见下方说明) │
│  ├─ teacher-portal      (Vue 3 SPA + API proxy)            │
│  └─ user-portal         (Vue 3 SPA + API proxy)            │
└─────────────────────────────────────────────────────────┘
```

### 基础设施默认凭据（测试环境，prod 需替换）

> 以下为仓库测试环境默认值。SeaweedFS 身份配置位于 `script/env-script/02-seaweedfs/s3.json`，其他组件以各自配置和启动脚本为准。

| 服务 | 默认用户名 | 默认密码 / Key | 访问方式 |
|------|-----------|---------------|---------|
| PostgreSQL | `postgres` | `postgres` | `localhost:5432` |
| SeaweedFS S3 | `seaweedfs_admin` | `seaweedfs_admin` | S3 端口（见脚本） |
| Consul | ACL 默认 dev 模式 | (无) | `localhost:8500` |

> 📌 注：若测试部署使用与脚本中相同的默认凭据，需在对话中确认后使用；如需自定义凭据，由用户在启动时传入环境变量覆盖。

---

## 3. 部署（启动）流程

### 3.1 复制仓库到测试机

```bash
# 方式 A：直接从 Git 仓库 clone
git clone <repo-url> Ruoyu.Study
cd Ruoyu.Study

# 方式 B：通过 rsync/scp 把本地仓库拷贝过去
rsync -avz --exclude=.git --exclude=bin --exclude=obj \
  /local/Ruoyu.Study/ user@<ip>:~/Ruoyu-Test/Ruoyu.Study/
```

### 3.2 启动基础设施（env-script）

启动顺序**严格按编号从小到大**（保证依赖关系）：

```bash
cd Ruoyu.Study/script/env-script

# 1. PostgreSQL（其他服务依赖）
./01-postgres/start.sh

# 2. SeaweedFS（S3 对象存储）
./02-seaweedfs/start.sh

# 3. OpenSearch（搜索）
./03-opensearch/start.sh

# 4-5. Loki + Grafana（日志/监控，可选）
./04-loki/start.sh
./05-grafana/start.sh

# 6. Consul（服务发现）
./06-consul/start.sh
```

### 3.3 构建所有服务镜像 + 启动容器

```bash
cd Ruoyu.Study/script/build-script

# 一键构建 Ruoyu.Study 仓库拥有的组件（按编号顺序；DocLibrary 已迁出为外部 Doctheca，ADR-0012，不再由本仓库构建）：
#     03-student → 04-mistake
#     → 05-homework
#     → 20/21-teacher-portal
#     → 30/31-user-portal → 40/41-assistant-portal
sudo bash 00-all.build.sh
```

> 查看构建脚本全览：`ls script/build-script/[0-9]*-*.build.sh`
> Admin Portal 已于 [ADR-0010](../adr/0010-extract-ruoyu-admin.md) 迁出为独立仓库 [Ruoyu.Admin](https://github.com/philfanzhou/Ruoyu.Admin)，本仓库不再构建它（原 `10-admin-portal.build.sh` 已删除）。镜像来自该仓库 CI 的 GHCR 官方发布（`ghcr.io/philfanzhou/ruoyu.admin`，`X.Y.Z-rc.N` 为测试版、`X.Y.Z` 为正式版并移动 `latest`），`docs/deploy-test/scripts/rebuild-and-test.sh` 默认拉取 `:latest` 并以容器名 `ruoyu-admin`（宿主端口 5020）启动；镜像不可用时降级为警告并跳过，此时 E2E 整套用例都会失败（所有 case 都依赖 Admin API 通道）。
> SignaCore 由独立仓库维护；Ruoyu 部署流程使用 `SIGNACORE_IMAGE` 指定满足可编辑 bootstrap 契约的镜像并解析实际 image ID。生产应固定版本或 digest；本地联调可先在 SignaCore 仓库构建 `signacore:latest`。

### 3.4 验证服务健康

```bash
# 查看所有运行中的容器
docker ps --format "table {{.Names}}\t{{.Status}}\t{{.Ports}}"

# 检查各服务健康
curl -s http://localhost:<port>/health

# 查看 Consul 服务注册情况
curl -s http://localhost:8500/v1/catalog/services
```

---

## 4. 日志与监控

| 工具 | 用途 | 进入方式 |
|------|------|---------|
| Docker logs | 单容器日志 | `docker logs -f <container>` |
| Loki | 聚合日志 | Grafana Explore → 数据源 Loki |
| Grafana | 可视化面板 | `http://<ip>:<grafana-port>` |

微服务日志关键词对照：

| 服务名 (容器) | 关键日志关键词 |
|--------------|---------------|
| signacore | TokenService, Authentication, JwtBearer |
| ruoyu-student | GrpcService, ImageUpload, Fingerprint |
| ruoyu-mistake | ReviewMistakeItem, MigrateImagesToMistake |
| ruoyu-homework | HomeworkDomainService, Validation |
| ruoyu-doclibrary | OssService, Mapster |

---

## 5. 回滚与重置

### 5.1 重启某服务（镜像不变）

```bash
docker restart <container-name>
# 示例：docker restart ruoyu-student
```

### 5.2 重新构建并启动某服务

```bash
# 先在 build-script 里停止并删除旧容器，再构建
cd script/build-script
bash <编号>-<name>.build.sh   # build 脚本会自动处理停止/删除旧实例
```

### 5.3 清理重建（慎用）

```bash
# 停止并删除所有 ruoyu-* 容器（不删数据 volume）
docker ps -a --filter "name=ruoyu-" --format "{{.Names}}" | xargs -r docker rm -f

# 重新执行 00-all.build.sh
```

### 5.4 销毁数据（测试环境重置）

```bash
# 删除 Postgres volume 数据（谨慎！所有业务数据清空）
sudo rm -rf script/env-script/01-postgres/data/*
# 重启 Postgres 后会自动从空库初始化
```

---

## 6. 常见问题排查

| 现象 | 可能原因 | 排查命令 |
|------|---------|---------|
| 容器启动失败 | 端口冲突、镜像构建失败 | `docker logs <container>` 查看启动错误 |
| gRPC 调用跨服务失败 | Consul 未同步、服务发现失败 | `curl localhost:8500/v1/catalog/services` |
| DB 连接失败 | 网络隔离、Postgres 未启动 | `docker exec -it ruoyu-postgres pg_isready` |
| OSS 上传失败 | SeaweedFS S3 端口未访问 | `curl localhost:<seaweedfs-s3-port>` |
| Identity JWT 校验失败 | 证书/密钥未挂载、时间不同步 | 查看 Identity 启动日志 |
| Migration 未执行 | 启动时 DB 连接超时 | 查看对应服务的 `dotnet` 启动日志 |

---

## 7. 网络端口速查

> 实际端口以各 `*.build.sh` 中 `-p` 参数为准，下表为常用默认值。

| 服务 | 默认端口 | 协议 |
|------|---------|------|
| PostgreSQL | 5432 | TCP |
| SeaweedFS S3 | 8333 | HTTP |
| SeaweedFS Master | 9333 | HTTP（仅 Docker 网络内部） |
| OpenSearch | 9200 / 9600 | HTTP |
| Consul | 8500 | HTTP |
| Loki | 3100 | HTTP |
| Grafana | 3000 | HTTP |
| gRPC 服务 | 逐服务定义 | gRPC HTTP/2 |
| 各 BFF 前端 | 逐服务定义 | HTTP |

---

## 附录：相关仓库内文档索引

| 文档 | 用途 |
|------|------|
| `PROJECT.md` | 仓库级项目事实索引（服务 / 入口文件 / 许可证） |
| `TEST-PLAN.md` | 自动测试验收契约（同目录） |
| `DEPLOY-AND-TEST.md` | 远程部署与联调测试执行指南（同目录） |
| `../env/consul.md` | Consul 接入细节 |
| [SignaCore Deployment](https://github.com/philfanzhou/SignaCore/blob/main/docs/development/Deployment.md) | Identity 部署与运维细节 |
| 各服务 `docs/modules/<模块>.md` | 模块内部业务逻辑描述 |
