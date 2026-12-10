# 远程部署与测试入口

Deploy [Studia](https://github.com/philfanzhou/Studia) separately with the existing Student database and configuration. The platform checks `STUDIA_READY_URL` (default `http://localhost:5005/health`) before starting the Portals. The Portals use `StudentService:Url` for their internal calls.


Exercita serves the internal Homework API on port 5009. Deploy its [signed release](https://github.com/philfanzhou/Exercita/releases) separately and set `HomeworkService:Url` for both Portals. The platform rebuild leaves its container and database under the provider operator’s control. See [ADR-0035](../adr/0035-extract-exercita.md).

Follow the [release and deployment policy](../release-and-deployment.md). The full rebuild below is test-only, interrupts the business stack, and is not a production release procedure.

Use the [designated test server](../release-and-deployment.md#test-environment-destination). Older host addresses, deployment paths and callback examples below must be checked against that server's actual configuration before use; they are not a current environment inventory.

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
| [Portal test accounts](./three-portal-test-account.md) | Teacher-only sign-in, default-site switching, and the worksheet test account |
| [2026-11-19 Emenda RC deployment](./2026-11-19-emenda-rc5-deployment.md) | Verified artifact, single-instance redeployment, recovery material and subsequent image cleanup |
| `DEPLOY-AND-TEST.md` | 部署和测试环境操作入口 |
| `TEST-PLAN.md` | 验收范围和通过条件 |
| [OIDC-TLS.md](./OIDC-TLS.md) | Isolated Identity TLS ingress and lifecycle |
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
export TEACHER_CALLBACK_URL=https://teacher.test.ruoyu.study/api/auth/callback
# Lexarbor（外部依赖，IKKT4R）：SignaCore Confidential Code 客户端的精确回调，
# 与下方 LEXARBOR_REDIRECT_URI 必须一致（测试机为私网 HTTP，见「Lexarbor 部署」）。
export LEXARBOR_REDIRECT_URIS='http://192.168.55.10:5008/admin/auth/callback'
export LEXARBOR_POST_LOGOUT_URIS='http://192.168.55.10:5008/admin/auth/logout/return'
# Emenda 管理台在 SignaCore 的注册（register-apps.sh 收敛 EMENDA 应用）。Emenda 本身由其仓库的
# start.sh 部署：把下面注册得到的 IDENTITY_APP_*_EMENDA 和这个回调交给它的 EMENDA_ADMIN_*。
export EMENDA_REDIRECT_URIS='http://192.168.55.10:5007/admin/auth/oidc/callback'
# Emenda 为两个 Portal 配置的调用方 key（部署 secret，等于 Emenda 侧的 EMENDA_API_KEY）。
export MISTAKE_API_KEY='...'
# User Portal 管理端（ADR-0030，可选）：独立的 Confidential Code 客户端；不设置则跳过注册，
# 管理端登录显示“尚未配置”。回调必须是 User Web 对外地址下的 /api/console/auth/callback。
# export USER_CONSOLE_REDIRECT_URIS='http://192.168.55.10/api/console/auth/callback'
# export USER_CONSOLE_POST_LOGOUT_URIS='http://192.168.55.10/api/console/auth/logout/return'
# export IDENTITY_APP_ID_USER_CONSOLE='...'
# export IDENTITY_APP_SECRET_USER_CONSOLE='...'
# Teacher Portal 管理端（ADR-0030，可选）：同上，回调在 /teacher 前缀下。
# export TEACHER_CONSOLE_REDIRECT_URIS='http://192.168.55.10/teacher/api/console/auth/callback'
# export TEACHER_CONSOLE_POST_LOGOUT_URIS='http://192.168.55.10/teacher/api/console/auth/logout/return'
# 已有应用还必须分别从部署 secret 注入：
export IDENTITY_APP_ID_USER='...'
export IDENTITY_APP_SECRET_USER='...'
export IDENTITY_APP_ID_TEACHER='...'
export IDENTITY_APP_SECRET_TEACHER='...'
export IDENTITY_APP_ID_DOCLIBRARY='...'
export IDENTITY_APP_SECRET_DOCLIBRARY='...'
export IDENTITY_APP_ID_LEXARBOR='...'
export IDENTITY_APP_SECRET_LEXARBOR='...'
export IDENTITY_APP_ID_EMENDA='...'
export IDENTITY_APP_SECRET_EMENDA='...'
# Lexarbor 容器侧 OIDC 发现（可选覆盖；Redirect/PostLogout 默认取上方已注册集合的第一个 URI）。
# Authority 须从容器网络可达；http 且非 loopback 时需 LEXARBOR_REQUIRE_HTTPS_METADATA=false。
# export LEXARBOR_IDENTITY_AUTHORITY='http://192.168.55.10:5002'
# export LEXARBOR_IDENTITY_ISSUER='https://identity.test.ruoyu.study'
# export LEXARBOR_REQUIRE_HTTPS_METADATA=false
bash docs/deploy-test/scripts/rebuild-and-test.sh --environment test
```

该脚本只重建并启动服务，不运行 E2E，不清空共享数据，也不创建 Docker 网络。E2E 使用已经运行的生产同构测试环境：

```bash
export E2E_BASE_URL=http://192.168.55.10
export E2E_CONSOLE_URL=https://<user-web-tls-origin>  # 可选，仅 case04：User Web 前的 HTTPS 入口
export E2E_CONSOLE_SESSION_FILE=/outside-repository/console-session.json
export E2E_CA_BUNDLE_FILE=/outside-repository/test-ca.crt  # 可选，入口为私有测试 CA 时
export E2E_STUDENT_PHONE='...'
bash tests/e2e/run.sh 04-admin-bind-student.py
```

管理端凭据不使用密码环境变量：仅 case04 需要，先在 `E2E_CONSOLE_URL` 的 `/console/` 以 SignaCore 管理员登录并按 [`tests/e2e/README.md`](../../tests/e2e/README.md) 导出受限会话夹具（ADR-0030，User Portal 管理端；该 HTTPS 入口须转发 `X-Forwarded-Proto: https`，管理端回调注册在该 origin 下）。

## Optional AI Tutor JSON adapter

User Portal can call a separately deployed AI Tutor public web endpoint. Export `AI_TUTOR_URL` before the existing rebuild/start command; its unset/empty value leaves Consul unchanged. Disabled defaults, URL/version/base-path requirements, restart/live-KV semantics, safe failures and the synthetic LAN smoke procedure are in the [authoritative backend adapter guide](../../src/user_portal/docs/modules/AiTutor/JsonAdapter.md). This deployment caller does not launch an AI provider or model.

## 测试环境 Admin 认证

SignaCore 的 `/app/config` 必须来自可写、持久化、仅运行身份可访问的宿主机目录。首次没有 `signacore.bootstrap.json` 时，脚本保留 live-but-not-ready 容器并停止启动下游；运维通过 SignaCore 页面使用日志中一次性 bootstrap code 创建数据库连接与内联 `MasterKey`，再完成应用设置。bootstrap 文件不得进入仓库，必须与业务数据库一起备份。

测试环境管理员账号与密码由 SignaCore 应用首次设置创建，随后从部署 secret 以 `SIGNACORE_ADMIN_USERNAME/PASSWORD` 提供给应用注册脚本；它不是 bootstrap code，也不写入 bootstrap 文件。应用注册脚本使用 SignaCore 0.1.16 的管理 Bearer 会话：带固定 `X-ServiceMantle-Request: 1` 请求 `/api/admin/session/bearer/login`，后续管理请求带 Bearer，读取 `/management/v1/settings` 的 `values` 中规范化键 `jwt.issuer` / `jwt.audience` 校验信任配置。会话凭据仅保存在进程内存，通过匿名管道交给 curl；成功、失败或信号退出时尝试撤销会话并删除权限受控的临时目录，撤销失败会告警并丢弃本地凭据。各 Portal、DocLibrary 与 Lexarbor 的 AppId/AppSecret 同样来自部署 secret；`register-apps.sh` 只幂等校验已有应用。只有全新环境或明确轮换时才设置 `ALLOW_APP_CREATION=true`，同时必须把 `PORTAL_CREDS_FILE` 指向权限受控的交接路径；脚本以 0600 写入新凭据，运维确认写入部署 secret 后立即安全删除交接文件。

User、Teacher 两个 Portal 与 DocLibrary 各使用一个独立应用。Ruoyu.Admin 已按 [ADR-0030](../adr/0030-portal-hosted-administration.md) 停用：`register-apps.sh` 不再校验、创建或交接 `ADMIN` 应用，也不改动 SignaCore 中已有的 `ADMIN` 注册，是否在 SignaCore 中停用或删除它由运维决定。Student、Mistake、Homework 的 StorageReferences 快照端点与 `StorageReferences:*` 配置已按 ADR-0030 第 4 步删除，Consul KV 中残留的该节会被忽略，可以清理。`DOCLIBRARY` 应用的消费方已于 [ADR-0012](../adr/0012-extract-doctheca.md) 迁出为外部仓库 [Doctheca](https://github.com/philfanzhou/Doctheca)，但**它的应用注册仍由本仓库的 `register-apps.sh` 负责**：它是 Identity 的应用，代码归属变化不改变注册归属，`IDENTITY_APP_ID_DOCLIBRARY` / `IDENTITY_APP_SECRET_DOCLIBRARY` 仍从这里签发并交给外部仓库的 `start.sh`。轮换这些凭据也在本仓库执行（应用改名与凭据迁移到 Doctheca 命名属独立运维任务）。Teacher 回调必须从 SignaCore 容器网络可达；DocLibrary/Doctheca 不配置 callback 且禁用短信。优先使用稳定 HTTPS 域名。隔离环境如使用 HTTP，必须同时在 SignaCore 数据库设置和 Ruoyu `IdentityService:RequireHttpsMetadata=false` 中显式启用；代码不按公网、私网、IP、DNS 或环境名推断部署区。回调私网/HTTP策略、SMS profile、旁路码和观测设置都由 SignaCore 数据库设置页面管理，不再由启动环境变量注入。User、Teacher 的短信模式与 profile 按[下方命令契约](#portal-sms-policy-command)逐应用显式指定，AudienceMode 保持 `Shared`。

## Portal SMS policy command

Keep SMS sign-in disabled on the shared test server. `rebuild-and-test.sh --environment test` passes `--environment test` to `register-apps.sh`, which sets both Student and Teacher to `Disabled` and clears their SMS profiles regardless of inherited settings. Use the same argument when registering the shared test applications separately.

`register-apps.sh` requires an explicit `USER_SMS_LOGIN_MODE` and `TEACHER_SMS_LOGIN_MODE`. Each accepts exactly `Disabled`, `ManualApproval` or `AutoProvision`. Each enabled mode still requires its corresponding non-whitespace `*_SMS_PROFILE_KEY`; `Disabled` permits an unset/empty profile. Supplied profile keys are trimmed with SignaCore's whitespace rules, preserving case; an empty normalized profile is sent as JSON null. Unknown keys fail when SignaCore rejects the write. This helper retains its stricter enabled-profile requirement even though SignaCore can support separate bypass-phone deployments without a profile.

For each of these three applications, the command writes the requested policy, including `Disabled`, and immediately reads the fresh application list to verify the actual `smsLoginMode` and `smsProfileKey`. A failed write/read, malformed response, missing/duplicate application or mismatched mode/profile stops the command. Its existing DocLibrary, Lexarbor and console callback, audience and OIDC operations remain in place; this path adds no SMS-policy writes for those applications. Existing AppIds/AppSecrets must be reused from the deployment secret store, with app creation opt-in left unset. Use the protected credential handoff path described above, copy any new credentials into the secret store and securely remove that file after use.

Before disabling SMS, an operator must verify that affected accounts already have working passwords. For Teacher, also verify the existing staff membership is linked to the same SignaCore `userId` used by password login. The command neither provisions passwords nor maps usernames to identities. Deploy a compatible SignaCore provider first, then the Portal backends that expose login options and the disabled-SMS reason, then the corresponding frontends. Verify password login on those deployed versions before deliberately switching policy; merging this helper alone does not deploy those runtime changes or authorize a live switch.

For a separate registration on the shared test server, load the required inputs shown above and run the test command:

```bash
# Keep existing application credentials in the deployment secret store.
export PORTAL_CREDS_FILE=/outside-repository/protected/portal-creds.sh
bash docs/deploy-test/scripts/register-apps.sh --environment test
```

The three updates are sequential, without a cross-application transaction. A later failure can leave earlier policies changed; a readback failure does not undo a successful write. Correct the input or provider problem and deliberately rerun the same requested policy to converge, keeping the same credentials. For rollback, explicitly restore each affected `*_SMS_LOGIN_MODE` and `*_SMS_PROFILE_KEY` to its previously recorded policy and rerun this command. Restoring an older script or image does not restore live policies. No database/schema rollback is needed, and changing policy does not claim to revoke existing sessions/tokens, prove SMS delivery or establish application admission.

The synthetic management-API contract test is `python3 tests/deployment/test-register-apps-bearer.py`; it uses an isolated loopback server and temporary synthetic credentials and performs no live registration or SMS operation.

## Lexarbor 部署（外部依赖，IKKT4R）

Lexarbor is deployed by section 3.2b of `rebuild-and-test.sh` as an external image on port 5008, with owner-only `data/lexarbor` mounted at `/app/data`. Current releases require a dedicated PostgreSQL database. Load `LEXARBOR_DATABASE_CONNECTION_STRING` from deployment secrets before running the script; missing or whitespace-only input stops preflight before any container is stopped. The value is passed unchanged as `ConnectionStrings__Default`, without logging it. The application validates the full connection-string syntax. This explicit deployment input is required even when the mounted configuration contains an older connection: point it at the existing intended PostgreSQL database, never a new empty replacement. Pin `LEXARBOR_IMAGE` to the accepted release. Image/readiness failures retain the existing warning behavior. Lexarbor does not use Consul.

SignaCore 侧由 `register-apps.sh` 注册/校验 `LEXARBOR` 应用（Confidential Code 客户端、PerApplication 受众、精确回调与 post-logout URI，禁用短信），凭据写入同一 0600 交接文件并由部署脚本注入容器环境。Lexarbor 管理端要求访问令牌含 `role=admin`，由 SignaCore bootstrap 管理员天然满足。**首次部署后**：打开 `http://<测试机>:5008/admin/auth/start`，经 SignaCore 托管登录进入 Lexarbor 管理端创建并导入词书——Lexarbor 镜像不随附任何词书数据，`/api/vocabulary-books/all` 返回空书单属正常。冒烟检查：`curl http://<测试机>:5008/health/ready` 返回 200；check `GET /api/vocabulary-books/all` with a `catalog` key on API-key-capable builds.

私网 HTTP 管理登录只用于隔离测试网络：SignaCore 0.1.16+ 对 http 与 https Redirect URI 在所有环境等效输入，Lexarbor 亦接受 `http://` 回调（无需任何 Testing 环境开关；历史 `LEXARBOR_HOSTED_LOGIN_HTTP_TEST_ORIGINS` 变量已移除，设置它会阻止启动）。**生产部署必须注册并使用 HTTPS 回调**，不得沿用测试机的私网 HTTP 回调；Keep port 5008 on the internal network. For API-key-capable Lexarbor, use an explicitly pinned image and follow the [Student key setup](https://github.com/philfanzhou/Studia/blob/main/docs/development/Deployment.md#lexarbor-business-api-keys).

Upgrade and backup: installations still using SQLite must first run Lexarbor `v0.2.0-rc.2` and complete its verified import before moving to a PostgreSQL-only image. This platform script does not perform that migration or delete old files. Preserve the same PostgreSQL database, the `/app/data` configuration and the Data Protection root key. Back up the database with PostgreSQL tools and protect the root-key backup separately; copying `/app/data` alone does not back up vocabulary data. A container rollback does not undo schema migrations: use a compatible image or an explicitly planned restore. Follow [Lexarbor Deployment.md](https://github.com/philfanzhou/Lexarbor/blob/main/docs/development/Deployment.md) for the migration and recovery procedure.

## Emenda caller authentication

Emenda is an external product ([ADR-0031](../adr/0031-retire-mistake-to-emenda.md)). It is deployed, upgraded and backed up from its own repository with `start.sh` ([Emenda deployment](https://github.com/philfanzhou/Emenda/blob/main/docs/development/Deployment.md)); this deployment script does not start, stop or upgrade it. Run Emenda's `start.sh` before the platform script; the platform script checks `EMENDA_READY_URL` (default `http://localhost:5007/health/ready`) and only warns when Emenda is not ready.

The Portals call Emenda with the caller key Emenda has configured for them. Provide it from deployment secrets as `MISTAKE_API_KEY` (an older environment that only sets `EMENDA_API_KEY` still works). The script refuses to start without it, before any container is stopped, and passes it to each Portal, which sends it to Emenda as `X-Emenda-Api-Key`. The Portal authorizes the end user or administrator at its own request boundary. Set `MistakeService:Url` to the Emenda origin in Consul.

`register-apps.sh` still registers Emenda's administration console (the `EMENDA` application) in SignaCore. Pass the resulting `IDENTITY_APP_ID_EMENDA` / `IDENTITY_APP_SECRET_EMENDA` and the callback to Emenda's `start.sh` as `EMENDA_ADMIN_CLIENT_ID`, `EMENDA_ADMIN_CLIENT_SECRET` and `EMENDA_ADMIN_REDIRECT_URI`.

## Container logs

Every container the deployment scripts start uses the `json-file` driver with rotation: application containers keep at most `CONTAINER_LOG_MAX_FILE` (default 3) files of `CONTAINER_LOG_MAX_SIZE` (default `20m`); the infrastructure scripts in `script/env-script` keep 3 × 50 MB. The setting applies when a container is created, so an existing container keeps its old setting until its script recreates it. `tests/deployment/test-emenda-external.py` checks that no starter omits it.

## 测试环境作业图片存储

测试环境 Student API 与 Emenda（原 Mistake 面）从各自配置读取 SeaweedFS 的实际测试凭据；`Oss:PublicBaseUrl` 应使用浏览器可访问的 `http://127.0.0.1:8001/oss`。User Portal 的 `/oss/` 反向代理必须保留请求 Host 中的端口，否则带签名的图片 URL 会因签名校验失败返回 403。SeaweedFS 测试身份还需要对 `ruoyu-study` 具备建桶所需的 Admin 权限。

## 关联入口

| 入口 | 用途 |
|------|------|
| [`PROJECT.md`](../../PROJECT.md) | 服务、端口和仓库结构事实索引 |
| [`docs/env/README.md`](../env/README.md) | 基础设施启动脚本 |
| [`tests/integration/docs/README.md`](../../tests/integration/docs/README.md) | .NET 集成测试基础设施 |
| [`tests/e2e/README.md`](../../tests/e2e/README.md) | 生产同构 E2E case |

## Upgrading from the retired services

When applying [ADR-0034](../adr/0034-retire-assistant-portal.md) to an existing installation, roll out the updated student and teacher portals and the mounted User Web proxy configuration. Verify a student-to-teacher round trip and HTTP 410 at the former public assistant URL. Stop the old `ruoyu-assistant-web` and `ruoyu-assistant-api` containers on their respective hosts and retire any separate public ingress, SignaCore assistant clients, callbacks and exchange trust. Keep the old database and its backup under the installation’s retention policy. Removing their declarations from the scripts does not change an existing host or identity provider.

Before running the current deployment script on a host that still has the retired `ruoyu-admin` or `ruoyu-mistake` container, stop it. Stopping the old Mistake instance frees port 5007 and prevents concurrent writes to the database taken over by Emenda. Use the Emenda origin for the Portals' `MistakeService:Url` and provide the caller API key through `MistakeService:ApiKey`. See [ADR-0030](../adr/0030-portal-hosted-administration.md) and [ADR-0031](../adr/0031-retire-mistake-to-emenda.md).
