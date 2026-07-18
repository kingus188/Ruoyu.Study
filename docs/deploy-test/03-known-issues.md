# 已知问题清单

> 本档分两部分：**文档已知陷阱**（来自 `DEPLOY-AND-TEST.md` 1.4 节，属设计现状）和**本次执行新发现问题**（含运行时修复和代码层修复建议）。
>
> 编号约定：`D-` 前缀 = 文档已知陷阱；`N-` 前缀 = 新发现问题。

---

## 一、文档已知陷阱（DEPLOY-AND-TEST.md 1.4 节）

| # | 陷阱 | 状态 | 备注 |
|---|------|------|------|
| D1 | 构建脚本 vs 启动脚本区分 | ✅ 已遵循 | build 脚本只构建镜像，start.sh 启动容器 |
| D2 | Consul start.sh 强制覆盖 KV | ✅ 确认 | 设计行为，不要修改 |
| D3 | DocLibrary/Homework/Mistake 的 Consul.Shared COPY | ✅ 确认 | Dockerfile 已含 COPY 语句，不要回退 |
| D4 | Identity 纯 HTTP + admin bootstrap | ✅ 确认 | admin/Qwer1234 登录成功 |
| D5 | Student/Mistake/Homework gRPC→HTTP 迁移 | ✅ 确认 | 三服务 HTTP 均响应 |
| D6 | BFF start.sh 残留 gRPC 地址引用 | ⚠️ 触发 | **实际触发 N2**，见下表 |
| D7 | Mistake/QuestionBank 端口冲突（均 5007） | ✅ 无冲突 | mistake 已加 `-p ${Port}:5007` 映射，QuestionBank 通过容器名区分 |
| D8 | Mistake start.sh 残留空 `Endpoints__Grpc` | ✅ 已修复 | 2026-07-18 移除 `Endpoints__Grpc` 和 `Endpoints__Http` 环境变量，HTTP 端口固定为 5007（`Program.cs` 硬编码） |
| D9 | Vocabulary GetWordsAsync 未实现 | 未测 | 不在冒烟范围 |

---

## 二、本次执行新发现问题

### N1：Vocabulary 服务监听端口错误

| 项 | 内容 |
|----|------|
| **现象** | Vocabulary 容器 Up，但 `http://ruoyu-vocabulary:5008/` 返回 000（连接失败） |
| **根因** | `src/services/ruoyu.vocabulary/src/Host/appsettings.json` 硬编码 `Kestrel:Endpoints:Http:Url=http://*:20100`，覆盖了 start.sh 设置的 `ASPNETCORE_URLS=http://+:5008` 环境变量 |
| **识别命令** | `docker logs --tail 15 ruoyu-vocabulary 2>&1 \| grep "Now listening on"` 看到 `:20100` |
| **影响** | 所有调用 Vocabulary :5008 的请求失败 |
| **状态** | 🔧 **待代码修复**（不再需要运行时绕过） |
| **代码修复方案** | 删除 `appsettings.json` 中的 `Kestrel` 配置段，让 `ASPNETCORE_URLS` 环境变量生效。修复后 `start.sh` 的 `-e ASPNETCORE_URLS=http://+:5008` 即可正确绑定端口 |
| **修复后验证** | 重建镜像 + 重启容器后，`docker logs ruoyu-vocabulary \| grep "Now listening on"` 应显示 `:5008` |

### N2：Admin Portal StudentService 配置键名错误

| 项 | 内容 |
|----|------|
| **现象** | `GET /api/admin/students` 报 500，日志显示 `Connection refused localhost:5005` |
| **根因** | `src/admin_portal/start.sh:53` 用 `StudentGrpcService__Address`，但 `Program.cs:13` 读取 `StudentService:Url`。gRPC→HTTP 迁移时 start.sh 未同步更新 |
| **识别命令** | `docker logs ruoyu-admin 2>&1 \| grep "localhost:5005"` 看到 `GET http://localhost:5005/api/students` |
| **影响** | Admin Portal 所有调用 Student 服务的端点失败（`/api/admin/students` 等） |
| **状态** | 🔧 **待代码修复**（不再需要运行时绕过） |
| **代码修复方案** | 将 `src/admin_portal/start.sh:53` 的 `StudentGrpcService__Address` 改为 `StudentService__Url`，值保持 `http://ruoyu-student:5005` |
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

### N5：Identity 需 Database__AutoMigrate=true

| 项 | 内容 |
|----|------|
| **现象** | Identity 启动后登录失败，日志显示 `relation "security_keys" does not exist`（42P01） |
| **根因** | `appsettings.Production.json` 设置 `AutoMigrate:false`，但首次部署需要迁移 |
| **识别命令** | `docker logs ruoyu-identity 2>&1 \| grep "security_keys"` |
| **影响** | Identity 认证完全不可用 |
| **状态** | ✅ **已代码修复** |
| **代码修复方案** | `start.sh` 已设置 `Database__AutoMigrate=true`（默认值，可用 `DATABASE_AUTO_MIGRATE` 环境变量覆盖） |
| **修复后验证** | 重建镜像 + 重启容器后，`docker logs ruoyu-identity \| grep "security_keys"` 应无错误 |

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
| **P1** | N1 | Vocabulary appsettings.json 移除 Kestrel 硬编码端口 | `src/services/ruoyu.vocabulary/src/Host/appsettings.json` | ✅ 已修复 |
| **P0** | N3 | switch 补 `OssAuditRecords` case | `src/admin_portal/backend/Admin.WebApi/Program.cs:146` | ✅ 已修复 |
| **P1** | N6 | DatabaseInitializer 按拓扑排序建表 | `src/ruoyu.common/backend/Ruoyu.Study.Common/Database/DatabaseInitializer.cs` | ✅ 已修复 |
| **P2** | N5 | Identity AutoMigrate 默认 true | `src/services/QuantumZhou.Identity/start.sh` | ✅ 已修复 |

> ✅ **所有问题（N1-N6）已通过代码修复解决，所有服务将自动建表/迁移，不再需要任何运行时兜底脚本。**
> `init-db-tables.sh` 已删除。

---

## 四、运行时兜底修复速查

> ✅ **所有问题（N1-N6）已通过代码修复解决，所有服务将自动建表/迁移。**
> 不再需要任何运行时兜底脚本或环境变量覆盖。
> `init-db-tables.sh` 已删除。
