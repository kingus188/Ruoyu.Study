# 远程部署与生产同构测试指南

Deploy [Studia](https://github.com/philfanzhou/Studia) separately with the existing Student database and configuration. The platform checks `STUDIA_READY_URL` (default `http://localhost:5005/health`) before starting the Portals. The Portals use `StudentService:Url` for their internal calls.


Follow the [release and deployment policy](../release-and-deployment.md) first. A production-like test environment is still a test environment; this full rebuild is not approved for production use.

Use the [designated test server](../release-and-deployment.md#test-environment-destination). The paths, service ports and `192.168.55.10` addresses below describe the older environment; verify the actual deployment directory and service endpoints on the designated server before adapting or running these examples.

本指南面向已经准备好的 Debian 测试机。部署脚本负责 build/start；生产同构 E2E 只访问已经运行的服务，不启动 Mock、不清空数据库、不创建自定义 Docker 网络。

## 1. 前置检查

```bash
cd /mnt/data1/Ruoyu.Study
test -f PROJECT.md
docker info >/dev/null
df -h
docker ps
```

Confirm PostgreSQL, SeaweedFS, OpenSearch and Consul are available; Loki/Grafana are optional. Read back the host, repository status and exact authorized candidate commit. Preserve local changes and use that candidate; do not deploy an unreviewed branch tip via `git pull`.

## 2. 重建和启动

如需重建部署，使用仓库已有的 build/start 编排脚本：

```bash
cd /mnt/data1/Ruoyu.Study
export SIGNACORE_IMAGE=signacore:latest
export SIGNACORE_CONFIG_DIR=/srv/signacore/config
export SIGNACORE_DATA_DIR=/srv/signacore/data
# 管理员、Portal App 与 DocLibrary App 凭据从部署 secret 注入；bootstrap 文件由 SignaCore UI 管理。
bash docs/deploy-test/scripts/rebuild-and-test.sh --environment test
```

脚本会按依赖顺序停止业务容器、调用 `script/build-script/00-all.build.sh`、解析指定 SignaCore 镜像、等待 liveness/readiness、幂等校验四个 Portal App 与 DocLibrary App 及 Lexarbor App（外部依赖，见 [`README.md`](./README.md) 的「Lexarbor 部署」），再调用各服务的 `start.sh`。如果 SignaCore 仅 live 而未 ready，说明仍在 bootstrap 配置或首次应用设置阶段；脚本保留容器、停止下游启动，并要求配置完成后重跑。它不会运行 E2E；完整部署结束后服务应保持运行。

如果只更新单个服务，使用对应 build 脚本和服务目录中的 `start.sh`，不要复制临时脚本到 `/tmp`。

## 3. Historical 55.10 environment reference

The older runbook used `192.168.55.10`. This table is retained as a topology reference only; it is not the current designated server or a verified port map for it. Business calls use host ports and Consul configuration; E2E does not depend on container-name resolution.

| 服务 | 地址 |
|------|------|
| User Portal API | `http://192.168.55.10:5003` |
| Teacher Portal API | `http://192.168.55.10:5004` |
| Identity | `http://192.168.55.10:5002` |
| Student | `http://192.168.55.10:5005` |
| Emenda（外部依赖，GHCR 镜像；原 Mistake，ADR-0031） | `http://192.168.55.10:5007` |
| Lexarbor（外部依赖，GHCR 镜像） | `http://192.168.55.10:5008` |
| SeaweedFS S3 | `http://192.168.55.10:8333` |
| Consul | `http://192.168.55.10:8500` |
| Loki | `http://192.168.55.10:3100` |

先做只读健康检查：

```bash
for port in 5002 5003 5004 5005 5007 5008 8333 8500; do
  curl -sS -o /dev/null -w "192.168.55.10:$port -> %{http_code}\n" \
    --max-time 5 "http://192.168.55.10:$port/" || true
done
curl -sS --max-time 5 http://192.168.55.10:5008/health/ready || true
```

若某个服务失败，先查看对应容器状态和日志；不要为了测试创建 `ruoyu-net` 或临时 curl 容器。

## 4. 运行 E2E

Use the local accounts and protected credential files from [Portal test accounts](./three-portal-test-account.md). Follow the [shared test sign-in policy](./README.md#portal-sms-policy-command).

```bash
cd /mnt/data1/Ruoyu.Study
export E2E_BASE_URL=http://192.168.55.10
export E2E_CONSOLE_URL=https://<user-web-tls-origin>  # 可选，仅 case04
export E2E_CONSOLE_SESSION_FILE=/outside-repository/console-session.json
export E2E_CA_BUNDLE_FILE=/outside-repository/test-ca.crt  # 可选，入口为私有测试 CA 时
export E2E_STUDENT_PHONE='测试学生手机号'
bash tests/e2e/run.sh 04-admin-bind-student.py
```

管理端凭据不使用密码环境变量：仅 case04 需要，先在 `E2E_CONSOLE_URL` 的 `/console/` 以 SignaCore 管理员登录并按 [`tests/e2e/README.md`](../../tests/e2e/README.md) 导出受限会话夹具。

Select the textbook audio case separately with the owned fixture described in the [textbook audio deployment guide](./TextbookAudio.md).

## 5. 结果与排查

记录每个 case 的 PASS/FAIL、失败接口、容器状态和 Loki 相关日志。常用只读命令：

```bash
docker ps -a
docker logs --tail 100 <container>
curl -sS http://192.168.55.10:8500/v1/kv/config/ruoyu?recurse=true
curl -sS http://192.168.55.10:3100/ready
```

详细基础设施说明见 [`docs/env/README.md`](../env/README.md)，测试策略见 [`tests/e2e/README.md`](../../tests/e2e/README.md) 和 [`tests/integration/docs/testing-strategy.md`](../../tests/integration/docs/testing-strategy.md)。
