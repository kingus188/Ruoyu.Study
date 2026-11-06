# 远程部署与生产同构测试指南

本指南面向已经准备好的 Debian 测试机。部署脚本负责 build/start；生产同构 E2E 只访问已经运行的服务，不启动 Mock、不清空数据库、不创建自定义 Docker 网络。

## 1. 前置检查

```bash
cd /mnt/data1/Ruoyu.Study
test -f PROJECT.md
docker info >/dev/null
df -h
docker ps
```

确认基础设施已经运行：PostgreSQL、SeaweedFS、OpenSearch、Consul；Loki/Grafana 按需要运行。确认 `git status` 中没有需要保留的本地修改后，再执行 `git pull`。

## 2. 重建和启动

如需重建部署，使用仓库已有的 build/start 编排脚本：

```bash
cd /mnt/data1/Ruoyu.Study
export SIGNACORE_IMAGE=signacore:latest
export SIGNACORE_CONFIG_DIR=/srv/signacore/config
export SIGNACORE_DATA_DIR=/srv/signacore/data
# 管理员、Portal App 与 DocLibrary App 凭据从部署 secret 注入；bootstrap 文件由 SignaCore UI 管理。
bash docs/deploy-test/scripts/rebuild-and-test.sh
```

脚本会按依赖顺序停止业务容器、调用 `script/build-script/00-all.build.sh`、解析指定 SignaCore 镜像、等待 liveness/readiness、幂等校验四个 Portal App 与 DocLibrary App 及 Lexarbor App（外部依赖，见 [`README.md`](./README.md) 的「Lexarbor 部署」），再调用各服务的 `start.sh`。如果 SignaCore 仅 live 而未 ready，说明仍在 bootstrap 配置或首次应用设置阶段；脚本保留容器、停止下游启动，并要求配置完成后重跑。它不会运行 E2E；完整部署结束后服务应保持运行。

如果只更新单个服务，使用对应 build 脚本和服务目录中的 `start.sh`，不要复制临时脚本到 `/tmp`。

## 3. 55.10 测试环境入口

当前生产同构测试机为 `192.168.55.10`。业务调用通过宿主机端口和 Consul 配置完成，E2E 不依赖容器名解析：

| 服务 | 地址 |
|------|------|
| Admin Portal（外部部署，GHCR 镜像） | `http://192.168.55.10:5020` |
| User Portal API | `http://192.168.55.10:5003` |
| Teacher Portal API | `http://192.168.55.10:5004` |
| Identity | `http://192.168.55.10:5002` |
| Student | `http://192.168.55.10:5005` |
| Mistake | `http://192.168.55.10:5007` |
| Lexarbor（外部依赖，GHCR 镜像） | `http://192.168.55.10:5008` |
| SeaweedFS S3 | `http://192.168.55.10:8333` |
| Consul | `http://192.168.55.10:8500` |
| Loki | `http://192.168.55.10:3100` |

先做只读健康检查：

```bash
for port in 5002 5003 5004 5005 5007 5008 5020 8333 8500; do
  curl -sS -o /dev/null -w "192.168.55.10:$port -> %{http_code}\n" \
    --max-time 5 "http://192.168.55.10:$port/" || true
done
curl -sS --max-time 5 http://192.168.55.10:5008/health/ready || true
```

若某个服务失败，先查看对应容器状态和日志；不要为了测试创建 `ruoyu-net` 或临时 curl 容器。

## 4. 运行 E2E

测试账号由执行者临时提供，不写入仓库。旁路码默认是 `666666`，只有测试环境可以启用。

```bash
cd /mnt/data1/Ruoyu.Study
export E2E_BASE_URL=http://192.168.55.10
export E2E_CONSOLE_URL=https://<user-web-tls-origin>  # 可选，仅 case04
export E2E_CONSOLE_SESSION_FILE=/outside-repository/console-session.json
export E2E_CA_BUNDLE_FILE=/outside-repository/test-ca.crt  # 可选，入口为私有测试 CA 时
export E2E_STUDENT_PHONE='测试学生手机号'
export E2E_TEACHER_PHONE='测试教师手机号'
bash tests/e2e/run.sh
```

管理端凭据不使用密码环境变量：仅 case04 需要，先在 `E2E_CONSOLE_URL` 的 `/console/` 以 SignaCore 管理员登录并按 [`tests/e2e/README.md`](../../tests/e2e/README.md) 导出受限会话夹具。

单独运行一个 case：

```bash
python3 tests/e2e/cases/01-upload-worker-approve.py
python3 tests/e2e/cases/02-upload-worker-reject.py
python3 tests/e2e/cases/03-multi-image-review.py
python3 tests/e2e/cases/04-admin-bind-student.py
```

每个 case 只清理自己创建的错题、上传记录和学生；使用已有学生时不会删除该学生及其既有记录。测试期间不要在前端同时操作同一测试账号。

## 5. 结果与排查

记录每个 case 的 PASS/FAIL、失败接口、容器状态和 Loki 相关日志。常用只读命令：

```bash
docker ps -a
docker logs --tail 100 <container>
curl -sS http://192.168.55.10:8500/v1/kv/config/ruoyu?recurse=true
curl -sS http://192.168.55.10:3100/ready
```

详细基础设施说明见 [`docs/env/README.md`](../env/README.md)，测试策略见 [`tests/e2e/README.md`](../../tests/e2e/README.md) 和 [`tests/integration/docs/testing-strategy.md`](../../tests/integration/docs/testing-strategy.md)。
