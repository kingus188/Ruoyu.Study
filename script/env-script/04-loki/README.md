# Loki 部署

Grafana Loki 单实例部署，用于接收 Serilog 等日志框架推送的日志条目，供 Grafana 查询。

## 部署模式：单实例

当前仓库**只部署 1 个 Loki 进程**（容器名 `ruoyu-loki`），不构成集群。这意味着配置必须显式指定 `replication_factor: 1`，否则 Loki 3.x 的 distributor 和 querier 会按"至少需要 N 个副本"的内置默认值（通常是 3）拒绝工作。

启动脚本：`script/env-script/04-loki/start.sh`
配置文件：`script/env-script/04-loki/conf/loki-config.yaml`
数据目录：`script/env-script/04-loki/data/`

## 启动与停止

```bash
# 启动
cd script/env-script/04-loki
./start.sh

# 停止
docker stop ruoyu-loki

# 重启
docker restart ruoyu-loki
```

## 端口与端口暴露

容器内监听 `3100`（HTTP 接收/查询）和 `9096`（gRPC，组件间通信）。
宿主机通过 `docker run -p 3100:3100` 暴露 3100。`start.sh` 注释强调：**确保防火墙对外屏蔽 3100**，仅在 `ruoyu-net` 内网或受控环境内访问。

## 健康验证

启动后运行以下命令确认服务功能正常（仅 `/ready` 200 不代表能写入/查询，必须三个都过）：

```bash
# 1. 进程级（TCP 监听）
curl -s http://<host>:3100/ready
# 预期：200 OK，body "ready"

# 2. 写入端点（distributor + ring）
curl -s -X POST -H "Content-Type: application/json" \
  --data '{"streams":[{"stream":{"job":"smoketest"},"values":[["'$(date +%s%N)'","ok"]]}]}' \
  http://<host>:3100/loki/api/v1/push
# 预期：204 No Content

# 3. 查询端点（querier + ingester ring）
curl -s http://<host>:3100/loki/api/v1/labels
# 预期：200 OK + JSON
```

如果步骤 2 返回 `at least N live replicas required, could only find 1` 或步骤 3 报 `too many unhealthy instances in the ring`，说明 `replication_factor` 没有正确设为 1。详见 `Configuration.md`。

## 与 Identity 服务的连接

Identity 服务通过 Serilog 的 GrafanaLoki Sink 推送日志。地址通过环境变量 `LOKI_URI` 注入（详见独立仓库的 [Configuration](https://github.com/philfanzhou/QuantumZhou.Identity/blob/main/docs/development/Configuration.md)）。Identity 启动时会做一次连通性探活（HTTP `/ready` + push smoke test），失败仅记录警告，不阻塞服务启动。

## 跨容器访问的防火墙坑

Grafana 容器通过 `host.docker.internal:3100` 访问 Loki，**Linux + UFW 默认会阻断这条路径**（直接 `curl <host>:3100` 测不出来）。详细症状、验证方法、修法见 `Configuration.md` 的"Linux + UFW + Docker 跨容器访问坑"小节。
