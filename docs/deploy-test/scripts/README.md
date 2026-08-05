# 测试脚本说明

> 所有脚本在**远程 Debian 测试机上**执行（不是本地 Windows）。
> 前置条件：已 SSH 登录目标机，Ruoyu.Study 与独立的 QuantumZhou.Identity 已分别克隆。

## 一键执行（推荐）

**每次测试都重建所有镜像**是硬性要求。使用一键脚本：

```bash
cd /mnt/data1/Ruoyu.Study
export IDENTITY_REPO_DIR=/mnt/data1/QuantumZhou.Identity
bash docs/deploy-test/scripts/rebuild-and-test.sh
```

这个脚本会自动串联：
1. 环境前置检查（代码位置、Docker、基础设施、Consul Token、业务数据库）
2. 停止并清理所有业务容器（保留基础设施）
3. 调用 `script/build-script/00-all.build.sh` 和独立 Identity 的 `build.sh` 重建镜像
4. 按依赖顺序调用各 `start.sh` 启动服务（Identity → 微服务 → BFF API → BFF Web），服务启动时自动建表/迁移
5. 调用 `run-all-tests.sh` 跑 T1-T7
6. 报告生成在 `/mnt/data1/deployment-report.md`

## 单步执行（调试用）

如果只想跑某一步，可以单独调用：

```bash
cd /mnt/data1/Ruoyu.Study

# 只重建镜像（调用现有的 00-all.build.sh）
sudo bash script/build-script/00-all.build.sh

# 只启动某个服务（调用各自仓库的 start.sh）
bash ../QuantumZhou.Identity/start.sh &
bash src/admin_portal/start.sh &

# 只跑测试（不重建镜像，适用于已部署环境）
export IDENTITY_URL=http://<service-host>:5002
export STUDENT_URL=http://<service-host>:5005
export MISTAKE_URL=http://<service-host>:5007
export HOMEWORK_URL=http://<service-host>:5009
export DOCLIBRARY_URL=http://<service-host>:5012
export DOC_CONVERTER_URL=http://<service-host>:5050
export OPENSEARCH_URL=http://<service-host>:9200
export SEAWEEDFS_S3_URL=http://<service-host>:8333
export TEACHER_CALLBACK_URL=http://<portal-host>:5004/api/auth/callback
export ASSISTANT_CALLBACK_URL=http://<portal-host>:5021/api/auth/callback
bash docs/deploy-test/scripts/run-all-tests.sh
```

`run-all-tests.sh` 中的 `192.168.100.10` 只是仓库示例。混合宿主机部署必须显式设置以上变量；同一变量可以分别指向不同主机。

## 脚本清单

| 脚本 | 作用 | 调用现有脚本 |
|------|------|-------------|
| [rebuild-and-test.sh](./rebuild-and-test.sh) | **一键重建+测试** | `00-all.build.sh` + 各 `start.sh` + `register-apps.sh` + `run-all-tests.sh` |
| [register-apps.sh](./register-apps.sh) | 注册 Identity App 凭证（Teacher/Assistant Portal） | 无（调用 Identity admin API） |
| [run-all-tests.sh](./run-all-tests.sh) | 主测试脚本：健康检查 + T1-T10 | 无（独立执行） |

> ✅ `fix-vocabulary-port.sh`、`fix-admin-portal.sh`、`init-db-tables.sh` 已删除——对应的代码 bug（N1/N2/N3/N6）已在源码中修复：
> - N1：移除 `appsettings.json` Kestrel 硬编码段
> - N2：`admin_portal/start.sh` 配置键改为 `StudentService__Url`
> - N3：`Admin.WebApi/Program.cs` switch 补全 `OssAuditRecords` case
> - N6：`DatabaseInitializer.cs` 新增 `TopologicalSortTables` 按 FK 依赖顺序建表

## 设计原则

1. **充分利用现有脚本** — build 用 `00-all.build.sh`，启动用各 `start.sh`，不重新实现
2. **每次必重建镜像** — `rebuild-and-test.sh` 强制调用 `00-all.build.sh`
3. **幂等** — 重复执行不会出错（`docker stop || true`、`CREATE TABLE IF NOT EXISTS`）
4. **不重复造轮子** — 编排脚本只做串联，配置由 start.sh 负责
5. **失败明确** — 每步打印成功/失败，关键步骤退出码非 0 时停止

## 调用的现有脚本

| 现有脚本 | 位置 | 作用 |
|---------|------|------|
| `00-all.build.sh` | `script/build-script/` | 按编号顺序构建所有镜像（含 01b-doc-converter） |
| `01b-doc-converter.build.sh` | `script/build-script/` | doc-converter 基础服务（委托 `src/foundation/doc-converter/build.sh`） |
| `01-postgres/start.sh` | `script/env-script/` | PostgreSQL（基础设施，需提前启动） |
| `02-seaweedfs/start.sh` | `script/env-script/` | SeaweedFS（基础设施） |
| `03-opensearch/start.sh` | `script/env-script/` | OpenSearch（基础设施） |
| `06-consul/start.sh` | `script/env-script/` | Consul（基础设施） |
| `build.sh` / `start.sh` | 独立 `QuantumZhou.Identity` 仓库 | Identity 服务 |
| `doc-converter/start.sh` | `src/foundation/` | doc-converter 基础服务（DocLibrary 依赖，必须在 DocLibrary 之前启动） |
| `ruoyu.student/start.sh` | `src/services/` | Student 服务 |
| `ruoyu.mistake/start.sh` | `src/services/` | Mistake 服务 |
| `ruoyu.homework/start.sh` | `src/services/` | Homework 服务 |
| `ruoyu.questionBank/start.sh` | `src/services/` | QuestionBank 服务 |
| `ruoyu.vocabulary/start.sh` | `src/services/` | Vocabulary 服务 |
| `ruoyu.doclibrary/start.sh` | `src/services/` | DocLibrary 服务 |
| `admin_portal/start.sh` | `src/` | Admin Portal BFF |
| `teacher_portal/start-api.sh` | `src/` | Teacher Portal API |
| `teacher_portal/start-web.sh` | `src/` | Teacher Portal Web |
| `user_portal/start-api.sh` | `src/` | User Portal API |
| `user_portal/start-web.sh` | `src/` | User Portal Web |
| `assistant_portal/start-api.sh` | `src/` | Assistant Portal API |
| `assistant_portal/start-web.sh` | `src/` | Assistant Portal Web |

## 从开发机调用（推荐：SSH + git pull 模式）

**设计原则**：脚本必须**始终从目标机的仓库目录内执行**，不在开发机本地运行。
开发机可能频繁更换（Windows / macOS / Linux），而测试机恒为 Debian，因此采用以下稳定流程：

1. 开发机提交脚本变更到 git 仓库并 `git push`
2. 开发机通过 SSH 连接到目标机
3. 目标机执行 `git pull` 拉取最新脚本
4. 目标机在仓库目录内执行脚本

**禁止**用 SFTP 把脚本上传到 `/tmp/` 再执行——脚本内部使用相对路径定位仓库根目录（`../../..`），放到 `/tmp/` 会找不到 `script/build-script/` 和 `src/services/`。

### Windows（PowerShell + Posh-SSH）

```powershell
$pwd = ConvertTo-SecureString '<password>' -AsPlainText -Force
$cred = New-Object System.Management.Automation.PSCredential('<user>', $pwd)
$session = New-SSHSession -ComputerName '<ip>' -Credential $cred -AcceptKey

# 1. git pull 最新代码（含最新脚本）
Invoke-SSHCommand -SessionId $session.SessionId -Command "cd /mnt/data1/Ruoyu.Study && git pull"

# 2. 在仓库目录内执行一键脚本
Invoke-SSHCommand -SessionId $session.SessionId -Command "cd /mnt/data1/Ruoyu.Study && bash docs/deploy-test/scripts/rebuild-and-test.sh 2>&1"
```

### Linux / macOS

```bash
ssh <user>@<ip> "cd /mnt/data1/Ruoyu.Study && git pull && bash docs/deploy-test/scripts/rebuild-and-test.sh"
```

> **关键**：脚本路径是 `docs/deploy-test/scripts/rebuild-and-test.sh`（相对仓库根），不是 `/tmp/rebuild-and-test.sh`。

## 注意事项

- 脚本假设容器名遵循 `ruoyu-<service>` 命名约定（见各 start.sh）
- 仍以容器名访问的 Portal/未迁移服务要求 `ruoyu-net` 已存在；局域网独立宿主机服务通过上述 URL 变量访问
- 脚本用 `curlimages/curl:8.12.0` 镜像测试内部服务（首次会自动拉取）
- `rebuild-and-test.sh` 直接调用 `00-all.build.sh`（要求当前用户在 `docker` 用户组中，无需 sudo）
- 基础设施容器（PostgreSQL/Consul/OpenSearch/SeaweedFS）需要**提前手动启动**，`rebuild-and-test.sh` 不会自动启动它们
- 如果 start.sh 或镜像 tag 变了，`rebuild-and-test.sh` 不需要改（它调用的是 start.sh 本身）
