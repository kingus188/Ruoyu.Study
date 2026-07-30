# Loki 配置参考 (Configuration)

> Loki 3.7.2 单实例部署。**本仓库仅运行 1 个 Loki 进程**，所有 ring/replication 相关键必须围绕"单副本"设置，否则 distributor 写入和 querier 查询会失败。

## 部署关键约束

### `replication_factor: 1`（必填）

Loki 3.x 在 distributor 写入、querier 查询时都会检查 ingester ring 的"健康副本数"。如果不显式配置，会使用默认值 3。单实例部署下必须显式设为 1。

**错误表现**：

| 端点 | 错误 | 含义 |
|------|------|------|
| `POST /loki/api/v1/push` | `at least 2 live replicas required, could only find 1` | distributor 拒绝写入 |
| `GET /loki/api/v1/labels` | 持续超时 / `too many unhealthy instances in the ring` | querier 找不到足够多健康 ingester |

**配置位置**：

```yaml
# 顶层 common 段，作用于 distributor 和 ingester
common:
  replication_factor: 1
  instance_addr: 127.0.0.1   # 单实例固定 loopback
  ring:
    kvstore:
      store: inmemory        # 单实例无需 etcd/consul
```

> **历史坑**：本仓库在 2026-06-27 修复了 `replication_factor` 缺失的问题（commit 待提交）。修复前 `/ready` 返回 200 但 `/loki/api/v1/push` 持续 500，`/loki/api/v1/labels` 持续超时。

## 完整配置项

### `auth_enabled`

| 值 | 说明 |
|----|------|
| `false` | 单租户，无认证。`/loki/api/v1/push` 无需 X-Scope-OrgID 头 |

### `server`

| 键 | 值 | 说明 |
|----|----|------|
| `http_listen_port` | `3100` | HTTP 接收（push）/查询（query/range/series/labels） |
| `grpc_listen_port` | `9096` | 组件间 gRPC（distributor → ingester、querier → ingester） |

### `common`

| 键 | 值 | 说明 |
|----|----|------|
| `instance_addr` | `127.0.0.1` | ring 注册地址。单实例固定 loopback |
| `path_prefix` | `/loki` | 容器内工作目录，与 `start.sh` 的 volume 挂载点对应 |
| `storage.filesystem.chunks_directory` | `/loki/chunks` | 已 flush 的 chunk 存储 |
| `storage.filesystem.rules_directory` | `/loki/rules` | recording/alerting 规则 |
| `replication_factor` | `1` | **单实例必须显式设为 1**，否则 push/query 失败 |
| `ring.kvstore.store` | `inmemory` | 单实例无需 etcd/consul |

### `schema_config`

| 键 | 值 | 说明 |
|----|----|------|
| `configs[0].from` | `2020-10-24` | 起始版本时间 |
| `configs[0].store` | `tsdb` | index 存储引擎 |
| `configs[0].object_store` | `filesystem` | chunk 对象存储 |
| `configs[0].schema` | `v13` | Loki 13 版 schema |
| `configs[0].index.prefix` | `index_` | index 文件前缀 |
| `configs[0].index.period` | `24h` | 每天一份 index |

### `storage_config`

| 键 | 值 | 说明 |
|----|----|------|
| `filesystem.directory` | `/loki/storage` | filesystem store 根目录 |
| `tsdb_shipper.active_index_directory` | `/loki/tsdb-index` | tsdb 单文件 index 目录 |
| `tsdb_shipper.cache_location` | `/loki/tsdb-cache` | tsdb index 缓存 |

### `limits_config`

| 键 | 值 | 说明 |
|----|----|------|
| `reject_old_samples` | `true` | 拒绝超出 max_age 的旧样本（防乱序写入） |
| `reject_old_samples_max_age` | `168h` | 允许的最大样本"年龄"（7 天）——仅控制写入端拒绝旧样本，**不是保留期** |
| `retention_period` | `168h` | **保留期**：超过 7 天的日志由 compactor 自动删除。未配置则永久保留 |
| `volume_enabled` | `true` | 启用 `log_volume()` 之类的体积查询，Grafana Loki 数据源需要此能力才能展示日志量面板 |

> **保留期与 reject_old_samples_max_age 的区别**：
> - `reject_old_samples_max_age` 作用于写入端：拒绝"比当前时间老于 N 小时"的样本（防乱序/补写）。
> - `retention_period` 作用于存储端：compactor 周期性扫描，删除"超过 N 小时"的 chunk/index。
> 两者都配 `168h` 才能实现"7 天后自动删除，同时不接收 7 天前的补写"。

### `compactor`

Loki 3.x TSDB schema 的保留期删除由 compactor 组件执行。**不配置 compactor 即使设了 `retention_period` 也不会删除任何数据**。

| 键 | 值 | 说明 |
|----|----|------|
| `working_directory` | `/loki/compactor` | compactor 状态与临时文件目录 |
| `compaction_interval` | `10m` | 压缩 + 保留期扫描周期 |
| `retention_enabled` | `true` | **必填**：开启保留期删除逻辑 |
| `retention_delete_delay` | `2h` | 标记删除后延迟删除，便于回滚/排查 |
| `retention_delete_worker_count` | `150` | 并发删除 worker 数 |
| `delete_request_store` | `filesystem` | 单实例用本地文件系统存储删除请求 |

> **单实例注意**：compactor 与 distributor/ingester/querier 跑在同一进程，无需独立部署。`delete_request_store: filesystem` 单实例够用，多实例需对象存储。

### `analytics.reporting_enabled`

| 值 | 说明 |
|----|------|
| `false` | 关闭 Grafana Labs 上报 |

## 数据目录与权限

容器内 Loki 以 UID 10001 (`loki` user) 运行。`start.sh` 启动前会 `chown -R 10001:10001 data/`，否则容器内进程无写权限，flush 和 index 创建会失败但进程不一定立即报错（表现为后续查询丢数据）。

## 防火墙要求

`start.sh` 注释强调：宿主机防火墙对外屏蔽 3100 端口，仅 `ruoyu-net` 内网访问。Loki 不带认证（`auth_enabled: false`），公网暴露 3100 意味着任何人都能写入日志并消耗存储。

### Linux + UFW + Docker 跨容器访问坑

`05-grafana` 容器的 Loki 数据源 URL 是 `http://host.docker.internal:3100`，通过 `start.sh` 的 `--add-host=host.docker.internal:host-gateway` 让容器把该域名解析为 docker bridge 网关 IP（默认 `172.17.0.1`）。

**问题**：即便 Loki 监听 `0.0.0.0:3100`、外网访问正常，**Grafana 容器走 `host.docker.internal:3100` 仍可能被 UFW 阻断**——因为连接源是 docker bridge 内的容器 IP（172.17.0.0/16），UFW 的 FORWARD 链默认 DROP，外部测试 `<host>:3100` 走的是 INPUT 链（默认放行局域网），两套路径表现不一样。

**症状**：直接 `curl http://<host>:3100/ready` 200；Grafana dashboard 变量查询报 `plugin.requestFailureError` 500；dashboard 加载后 React 抛 `TypeError: Cannot read properties of undefined (reading 'keys')`（变量查询失败，组件拿不到 `data`）。

**验证方法**（从 Grafana 容器内部直接测连通性）：

```bash
docker exec ruoyu-grafana wget -qO- http://host.docker.internal:3100/ready
# 期望：输出 "ready"
```

`wget` 不通就确认是网络问题；`wget` 通但 dashboard 还报错则继续看下面。

**修法**（按推荐顺序）：

```bash
# A. 精确放行 docker bridge 子网到 Loki 端口（推荐）
sudo ufw allow from 172.17.0.0/16 to any port 3100 proto tcp

# B. 放开 docker bridge 接口（更宽，docker 容器可访问主机所有端口）
sudo ufw allow in on docker0

# C. 终极：改 UFW 的 FORWARD 默认策略（影响所有 docker 流量）
# 编辑 /etc/default/ufw：DEFAULT_FORWARD_POLICY="ACCEPT"
# 然后 sudo ufw reload
```

**注意**：

- `172.17.0.0/16` 是默认 docker bridge 子网。如果 docker daemon 改了 `bip`（如 `bip=192.168.99.1/24`），实际子网不同，用 `ip -4 addr show docker0` 查实际网段。
- 修完 UFW 务必 `sudo ufw reload`，必要时 `docker restart ruoyu-grafana` 让容器清掉旧 TCP 连接。
- 这条规则同样适用于 Loki 容器→ Identity 服务（5001/5002）、Grafana → Prometheus 等所有走 `host.docker.internal` 的跨容器访问。

## 相关文档

- `README.md`（同级）— 启动、停止、验证
- `script/env-script/05-grafana/conf/provisioning/datasources/loki.yaml` — Grafana 数据源配置
- [QuantumZhou.Identity Configuration](https://github.com/philfanzhou/QuantumZhou.Identity/blob/main/docs/development/Configuration.md) — Identity 端 Loki URI 注入与连通性探活
