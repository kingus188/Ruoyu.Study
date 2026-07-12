# 测试脚本说明

> 所有脚本在**远程 Debian 测试机上**执行（不是本地 Windows）。
> 前置条件：已 SSH 登录目标机，代码已就位于 `/mnt/data1/Ruoyu.Study`。

## 一键执行（推荐）

**每次测试都重建所有镜像**是硬性要求。使用一键脚本：

```bash
cd /mnt/data1/Ruoyu.Study
bash docs/deploy-test/scripts/rebuild-and-test.sh
```

这个脚本会自动串联：
1. 环境前置检查（代码位置、Docker、基础设施、Consul Token、业务数据库）
2. 停止并清理所有业务容器（保留基础设施）
3. 调用 `script/build-script/00-all.build.sh` 重建所有镜像
4. 按依赖顺序调用各 `start.sh` 启动服务（Identity → 微服务 → BFF API → BFF Web），服务启动时自动建表/迁移
5. 调用 `run-all-tests.sh` 跑 T1-T7
6. 报告生成在 `/mnt/data1/deployment-report.md`

## 单步执行（调试用）

如果只想跑某一步，可以单独调用：

```bash
cd /mnt/data1/Ruoyu.Study

# 只重建镜像（调用现有的 00-all.build.sh）
sudo bash script/build-script/00-all.build.sh

# 只启动某个服务（调用现有的 start.sh）
bash src/services/QuantumZhou.Identity/start.sh &
bash src/admin_portal/start.sh &

# 只跑测试（不重建镜像，适用于已部署环境）
bash docs/deploy-test/scripts/run-all-tests.sh
```

## 脚本清单

| 脚本 | 作用 | 调用现有脚本 |
|------|------|-------------|
| [rebuild-and-test.sh](./rebuild-and-test.sh) | **一键重建+测试** | `00-all.build.sh` + 各 `start.sh` + `run-all-tests.sh` |
| [run-all-tests.sh](./run-all-tests.sh) | 主测试脚本：健康检查 + T1-T7 | 无（独立执行） |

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
| `00-all.build.sh` | `script/build-script/` | 按编号顺序构建所有镜像 |
| `01-postgres/start.sh` | `script/env-script/` | PostgreSQL（基础设施，需提前启动） |
| `02-seaweedfs/start.sh` | `script/env-script/` | SeaweedFS（基础设施） |
| `03-opensearch/start.sh` | `script/env-script/` | OpenSearch（基础设施） |
| `06-consul/start.sh` | `script/env-script/` | Consul（基础设施） |
| `QuantumZhou.Identity/start.sh` | `src/services/` | Identity 服务 |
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

## 从 Windows 调用

如果 Agent 在 Windows 上运行，用 Posh-SSH 上传并执行：

```powershell
# 上传脚本目录
$sftp = New-SFTPSession -ComputerName '<ip>' -Credential $cred -AcceptKey
Get-ChildItem D:\Code\Ruoyu.Study\docs\deploy-test\scripts\ | ForEach-Object {
    Set-SFTPContent -SessionId $sftp.SessionId -Path "/tmp/$($_.Name)" -Value (Get-Content -Raw $_.FullName)
}

# 执行一键脚本
$session = New-SSHSession -ComputerName '<ip>' -Credential $cred -AcceptKey
Invoke-SSHCommand -SessionId $session.SessionId -Command "cd /mnt/data1/Ruoyu.Study && bash /tmp/rebuild-and-test.sh 2>&1"
```

## 注意事项

- 脚本假设容器名遵循 `ruoyu-<service>` 命名约定（见各 start.sh）
- 脚本假设 Docker 网络 `ruoyu-net` 已存在（由 start.sh 自动创建）
- 脚本用 `curlimages/curl:8.12.0` 镜像测试内部服务（首次会自动拉取）
- `rebuild-and-test.sh` 直接调用 `00-all.build.sh`（要求当前用户在 `docker` 用户组中，无需 sudo）
- 基础设施容器（PostgreSQL/Consul/OpenSearch/SeaweedFS）需要**提前手动启动**，`rebuild-and-test.sh` 不会自动启动它们
- 如果 start.sh 或镜像 tag 变了，`rebuild-and-test.sh` 不需要改（它调用的是 start.sh 本身）
