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
| `reject_old_samples_max_age` | `168h` | 允许的最大样本"年龄"（7 天） |
| `volume_enabled` | `true` | 启用 `log_volume()` 之类的体积查询，Grafana Loki 数据源需要此能力才能展示日志量面板 |

### `analytics.reporting_enabled`

| 值 | 说明 |
|----|------|
| `false` | 关闭 Grafana Labs 上报 |

## 数据目录与权限

容器内 Loki 以 UID 10001 (`loki` user) 运行。`start.sh` 启动前会 `chown -R 10001:10001 data/`，否则容器内进程无写权限，flush 和 index 创建会失败但进程不一定立即报错（表现为后续查询丢数据）。

## 防火墙要求

`start.sh` 注释强调：宿主机防火墙对外屏蔽 3100 端口，仅 `ruoyu-net` 内网访问。Loki 不带认证（`auth_enabled: false`），公网暴露 3100 意味着任何人都能写入日志并消耗存储。

## 相关文档

- `README.md`（同级）— 启动、停止、验证
- `script/env-script/05-grafana/conf/provisioning/datasources/loki.yaml` — Grafana 数据源配置
- `src/services/QuantumZhou.Identity/docs/development/Configuration.md` — Identity 端 Loki URI 注入与连通性探活
