# 部署脚本说明

Follow the [release and deployment policy](../../release-and-deployment.md). Full rebuilds require an explicitly identified test host and interrupt the business stack. They are not production releases.

The [designated SSH destination](../../release-and-deployment.md#test-environment-destination) is authoritative. Verify the deployment directory and service endpoints there before using the older path and address examples below.

这里的脚本只负责在 Debian 目标机上重建镜像、启动服务和注册门户应用，不承载生产同构 E2E。跨服务业务验证统一放在 [`tests/e2e/`](../../../tests/e2e/)。

## 部署

```bash
cd /mnt/data1/Ruoyu.Study
export SIGNACORE_IMAGE=signacore:latest
export SIGNACORE_CONFIG_DIR=/srv/signacore/config
export SIGNACORE_DATA_DIR=/srv/signacore/data
# SignaCore 管理员凭据、四个 Portal App 与 DocLibrary（现外部仓库 Doctheca，ADR-0012）App
# 凭据及 Lexarbor App 凭据（IKKT4R，见 ../README.md「Lexarbor 部署」）从部署 secret 注入。
bash docs/deploy-test/scripts/rebuild-and-test.sh --environment test
```

脚本会检查 Docker 和基础设施，调用现有的 `00-all.build.sh`，解析指定 SignaCore 镜像并以读写方式挂载持久化 config 目录。它先等待 `/health/live`，再等待 `/health/ready`；首次配置或应用设置未完成时保留容器并以状态 2 停止，不启动身份依赖服务。配置完成后重跑脚本，才会校验应用并调用各服务的 `start.sh`。它不会运行 E2E、清空共享数据库，也不会为 E2E 创建 Docker 网络。

## 脚本清单

| 脚本 | 作用 |
|------|------|
| [start-oidc-tls-proxy.sh](./start-oidc-tls-proxy.sh) | Isolated Identity TLS ingress with an optional OIDC callback listener. See the [operations guide](../OIDC-TLS.md). |
| [rebuild-and-test.sh](./rebuild-and-test.sh) | 重建镜像并按依赖顺序启动业务服务（含外部依赖 StructaDoc、Lexarbor、Emenda 的单容器部署；Ruoyu.Admin 已停用不再部署） |
| [register-apps.sh](./register-apps.sh) | 幂等校验 User/Teacher/Assistant/DocLibrary/Lexarbor/Emenda 六个 SignaCore App 与已配置回调的 Portal 管理端 App、回调、短信策略和 audience 策略（已停用的 Ruoyu.Admin `ADMIN` 应用不再校验或交接，ADR-0030）；PerApplication 应用按固定顺序收敛 OIDC 客户端。创建必须显式授权。其中 DocLibrary App 供已迁出的外部仓库 Doctheca（ADR-0012）在测试环境登录使用；Lexarbor App（IKKT4R，Confidential Code 客户端、PerApplication 受众、精确回调）供外部依赖 Lexarbor 的管理端托管登录使用；Emenda App（ADR-0031，同构）供其管理台托管登录使用，见 [../README.md](../README.md) |

部署完成后，配置测试账号并运行 E2E：

```bash
export E2E_BASE_URL=http://192.168.55.10
export E2E_CONSOLE_URL=https://<user-web-tls-origin>  # 可选，仅 case04
export E2E_CONSOLE_SESSION_FILE=/outside-repository/console-session.json
export E2E_CA_BUNDLE_FILE=/outside-repository/test-ca.crt  # 可选，入口为私有测试 CA 时
export E2E_STUDENT_PHONE='...'
bash tests/e2e/run.sh 04-admin-bind-student.py
```

管理端凭据不使用密码环境变量：仅 case04 需要，先在 `E2E_CONSOLE_URL` 的 `/console/` 以 SignaCore 管理员登录并按 [`tests/e2e/README.md`](../../../tests/e2e/README.md) 导出受限会话夹具。

## 从开发机调用

脚本应在目标机仓库目录内执行：

```bash
ssh <user>@<test-ip> "cd /mnt/data1/Ruoyu.Study && bash docs/deploy-test/scripts/rebuild-and-test.sh --environment test"
```

Verify the test destination and exact candidate commit before this command; it does not select a candidate. Do not copy the script to `/tmp`: it relies on repository-relative paths. Never store passwords, tokens or AppSecrets in the repository.
