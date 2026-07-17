# Jenkins CI/CD 搭建指南

> 适用范围：在新测试机器上一键拉起 Jenkins，配置自动构建 + 冒烟测试。
>
> 相关文件：`script/env-script/07-jenkins/`（Dockerfile / start.sh / plugins.txt / jenkins.yaml）、根 `Jenkinsfile`、各服务 `Jenkinsfile*`。

---

## 1. 前置条件

新机器在执行 `start.sh` 前必须满足以下条件：

| 项 | 要求 | 验证命令 |
|----|------|---------|
| 操作系统 | Debian 13 (trixie) / Ubuntu 24.04 或同等 glibc 版本 | `cat /etc/os-release` |
| Docker | 24+，宿主 daemon 可用 | `docker info --format '{{.ServerVersion}}'` |
| docker compose | v2+（可选，仅编排场景） | `docker compose version` |
| 宿主 docker group | 存在（供 jenkins 容器访问 socket） | `getent group docker` |
| .NET SDK（宿主） | 8.0（可选，单服务 pipeline 在宿主跑 UT 时需要） | `dotnet --version` |
| 仓库克隆位置 | 任意路径，由 `REPO_PATH` 环境变量指定 | `ls -la $REPO_PATH` |
| Docker 网络 | `ruoyu-net`（不存在时 start.sh 自动创建） | `docker network inspect ruoyu-net` |

**路径参数化说明**：
- 容器内仓库挂载点固定为 `/srv/repo`（只读），由 `start.sh` 通过 `-v "${REPO_PATH}":/srv/repo:ro` 实现。
- 所有 Jenkinsfile 通过 `REPO_DIR` 环境变量引用仓库根，默认值 `/srv/repo`（容器内视角），与挂载点一致。
- 宿主路径（如 `/mnt/data1/Ruoyu.Study`）不再硬编码到任何 Jenkinsfile，仅作为 `start.sh` 的 `REPO_PATH` 默认值。

---

## 2. 一键启动 Jenkins

```bash
# 1. 复制部署目录到代码库外（JENKINS_HOME 会增长到数 GB，不能放在 git 树内）
cp -r script/env-script/07-jenkins /mnt/data1/env/
cd /mnt/data1/env/07-jenkins

# 2. 指定仓库路径（可选，默认 /mnt/data1/Ruoyu.Study）
export REPO_PATH=/mnt/data1/Ruoyu.Study

# 3. 启动（首次会自动构建 ruoyu-jenkins:custom 镜像）
bash start.sh
```

启动成功后：
- Web UI：`http://<host>:8080/`
- JNLP agents：`<host>:50000`
- 仓库只读挂载：`${REPO_PATH}` → `/srv/repo`
- Docker socket 挂载：`/var/run/docker.sock`（jenkins 用户通过 `--group-add <host docker gid>` 访问）
- JCasC 配置：`jenkins.yaml` 挂载至 `/var/jenkins_home/casc_configs/jenkins.yaml`，环境变量 `CASC_JENKINS_CONFIG=/var/jenkins_home/casc_configs` 启用自动加载

---

## 3. 首次初始化流程

### 3.1 获取初始管理员密码

```bash
docker exec ruoyu-jenkins cat /var/jenkins_home/secrets/initialAdminPassword
```

### 3.2 Setup Wizard

1. 浏览器打开 `http://<host>:8080/`
2. 粘贴 initialAdminPassword
3. **选择"安装推荐插件"**——但 pipeline 相关插件已预装在自定义镜像中（见 `plugins.txt`），推荐插件主要是 UI 类
4. 创建首个 admin 用户（建议 `admin`，密码自设）
5. 完成 Setup Wizard

### 3.3 插件校验

Setup Wizard 完成后，进入 `Manage Jenkins > Plugins > Installed`，确认以下插件存在：

| 插件 | 用途 | 来源 |
|------|------|------|
| `workflow-aggregator` | Pipeline 引擎 | Dockerfile 预装 |
| `git` | Git SCM | Dockerfile 预装 |
| `configuration-as-code` | JCasC 自动配置 | Dockerfile 预装 |
| `pipeline-utility-steps` | 通用步骤辅助 | Dockerfile 预装 |

如果缺失，手动在 `Available plugins` 中安装并重启。

### 3.4 JCasC 自动加载验证

JCasC 会在 Jenkins 启动时自动加载 `/var/jenkins_home/casc_configs/jenkins.yaml`。验证：

```bash
docker logs ruoyu-jenkins 2>&1 | grep -i "casc\|configuration-as-code"
```

应看到类似 `Setting up configuration as code ... OK` 或 `JCasC: applied configuration from /var/jenkins_home/casc_configs/jenkins.yaml`。

加载成功后，`Jenkins 首页` 应自动出现 4 个 Pipeline Job（见 §4）。

---

## 4. 凭据（Credentials）创建清单

进入 `Manage Jenkins > Credentials > System > Global credentials`，添加以下凭据：

| Credentials ID | 类型 | 用途 | 取值来源 |
|----------------|------|------|---------|
| `identity-test-app-id` | Secret text | Identity 测试 AppId（CI 联调用） | 与 Identity `start.sh` 中 `TEACHER_PORTAL_APP_ID` 一致 |
| `identity-test-app-secret` | Secret text | Identity 测试 AppSecret | 与 Identity `start.sh` 中 `TEACHER_PORTAL_APP_SECRET` 一致 |
| `admin-api-key` | Secret text | 助教门户 `X-Admin-Key` 头校验的 CI 管理密钥 | 自定义（如 `ci-admin-key-2026`），需与 `start-api.sh` 中 `ADMIN_API_KEY` 一致 |
| `consul-acl-token` | Secret text | mistake 服务读取 Consul KV 的 ACL token | 从 `script/env-script/06-consul/config/server.json` 的 `acl.tokens.initial_management` 提取 |
| `ruoyu-repo`（可选） | Username with password | 私有 Git 仓库访问 | 仅仓库为私有时需要 |

> **重要**：`jenkins.yaml` 通过 `${credentialsId}` 引用凭据，**不在配置文件中硬编码任何密钥**。

---

## 5. Job 创建方式（JCasC 自动）

`jenkins.yaml` 定义了 4 个 Pipeline Job，JCasC 加载后自动创建：

| Job 名称 | Jenkinsfile 路径（仓库内） | 触发器 | 用途 |
|----------|---------------------------|--------|------|
| `ruoyu-all-pipeline` | `Jenkinsfile`（根） | pollSCM `H/5 * * * *` | 全量构建 + 集成测试 |
| `admin-portal-pipeline` | `src/admin_portal/Jenkinsfile` | pollSCM `H/5 * * * *` | Admin Portal 单服务 |
| `assistant-portal-api-pipeline` | `src/assistant_portal/Jenkinsfile-api` | pollSCM `H/5 * * * *` | Assistant Portal API |
| `assistant-portal-web-pipeline` | `src/assistant_portal/Jenkinsfile-web` | pollSCM `H/5 * * * *` | Assistant Portal Web |

每个 Job 的 `definition` 为 `cps`（Pipeline script from SCM），`scm` 指向仓库 `${REPO_PATH}`，`scriptPath` 指向上表路径。

> 手动创建 Job 的方式已废弃——JCasC 是唯一来源，避免配置漂移。

### 已存在的其他单服务 pipeline

mistake / teacher-portal-api / teacher-portal-web 等 pipeline 当前**未纳入 JCasC**（已手动创建并验证通过）。后续可按需扩展 `jenkins.yaml`，但需先在文档中登记。

---

## 6. 触发机制

### 6.1 兜底：pollSCM

所有 Job 默认配置 `pollSCM('H/5 * * * *')`——每 5 分钟轮询一次 SCM。这是开箱即用的兜底机制，不需要额外配置。

### 6.2 推荐：Webhook

如果 Git 托管平台支持 webhook，优先配置 webhook 实现推送即触发：

**GitHub 示例**：
- Payload URL：`http://<host>:8080/github-webhook/`
- Content type：`application/json`
- Events：`Push` 事件

**Gitee 示例**：
- URL：`http://<host>:8080/gitee-project/<job-name>`
- 密码：在 Job 配置中设置 Gitee webhook token
- 触发事件：Push

启用 webhook 后，可在 `jenkins.yaml` 中移除 `triggers` 块以避免重复触发（webhook 即时 + pollSCM 兜底可并存，但会叠加触发频率）。

---

## 7. 冒烟测试判定标准与失败排查

### 7.1 判定标准

| Pipeline 类型 | 判定标准 | 失败行为 |
|--------------|---------|---------|
| 根 `ruoyu-all-pipeline` | `run-all-tests.sh` 退出码 0 | 归档 `reports/test-output-*.log` |
| 单服务 API pipeline | `/health` 端点 HTTP 200（30 次重试，每次 1s） | 标记 build FAILURE |
| 单服务 Web pipeline | `/` 根路径 HTTP 200 | 标记 build FAILURE |
| assistant-portal-api | 深度2：JWKS + SMS 登录 + JWT 受保护接口 200 | 详见 `tests/integration/docs/ci-smoke-test.md` |

### 7.2 常见失败排查

| 症状 | 可能原因 | 排查步骤 |
|------|---------|---------|
| `docker info` 失败 | docker socket 未挂载或 group 不对 | `docker exec ruoyu-jenkins docker info`；检查 start.sh 中 `--group-add` |
| `dotnet --version` 找不到 | 镜像未安装 .NET SDK 或镜像未重建 | `FORCE_REBUILD=1 bash start.sh` 重建镜像 |
| `/srv/repo` 为空 | REPO_PATH 未正确指向仓库 | `docker exec ruoyu-jenkins ls /srv/repo`；检查 start.sh 输出的 `Repo (read-only)` 行 |
| 回调注册失败（assistant/teacher） | Identity 未启动或凭据错误 | 确认 `ruoyu-identity` 容器运行；Jenkins 凭据 `identity-test-app-id/secret` 值正确 |
| sms-login 返回 `教师权限验证失败` | 回调 URL 未注册或 Identity 重启后内存丢失 | 重新触发 pipeline（Jenkinsfile 中有前置回调注册步骤） |
| mistake 容器崩溃 exit 139 | 缺少 `CONSUL_TOKEN` 环境变量 | 确认 Jenkins 凭据 `consul-acl-token` 存在且值正确 |
| `Ruoyu.Study.Common.deps.json` 文件锁 | 多 pipeline 并发跑 UT | 已配置 `disableConcurrentBuilds()`；若仍发生，避免同时手动触发多个 UT pipeline |

---

## 8. 路径参数化说明

### 8.1 环境变量层级

| 变量 | 作用域 | 默认值 | 说明 |
|------|--------|--------|------|
| `REPO_PATH` | start.sh（宿主） | `/mnt/data1/Ruoyu.Study` | 仓库在宿主的路径，挂载到容器 `/srv/repo` |
| `REPO_DIR` | Jenkinsfile（容器内） | `/srv/repo` | 所有 Jenkinsfile 引用仓库根的唯一变量 |
| `DOCKER_SOCK` | start.sh（宿主） | `/var/run/docker.sock` | docker socket 路径 |
| `HOST_DOCKER_GID` | start.sh（宿主） | 自动发现 | 宿主 docker group GID |

### 8.2 迁移到新机器时的改动

新机器只需修改 `REPO_PATH`（通过环境变量传入），无需改任何 Jenkinsfile：

```bash
# 新机器仓库在 /opt/ruiyu，只需：
export REPO_PATH=/opt/ruiyu
bash start.sh
```

所有 Jenkinsfile 内部用 `${REPO_DIR}` 而非硬编码路径，因此容器内视角保持一致。

---

## 9. 相关文档

- `PROJECT.md` 第 145 行：Jenkins 在端口表中的条目
- `tests/integration/docs/ci-smoke-test.md`：CI 冒烟测试设计文档（深度1/2/3 定义）
- `script/env-script/06-consul/start.sh`：Consul ACL token 提取方式
- 各服务 `docs/development/Deployment.md`：单服务部署详情
