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
| [OIDC-TLS.md](./OIDC-TLS.md) | Identity/Admin 独立受信TLS入口与生命周期 |
| [IsolatedOidcProvider.md](./IsolatedOidcProvider.md) | 固定真实 SignaCore/PG15、官方安装与 HTTPS Code/S256 验证环境 |
| [TextbookAudio.md](./TextbookAudio.md) | 教材录音（Doctheca，ADR-0021）：版本与升级顺序、同源转发与代理/日志要求、Doctheca 管理端导入到学生“听课文”播放的真实验收用例及存储故障辅助 |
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
# Lexarbor（外部依赖，IKKT4R）：SignaCore Confidential Code 客户端的精确回调，
# 与下方 LEXARBOR_REDIRECT_URI 必须一致（测试机为私网 HTTP，见「Lexarbor 部署」）。
export LEXARBOR_REDIRECT_URIS='http://192.168.55.10:5008/admin/auth/callback'
export LEXARBOR_POST_LOGOUT_URIS='http://192.168.55.10:5008/admin/auth/logout/return'
# User Portal 管理端（ADR-0030，可选）：独立的 Confidential Code 客户端；不设置则跳过注册，
# 管理端登录显示“尚未配置”。回调必须是 User Web 对外地址下的 /api/console/auth/callback。
# export USER_CONSOLE_REDIRECT_URIS='http://192.168.55.10/api/console/auth/callback'
# export USER_CONSOLE_POST_LOGOUT_URIS='http://192.168.55.10/api/console/auth/logout/return'
# export IDENTITY_APP_ID_USER_CONSOLE='...'
# export IDENTITY_APP_SECRET_USER_CONSOLE='...'
# Teacher Portal 管理端（ADR-0030，可选）：同上，回调在 /teacher 前缀下。
# export TEACHER_CONSOLE_REDIRECT_URIS='http://192.168.55.10/teacher/api/console/auth/callback'
# export TEACHER_CONSOLE_POST_LOGOUT_URIS='http://192.168.55.10/teacher/api/console/auth/logout/return'
# Assistant Portal 管理端（ADR-0030，可选）：同上，回调在 /assistant 前缀下。
# export ASSISTANT_CONSOLE_REDIRECT_URIS='http://192.168.55.10/assistant/api/console/auth/callback'
# export ASSISTANT_CONSOLE_POST_LOGOUT_URIS='http://192.168.55.10/assistant/api/console/auth/logout/return'
# 已有应用还必须分别从部署 secret 注入：
export IDENTITY_APP_ID_USER='...'
export IDENTITY_APP_SECRET_USER='...'
export IDENTITY_APP_ID_TEACHER='...'
export IDENTITY_APP_SECRET_TEACHER='...'
export IDENTITY_APP_ID_ASSISTANT='...'
export IDENTITY_APP_SECRET_ASSISTANT='...'
export IDENTITY_APP_ID_DOCLIBRARY='...'
export IDENTITY_APP_SECRET_DOCLIBRARY='...'
export IDENTITY_APP_ID_LEXARBOR='...'
export IDENTITY_APP_SECRET_LEXARBOR='...'
# Lexarbor 容器侧 OIDC 发现（可选覆盖；Redirect/PostLogout 默认取上方已注册集合的第一个 URI）。
# Authority 须从容器网络可达；http 且非 loopback 时需 LEXARBOR_REQUIRE_HTTPS_METADATA=false。
# export LEXARBOR_IDENTITY_AUTHORITY='http://192.168.55.10:5002'
# export LEXARBOR_IDENTITY_ISSUER='https://identity.test.ruoyu.study'
# export LEXARBOR_REQUIRE_HTTPS_METADATA=false
bash docs/deploy-test/scripts/rebuild-and-test.sh
```

该脚本只重建并启动服务，不运行 E2E，不清空共享数据，也不创建 Docker 网络。E2E 使用已经运行的生产同构测试环境：

```bash
export E2E_BASE_URL=http://192.168.55.10
export E2E_CONSOLE_URL=https://<user-web-tls-origin>  # 可选，仅 case04：User Web 前的 HTTPS 入口
export E2E_CONSOLE_SESSION_FILE=/outside-repository/console-session.json
export E2E_CA_BUNDLE_FILE=/outside-repository/test-ca.crt  # 可选，入口为私有测试 CA 时
export E2E_STUDENT_PHONE='...'
export E2E_TEACHER_PHONE='...'
bash tests/e2e/run.sh
```

管理端凭据不使用密码环境变量：仅 case04 需要，先在 `E2E_CONSOLE_URL` 的 `/console/` 以 SignaCore 管理员登录并按 [`tests/e2e/README.md`](../../tests/e2e/README.md) 导出受限会话夹具（ADR-0030，User Portal 管理端；该 HTTPS 入口须转发 `X-Forwarded-Proto: https`，管理端回调注册在该 origin 下）。

## Optional AI Tutor JSON adapter

User Portal can call a separately deployed AI Tutor public web endpoint. Export `AI_TUTOR_URL` before the existing rebuild/start command; its unset/empty value leaves Consul unchanged. Disabled defaults, URL/version/base-path requirements, restart/live-KV semantics, safe failures and the synthetic LAN smoke procedure are in the [authoritative backend adapter guide](../../src/user_portal/docs/modules/AiTutor/JsonAdapter.md). This deployment caller does not launch an AI provider or model.

## 测试环境 Admin 认证

SignaCore 的 `/app/config` 必须来自可写、持久化、仅运行身份可访问的宿主机目录。首次没有 `signacore.bootstrap.json` 时，脚本保留 live-but-not-ready 容器并停止启动下游；运维通过 SignaCore 页面使用日志中一次性 bootstrap code 创建数据库连接与内联 `MasterKey`，再完成应用设置。bootstrap 文件不得进入仓库，必须与业务数据库一起备份。

测试环境管理员账号与密码由 SignaCore 应用首次设置创建，随后从部署 secret 以 `SIGNACORE_ADMIN_USERNAME/PASSWORD` 提供给应用注册脚本；它不是 bootstrap code，也不写入 bootstrap 文件。应用注册脚本使用 SignaCore 0.1.16 的管理 Bearer 会话：带固定 `X-ServiceMantle-Request: 1` 请求 `/api/admin/session/bearer/login`，后续管理请求带 Bearer，读取 `/management/v1/settings` 的 `values` 中规范化键 `jwt.issuer` / `jwt.audience` 校验信任配置。会话凭据仅保存在进程内存，通过匿名管道交给 curl；成功、失败或信号退出时尝试撤销会话并删除权限受控的临时目录，撤销失败会告警并丢弃本地凭据。各 Portal、DocLibrary 与 Lexarbor 的 AppId/AppSecret 同样来自部署 secret；`register-apps.sh` 只幂等校验已有应用。只有全新环境或明确轮换时才设置 `ALLOW_APP_CREATION=true`，同时必须把 `PORTAL_CREDS_FILE` 指向权限受控的交接路径；脚本以 0600 写入新凭据，运维确认写入部署 secret 后立即安全删除交接文件。

User、Teacher、Assistant 三个 Portal 与 DocLibrary 各使用一个独立应用。Ruoyu.Admin 已按 [ADR-0030](../adr/0030-portal-hosted-administration.md) 停用：`register-apps.sh` 不再校验、创建或交接 `ADMIN` 应用，也不改动 SignaCore 中已有的 `ADMIN` 注册，是否在 SignaCore 中停用或删除它由运维决定。Student、Mistake、Homework 的 StorageReferences 快照端点与 `StorageReferences:*` 配置已按 ADR-0030 第 4 步删除，Consul KV 中残留的该节会被忽略，可以清理。`DOCLIBRARY` 应用的消费方已于 [ADR-0012](../adr/0012-extract-doctheca.md) 迁出为外部仓库 [Doctheca](https://github.com/philfanzhou/Doctheca)，但**它的应用注册仍由本仓库的 `register-apps.sh` 负责**：它是 Identity 的应用，代码归属变化不改变注册归属，`IDENTITY_APP_ID_DOCLIBRARY` / `IDENTITY_APP_SECRET_DOCLIBRARY` 仍从这里签发并交给外部仓库的 `start.sh`。轮换这些凭据也在本仓库执行（应用改名与凭据迁移到 Doctheca 命名属独立运维任务）。Teacher、Assistant 回调必须从 SignaCore 容器网络可达；DocLibrary/Doctheca 不配置 callback 且禁用短信。优先使用稳定 HTTPS 域名。隔离环境如使用 HTTP，必须同时在 SignaCore 数据库设置和 Ruoyu `IdentityService:RequireHttpsMetadata=false` 中显式启用；代码不按公网、私网、IP、DNS 或环境名推断部署区。回调私网/HTTP策略、SMS profile、旁路码和观测设置都由 SignaCore 数据库设置页面管理，不再由启动环境变量注入。User、Teacher、Assistant 的短信模式与 profile 按[下方命令契约](#portal-sms-policy-command)逐应用显式指定，AudienceMode 保持 `Shared`。

## Portal SMS policy command

`register-apps.sh` requires an explicit `USER_SMS_LOGIN_MODE`, `TEACHER_SMS_LOGIN_MODE` and `ASSISTANT_SMS_LOGIN_MODE`. Each accepts exactly `Disabled`, `ManualApproval` or `AutoProvision`. Each enabled mode still requires its corresponding non-whitespace `*_SMS_PROFILE_KEY`; `Disabled` permits an unset/empty profile. Supplied profile keys are trimmed with SignaCore's whitespace rules, preserving case; an empty normalized profile is sent as JSON null. Unknown keys fail when SignaCore rejects the write. This helper retains its stricter enabled-profile requirement even though SignaCore can support separate bypass-phone deployments without a profile.

For each of these three applications, the command writes the requested policy, including `Disabled`, and immediately reads the fresh application list to verify the actual `smsLoginMode` and `smsProfileKey`. A failed write/read, malformed response, missing/duplicate application or mismatched mode/profile stops the command. Its existing DocLibrary, Lexarbor and console callback, audience and OIDC operations remain in place; this path adds no SMS-policy writes for those applications. Existing AppIds/AppSecrets must be reused from the deployment secret store, with app creation opt-in left unset. Use the protected credential handoff path described above, copy any new credentials into the secret store and securely remove that file after use.

Before disabling SMS, an operator must verify that affected accounts already have working passwords. For Teacher and Assistant, also verify the existing staff membership is linked to the same SignaCore `userId` used by password login. The command neither provisions passwords nor maps usernames to identities. Deploy a compatible SignaCore provider first, then the Portal backends that expose login options and the disabled-SMS reason, then the corresponding frontends. Verify password login on those deployed versions before deliberately switching policy; merging this helper alone does not deploy those runtime changes or authorize a live switch.

After setting the other required registration inputs shown above, an operator can deliberately disable one Portal while explicitly retaining the desired modes/profiles for the other two:

```bash
export USER_SMS_LOGIN_MODE=Disabled
unset USER_SMS_PROFILE_KEY
# TEACHER/ASSISTANT modes and enabled profiles must also be explicitly set.
# Keep existing application credentials in the deployment secret store.
export PORTAL_CREDS_FILE=/outside-repository/protected/portal-creds.sh
bash docs/deploy-test/scripts/register-apps.sh
```

The three updates are sequential, without a cross-application transaction. A later failure can leave earlier policies changed; a readback failure does not undo a successful write. Correct the input or provider problem and deliberately rerun the same requested policy to converge, keeping the same credentials. For rollback, explicitly restore each affected `*_SMS_LOGIN_MODE` and `*_SMS_PROFILE_KEY` to its previously recorded policy and rerun this command. Restoring an older script or image does not restore live policies. No database/schema rollback is needed, and changing policy does not claim to revoke existing sessions/tokens, prove SMS delivery or establish application admission.

The synthetic management-API contract test is `python3 tests/deployment/test-register-apps-bearer.py`; it uses an isolated loopback server and temporary synthetic credentials and performs no live registration or SMS operation.

## Lexarbor 部署（外部依赖，IKKT4R）

Lexarbor（原 Vocabulary，已迁出为外部仓库通用开源产品）在测试环境作为外部依赖重新部署：`rebuild-and-test.sh` 的 3.2b 节拉取其 GHCR 官方镜像（`ghcr.io/philfanzhou/lexarbor`，`LEXARBOR_IMAGE` 可固定版本）并以单容器启动（容器名 `lexarbor`，宿主机端口 5008 → 容器 5008，数据目录 `data/lexarbor` 绑定挂载到 `/app/data`，owner-only）。镜像不可用或 `/health/ready` 失败时只告警，不阻断其他服务。它不使用 Consul，不依赖本仓库数据库。

SignaCore 侧由 `register-apps.sh` 注册/校验 `LEXARBOR` 应用（Confidential Code 客户端、PerApplication 受众、精确回调与 post-logout URI，禁用短信），凭据写入同一 0600 交接文件并由部署脚本注入容器环境。Lexarbor 管理端要求访问令牌含 `role=admin`，由 SignaCore bootstrap 管理员天然满足。**首次部署后**：打开 `http://<测试机>:5008/admin/auth/start`，经 SignaCore 托管登录进入 Lexarbor 管理端创建并导入词书——Lexarbor 镜像不随附任何词书数据，`/api/vocabulary-books/all` 返回空书单属正常。冒烟检查：`curl http://<测试机>:5008/health/ready` 返回 200；`curl http://<测试机>:5008/api/vocabulary-books/all` 返回统一信封。

私网 HTTP 管理登录只用于隔离测试网络：SignaCore 0.1.16+ 对 http 与 https Redirect URI 在所有环境等效输入，Lexarbor 亦接受 `http://` 回调（无需任何 Testing 环境开关；历史 `LEXARBOR_HOSTED_LOGIN_HTTP_TEST_ORIGINS` 变量已移除，设置它会阻止启动）。**生产部署必须注册并使用 HTTPS 回调**，不得沿用测试机的私网 HTTP 回调；Lexarbor `/api` 匿名，5008 只能在内网开放（调高的匿名限流 `RateLimits__PublicApi__PermitLimit` 对所有能访问 5008 的地址生效）。

数据与备份：Lexarbor 自持 SQLite（`/app/data` 内 `vocabulary.db`）与 Data Protection 根密钥文件（`/app/data/data-protection-root-key`，owner-only）。两者必须按 [Lexarbor Deployment.md](https://github.com/philfanzhou/Lexarbor/blob/main/docs/development/Deployment.md) 的 "Database" 与 "Data Protection key storage" 一致性要求一起备份、分开存放（停写后复制或使用 SQLite 在线备份；丢失根密钥只使管理员会话失效，词书数据不受影响）。回滚 = 删除 `lexarbor` 容器与脚本 3.2b 节，`data/lexarbor` 目录可保留。

**Admin 受众迁移（IKJ8MO / IKJ8PJ / IKJCMI / IKJE0J）已结束**：Ruoyu.Admin 按 [ADR-0030](../adr/0030-portal-hosted-administration.md) 第 3 步停用，Teacher Portal 与 Assistant Portal 只供 Ruoyu.Admin 调用的 `api/admin/*` 管理端点、`IDENTITY_ADMIN_APP_ID` / `IDENTITY_ADMIN_API_STRICT` 部署输入与 `IdentityService:AdminApiStrictAudience` 收紧开关均已删除，`register-apps.sh` 不再收敛 `ADMIN` 应用。教师与助教的管理改由各 Portal 管理端完成（见下文与各 Portal 的 `docs/modules/AdminConsole.md`）；迁移过程见 git 历史。

## Mistake strict 启用前置（IKIZY0 切片③）

Mistake 的 `/api` 认证由两个启动快照开关控制（详见 [Mistake Deployment](../../src/services/ruoyu.mistake/docs/development/Deployment.md) 与 [ADR-0013](../adr/0013-mistake-per-resource-authorization.md)）：`IdentityService:MistakeApiStrictAuth`（默认 false，true 时 `/api` 18 端点要求已认证调用方，信任配置缺失或非法时启动显式失败）与 `IdentityService:MistakeApiResourceAuth`（默认 false，true 前置要求 strict=true）。`Mistake:SourceIntake/SourceTargets/SourceReturns/SourceHandoffs` 能力开关依赖 strict/resource（Intake/Returns/Handoffs 还要求 `Mistake:Student:Enabled=true`），启用 strict 前必须确认这些能力开关的期望状态。

启用 strict 需要的信任配置（Consul `config/ruoyu/service-endpoints.json` 的 `IdentityService` 节，键后缀 `.json` 为该环境事实）：

| 键 | 要求 |
|----|------|
| `Authority` | 非空绝对 HTTP(S) URI；JWKS 经该 Authority 的 OIDC 发现获取 |
| `Issuer` | 非空绝对 HTTP(S) URI，与签发方 `jwt.issuer` 一致；可用 `AdditionalValidIssuers` 声明兼容窗口 |
| `Audience` | 非空；共享受众（如 `QuantumZhou.microservices`） |
| `AdminAudience` | 可选；调用 Mistake 的 Portal 管理端应用 AppId（User Portal 与 Teacher Portal 管理端，逗号、分号或空白分隔，见 ADR-0030），供管理员受众 scheme 验证管理端转发的管理员访问令牌；部署上由 `rebuild-and-test.sh` 的 `MISTAKE_ADMIN_AUDIENCES` 组成。缺省时该 scheme 拒绝一切令牌（fail closed），strict 本身仍可经共享受众 scheme 工作 |
| `RequireHttpsMetadata` | Authority/Issuer 为 HTTP 时必须显式 false |
| `ClockSkewSeconds` | 0–300 |

演练前置核对清单（2026-10-08 在 55.10 核验，均属部署动作，不由代码切片解除）：

1. **Mistake 镜像**：已满足。55.10 当前 Ruoyu.Study 服务镜像 `20261008` 构建自 master `90e6334c`，包含 IKJEIC/IKJEPZ 开关代码。Ruoyu.Study 自有镜像不受 55.10「GitHub 项目只用官方版本」规则约束，由本仓库自行构建部署。
2. **管理员受众**：Ruoyu.Admin 已按 ADR-0030 停用，原「`ADMIN` 应用 PerApplication 收敛」与「Ruoyu.Admin 升级到 `0.1.2`」两项前置随之作废。Mistake 的 `AdminAudience` 改为列出 User Portal 与 Teacher Portal 管理端应用（见上表）。
3. **跨服务联测与真实环境演练**：由父项切片③在上述前置满足后执行；启用顺序=先补齐信任配置、再置 strict=true 重启、观察启动快照日志后按矩阵验证。
4. **回滚**：把两开关置 false（或移除键）后重启即可，无数据库或 schema 迁移；回滚不影响 `Mistake:Source*` 之外的持久数据。

## 测试环境作业图片存储

测试环境 Student/Mistake API 从 Consul 读取 SeaweedFS 的实际测试凭据；`Oss:PublicBaseUrl` 应使用浏览器可访问的 `http://127.0.0.1:8001/oss`。User Portal 的 `/oss/` 反向代理必须保留请求 Host 中的端口，否则带签名的图片 URL 会因签名校验失败返回 403。SeaweedFS 测试身份还需要对 `ruoyu-study` 具备建桶所需的 Admin 权限。

## 关联入口

| 入口 | 用途 |
|------|------|
| [`PROJECT.md`](../../PROJECT.md) | 服务、端口和仓库结构事实索引 |
| [`docs/env/README.md`](../env/README.md) | 基础设施启动脚本 |
| [`tests/integration/docs/README.md`](../../tests/integration/docs/README.md) | .NET 集成测试基础设施 |
| [`tests/e2e/README.md`](../../tests/e2e/README.md) | 生产同构 E2E case |
