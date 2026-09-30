# 远程部署与测试入口

本目录负责 Debian 目标机上的镜像重建、服务启动和部署排查；生产同构环境的跨服务 E2E 统一位于 [`tests/e2e/`](../../tests/e2e/)。

> **DocLibrary 已迁出（ADR-0012）**：原 DocLibrary 已迁为外部仓库 [Doctheca](https://github.com/philfanzhou/Doctheca)，本仓库的 `rebuild-and-test.sh` 不再构建或部署它。测试环境中它作为外部服务运行（数据库更名 `doctheca`、索引 `doctheca-segments`、Cookie `doctheca*`），由其自身仓库的镜像与脚本部署。下文凡涉及「从本仓库构建/启动 DocLibrary」的步骤均已废弃；其 SignaCore 应用注册（`register-apps.sh` 的 `DOCLIBRARY` 键，见下）与对运行实例的健康检查仍然适用。历史记录（已知问题、排障、既往测试结果）保留原文。

## 使用顺序

1. 阅读 [`TestEnvironment.md`](./TestEnvironment.md)，确认目标机、端口和基础设施。
2. 按 [`DEPLOY-AND-TEST.md`](./DEPLOY-AND-TEST.md) 或 [`01-runbook.md`](./01-runbook.md) 完成部署。
3. 部署完成后，按 [`tests/e2e/README.md`](../../tests/e2e/README.md) 配置账号并执行指定 case。
4. 遇到异常，参考 [`04-troubleshooting.md`](./04-troubleshooting.md)。

## 文档清单

| 文档 | 用途 |
|------|------|
| `DEPLOY-AND-TEST.md` | 部署和测试环境操作入口 |
| `TEST-PLAN.md` | 验收范围和通过条件 |
| `TestEnvironment.md` | 环境拓扑、端口和账号约定 |
| `01-runbook.md` | 分阶段部署步骤和历史排障记录 |
| `02-test-cases.md` | E2E 保留/删除决策和 case 索引 |
| `03-known-issues.md` | 已知问题 |
| `04-troubleshooting.md` | 故障排查 |
| `scripts/` | 构建、启动和门户应用注册脚本 |

## 部署命令

```bash
cd /mnt/data1/Ruoyu.Study
export SIGNACORE_IMAGE=signacore:latest # 或部署侧固定的兼容版本/digest
export SIGNACORE_CONFIG_DIR=/srv/signacore/config
export SIGNACORE_DATA_DIR=/srv/signacore/data
export SIGNACORE_ADMIN_USERNAME=admin
export SIGNACORE_ADMIN_PASSWORD='...'
export CONSUL_TOKEN='...'
export IDENTITY_EXPECTED_ISSUER=https://identity.test.ruoyu.study
export IDENTITY_EXPECTED_AUDIENCE=QuantumZhou.microservices
export USER_SMS_LOGIN_MODE=ManualApproval
export TEACHER_SMS_LOGIN_MODE=ManualApproval
export ASSISTANT_SMS_LOGIN_MODE=ManualApproval
export USER_SMS_PROFILE_KEY='...'
export TEACHER_SMS_PROFILE_KEY='...'
export ASSISTANT_SMS_PROFILE_KEY='...'
export TEACHER_CALLBACK_URL=https://teacher.test.ruoyu.study/api/auth/callback
export ASSISTANT_CALLBACK_URL=https://assistant.test.ruoyu.study/api/auth/callback
export ADMIN_CALLBACK_URL=https://admin.test.ruoyu.study/api/auth/callback
# 已有应用还必须分别从部署 secret 注入：
export IDENTITY_APP_ID_USER='...'
export IDENTITY_APP_SECRET_USER='...'
export IDENTITY_APP_ID_TEACHER='...'
export IDENTITY_APP_SECRET_TEACHER='...'
export IDENTITY_APP_ID_ASSISTANT='...'
export IDENTITY_APP_SECRET_ASSISTANT='...'
export IDENTITY_APP_ID_ADMIN='...'
export IDENTITY_APP_SECRET_ADMIN='...'
export IDENTITY_APP_ID_DOCLIBRARY='...'
export IDENTITY_APP_SECRET_DOCLIBRARY='...'
bash docs/deploy-test/scripts/rebuild-and-test.sh
```

该脚本只重建并启动服务，不运行 E2E，不清空共享数据，也不创建 Docker 网络。E2E 使用已经运行的生产同构测试环境：

```bash
export E2E_BASE_URL=http://192.168.55.10
export E2E_ADMIN_PASSWORD='...'
export E2E_STUDENT_PHONE='...'
export E2E_TEACHER_PHONE='...'
bash tests/e2e/run.sh
```

## 测试环境 Admin 认证

SignaCore 的 `/app/config` 必须来自可写、持久化、仅运行身份可访问的宿主机目录。首次没有 `signacore.bootstrap.json` 时，脚本保留 live-but-not-ready 容器并停止启动下游；运维通过 SignaCore 页面使用日志中一次性 bootstrap code 创建数据库连接与内联 `MasterKey`，再完成应用设置。bootstrap 文件不得进入仓库，必须与业务数据库一起备份。

测试环境管理员账号与密码由 SignaCore 应用首次设置创建，随后从部署 secret 以 `SIGNACORE_ADMIN_USERNAME/PASSWORD` 提供给应用注册脚本；它不是 bootstrap code，也不写入 bootstrap 文件。四个 Portal 与 DocLibrary 的 AppId/AppSecret 同样来自部署 secret；`register-apps.sh` 只幂等校验已有应用。只有全新环境或明确轮换时才设置 `ALLOW_APP_CREATION=true`，同时必须把 `PORTAL_CREDS_FILE` 指向权限受控的交接路径；脚本以 0600 写入新凭据，运维确认写入部署 secret 后立即安全删除交接文件。

四个 Portal 与 DocLibrary 使用五个独立应用。其中 `ADMIN` 应用的消费方已于 [ADR-0010](../adr/0010-extract-ruoyu-admin.md) 迁出为外部仓库 [Ruoyu.Admin](https://github.com/philfanzhou/Ruoyu.Admin)，`DOCLIBRARY` 应用的消费方已于 [ADR-0012](../adr/0012-extract-doctheca.md) 迁出为外部仓库 [Doctheca](https://github.com/philfanzhou/Doctheca)，但**两者的应用注册仍由本仓库的 `register-apps.sh` 负责**：它们是 Identity 的应用，代码归属变化不改变注册归属，`IDENTITY_APP_ID_ADMIN` / `IDENTITY_APP_SECRET_ADMIN` 与 `IDENTITY_APP_ID_DOCLIBRARY` / `IDENTITY_APP_SECRET_DOCLIBRARY` 仍从这里签发并交给对应外部仓库的 `start.sh`（或 `rebuild-and-test.sh` 的 `docker run`）。轮换这些凭据也在本仓库执行（应用改名与凭据迁移到 Doctheca 命名属独立运维任务）。Teacher、Assistant、Admin 回调必须从 SignaCore 容器网络可达；DocLibrary/Doctheca 不配置 callback 且禁用短信。优先使用稳定 HTTPS 域名。隔离环境如使用 HTTP，必须同时在 SignaCore 数据库设置和 Ruoyu `IdentityService:RequireHttpsMetadata=false` 中显式启用；代码不按公网、私网、IP、DNS 或环境名推断部署区。回调私网/HTTP策略、SMS profile、旁路码和观测设置都由 SignaCore 数据库设置页面管理，不再由启动环境变量注入。User、Teacher、Assistant 的短信模式与 profile 仍需逐应用显式指定，AudienceMode 保持 `Shared`。

**Admin 受众迁移顺序（IKJ8MO 第一阶段，IKJ8PJ）**：在把 `ADMIN` 切换为 `PerApplication` 之前，必须先为 Teacher Portal 与 Assistant Portal 配置 `IdentityService:AdminAudience`（值取本页导出的 `IDENTITY_APP_ID_ADMIN`）并重启两个 Portal——它们的管理端（Ruoyu.Admin 代理的 `api/admin/*`）会先进入同时接受共享受众与 Admin AppId 受众的兼容窗口，普通业务端点不受影响。该窗口就位并验证后，才能由父项准备 `register-apps.sh` 的 `ADMIN` `PerApplication` 切换与 OIDC policy/Redirect URI 注册；跨服务 E2E 与旧共享 admin 令牌过期后的窗口收紧在后续切片执行。两个 Portal 的启动日志只记录 `AdminAudienceConfigured` 布尔值，受众值不进入日志。

## 测试环境作业图片存储

测试环境 Student/Mistake API 从 Consul 读取 SeaweedFS 的实际测试凭据；`Oss:PublicBaseUrl` 应使用浏览器可访问的 `http://127.0.0.1:8001/oss`。User Portal 的 `/oss/` 反向代理必须保留请求 Host 中的端口，否则带签名的图片 URL 会因签名校验失败返回 403。SeaweedFS 测试身份还需要对 `ruoyu-study` 具备建桶所需的 Admin 权限。

## 关联入口

| 入口 | 用途 |
|------|------|
| [`PROJECT.md`](../../PROJECT.md) | 服务、端口和仓库结构事实索引 |
| [`docs/env/README.md`](../env/README.md) | 基础设施启动脚本 |
| [`tests/integration/docs/README.md`](../../tests/integration/docs/README.md) | .NET 集成测试基础设施 |
| [`tests/e2e/README.md`](../../tests/e2e/README.md) | 生产同构 E2E case |
