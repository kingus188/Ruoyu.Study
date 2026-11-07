# 已知问题清单

> **迁出说明（2026-09-24）**：本文中的 `src/admin_portal` / `admin_portal` 路径已随 Admin Portal 迁出为外部仓库 [Ruoyu.Admin](https://github.com/philfanzhou/Ruoyu.Admin)（[ADR-0010](../../docs/adr/0010-extract-ruoyu-admin.md)），在本仓库已不存在；Ruoyu.Admin 本身也已按 [ADR-0030](../../docs/adr/0030-portal-hosted-administration.md) 停用。本文保留原始描述作为历史记录，其中标注为已修复的 Admin Portal 项现由该仓库承载。


> 本档分两部分：**文档已知陷阱**（来自 `DEPLOY-AND-TEST.md` 1.4 节，属设计现状）和**本次执行新发现问题**（含运行时修复和代码层修复建议）。
>
> 编号约定：`D-` 前缀 = 文档已知陷阱；`N-` 前缀 = 新发现问题。

---

## 一、文档已知陷阱（DEPLOY-AND-TEST.md 1.4 节）

| # | 陷阱 | 状态 | 备注 |
|---|------|------|------|
| D1 | 构建脚本 vs 启动脚本区分 | ✅ 已遵循 | build 脚本只构建镜像，start.sh 启动容器 |
| D2 | Consul KV 初始化策略 | ✅ 已修复 | start.sh 使用 `cas=0`，只初始化缺失键，不覆盖人工修改 |
| D3 | DocLibrary/Homework/Mistake 的 Consul.Shared COPY | ✅ 确认 | Dockerfile 已含 COPY 语句，不要回退 |
| D4 | SignaCore bootstrap 状态机 | ✅ 已适配 | 可写持久化 config；live/ready 分离；管理员密码与一次性 bootstrap code 分离 |
| D5 | Student/Mistake/Homework gRPC→HTTP 迁移 | ✅ 确认 | 三服务 HTTP 均响应 |
| D6 | BFF start.sh 残留 gRPC 地址引用 | ⚠️ 触发 | **实际触发 N2**，见下表 |
| D7 | Mistake/QuestionBank 端口冲突（均 5007） | ✅ 已消解 | QuestionBank 已迁出为外部仓库 Quaestura（ADR-0011），不再于本环境部署，5007 冲突不复存在 |
| D8 | Mistake start.sh 残留空 `Endpoints__Grpc` | ✅ 已修复 | 2026-07-18 移除 `Endpoints__Grpc` 和 `Endpoints__Http` 环境变量，HTTP 端口固定为 5007（`Program.cs` 硬编码） |

---

## 二、本次执行新发现问题

### N2：Admin Portal StudentService 配置键名错误

| 项 | 内容 |
|----|------|
| **现象** | `GET /api/admin/students` 报 500，日志显示 `Connection refused localhost:5005` |
| **根因** | `src/admin_portal/start.sh:53` 用 `StudentGrpcService__Address`，但 `Program.cs:13` 读取 `StudentService:Url`。gRPC→HTTP 迁移时 start.sh 未同步更新 |
| **识别命令** | `docker logs ruoyu-admin 2>&1 \| grep "localhost:5005"` 看到 `GET http://localhost:5005/api/students` |
| **影响** | Admin Portal 所有调用 Student 服务的端点失败（`/api/admin/students` 等） |
| **状态** | 🔧 **待代码修复**（不再需要运行时绕过） |
| **代码修复方案** | Admin Portal 使用 `StudentService__Url`；实际地址由 Consul `StudentService:Url` 提供，跨主机部署时使用调用方可达的局域网地址 |
| **修复后验证** | 重建镜像 + 重启容器后，`docker logs ruoyu-admin 2>&1 \| grep "localhost:5005"` 应无输出 |

### N3：Admin Portal OssAuditRecords 表未创建

| 项 | 内容 |
|----|------|
| **现象** | `GET /api/admin/oss-audit/status` 报 500，日志显示 `relation "OssAuditRecords" does not exist`（42P01） |
| **根因** | `src/admin_portal/backend/Admin.WebApi/Program.cs:146` 的 switch 语句只处理 `OssAuditRuns`，`OssAuditRecords` 返回 null 被跳过 |
| **识别命令** | `docker logs ruoyu-admin 2>&1 \| grep "OssAuditRecords"` |
| **影响** | OSS 审计相关端点全部 500 |
| **状态** | ✅ **已代码修复** |
| **代码修复方案** | 在 `Program.cs` 的 switch 中追加 `"OssAuditRecords"` case，提供 CREATE TABLE + 4 个索引的 SQL |
| **修复后验证** | 重建镜像 + 重启容器后，`GET /api/admin/oss-audit/status` 应返回 200 |

### N4：Docker Root Dir 不在 /mnt/data1

| 项 | 内容 |
|----|------|
| **现象** | `docker info \| grep "Docker Root Dir"` 显示 `/var/lib/docker`（系统盘） |
| **根因** | 部署环境未配置 Docker data-root |
| **影响** | Docker 镜像/容器数据写系统盘，可能写满 |
| **运行时修复** | 未修复（需停 Docker 服务，本手册不强制） |
| **代码层修复建议** | 无（运维项） |
| **建议处理** | 修改 `/etc/docker/daemon.json` 加 `{"data-root": "/mnt/data1/docker"}`，停 Docker → 迁移数据 → 重启 |

### N5：旧 Identity 首次部署迁移问题（已由 SignaCore 替代）

| 项 | 内容 |
|----|------|
| **现象** | 旧 Identity 启动后登录失败，日志显示 `relation "security_keys" does not exist`（42P01） |
| **根因** | 旧 Identity 的首次部署未执行迁移；SignaCore 启动器现已负责 schema migration |
| **识别命令** | `docker logs signacore 2>&1 \| grep "security_keys"` |
| **影响** | Identity 认证完全不可用 |
| **状态** | ✅ **已代码修复** |
| **代码修复方案** | Ruoyu 部署脚本解析指定 SignaCore 镜像，挂载可写持久化 bootstrap config，先等待 `/health/live` 再等待 `/health/ready`；不再设置旧产品的 `Database__AutoMigrate` |
| **修复后验证** | 重建镜像 + 重启容器后，`docker logs signacore \| grep "security_keys"` 应无错误 |

### N6：Homework / DocLibrary 表未自动创建

| 项 | 内容 |
|----|------|
| **现象** | 服务启动后日志报 `relation "homework" does not exist` 或 `relation "document_parses" does not exist` |
| **根因** | `DatabaseInitializer.EnsureSchemaIntegrityAsync` 在 `ruoyu.common/Database/DatabaseInitializer.cs` 中按实体类型任意顺序建表，FK 依赖顺序错误导致失败 |
| **识别命令** | `docker logs ruoyu-homework 2>&1 \| grep "does not exist"` |
| **影响** | 服务启动后无可用业务表 |
| **状态** | ✅ **已代码修复** |
| **代码修复方案** | 在 `EnsureSchemaIntegrityAsync` 中对 missing 表按外键依赖做拓扑排序后再建表，被依赖的父表先创建 |
| **修复后验证** | 重建镜像 + 重启容器后，服务日志应显示"已创建缺失的表：homework, homework_detail, ..."且无 FK 错误 |

---

## 三、代码修复进度

| 优先级 | 问题编号 | 修复内容 | 涉及文件 | 状态 |
|--------|---------|---------|---------|------|
| **P0** | N2 | start.sh 环境变量名改为 `StudentService__Url` | `src/admin_portal/start.sh:53` | ✅ 已修复 |
| **P0** | N3 | switch 补 `OssAuditRecords` case | `src/admin_portal/backend/Admin.WebApi/Program.cs:146` | ✅ 已修复 |
| **P1** | N6 | DatabaseInitializer 按拓扑排序建表 | `src/ruoyu.common/backend/Ruoyu.Study.Common/Database/DatabaseInitializer.cs` | ✅ 已修复 |
| **P2** | N5 | 改由 SignaCore 启动迁移 | 指定并解析兼容 SignaCore 镜像 | ✅ 已修复 |

> ✅ **所有问题（N1-N6）已通过代码修复解决，所有服务将自动建表/迁移，不再需要任何运行时兜底脚本。**
> `init-db-tables.sh` 已删除。

---

## 四、运行时兜底修复速查

> ✅ **所有问题（N1-N6）已通过代码修复解决，所有服务将自动建表/迁移。**
> 不再需要任何运行时兜底脚本或环境变量覆盖。
> `init-db-tables.sh` 已删除。
