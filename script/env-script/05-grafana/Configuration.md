# Grafana 配置参考 (Configuration)

> Grafana 12.0.0 单实例部署。**所有配置通过 provisioning 目录热加载到容器内**，改 yaml/json 后需要 `docker restart ruoyu-grafana` 生效。

## 部署关键约束

### Loki 数据源 `uid: loki`（必填）

Dashboard 面板和模板变量通过 `datasource.uid: "loki"` 直接引用数据源，**不依赖"模板变量选 datasource"的间接方式**。后者在 Grafana 12 的校验更严，首次加载时若变量未解析到合法 datasource，panel 会拿不到数据源导致整张表空白。

**配置位置**：

```yaml
# conf/provisioning/datasources/loki.yaml
datasources:
  - name: Loki
    type: loki
    uid: loki              # 固定 UID，dashboard 直接引用
    access: proxy
    url: http://host.docker.internal:3100
    isDefault: true
    editable: true
```

> **历史坑**：本仓库 2026-06-27 修复了 `uid` 缺失 + 模板变量引用 datasource 的组合问题（commit 待提交）。修复前 `identity-logs.json` 7 个 panel 在 Grafana 12 上全部空白。

## 文件清单

### `datasources/loki.yaml`

| 键 | 值 | 说明 |
|----|----|------|
| `name` | `Loki` | Grafana UI 中显示名 |
| `type` | `loki` | datasource 类型 |
| `uid` | `loki` | **固定 UID**，dashboard 引用此值 |
| `access` | `proxy` | 由 Grafana 代理转发请求到 Loki |
| `url` | `http://host.docker.internal:3100` | Loki 接收端点；跨机部署改成实际地址 |
| `isDefault` | `true` | Explore 默认选中 |
| `editable` | `true` | UI 可编辑（保留调试灵活性） |

### `dashboards/dashboards.yaml`

| 键 | 值 | 说明 |
|----|----|------|
| `providers[0].name` | `ruoyu-default` | provider 标识 |
| `providers[0].orgId` | `1` | 默认 org |
| `providers[0].folder` | `Ruoyu` | dashboard 在 UI 中的归属文件夹 |
| `providers[0].type` | `file` | 从本地文件加载 |
| `providers[0].disableDeletion` | `false` | 允许 UI 删除（避免孤儿 dashboard） |
| `providers[0].editable` | `true` | 允许 UI 编辑 |
| `providers[0].options.path` | `/var/lib/grafana/provisioning/dashboards` | 容器内扫描路径，与 bind-mount 对应 |
| `providers[0].options.foldersFromFilesStructure` | `false` | 不用文件目录结构生成文件夹 |

### `dashboards/services-logs.json`

唯一共享 dashboard，`uid: ruoyu-services-logs`。

**结构**：

| 元素 | 说明 |
|------|------|
| `panels[0].type` | `logs` |
| `panels[0].datasource` | `{ type: "loki", uid: "loki" }` 直接引用，**不通过模板变量** |
| `panels[0].title` | `$service` — 自动跟变量当前值变 |
| `panels[0].targets[0].expr` | `{service=~"$service"}` |
| `templating.list[0].name` | `service` |
| `templating.list[0].type` | `query` |
| `templating.list[0].datasource` | `{ type: "loki", uid: "loki" }` |
| `templating.list[0].query` | `label_values(service)` — 列出 Loki 实际索引过的所有 service 名 |
| `templating.list[0].refresh` | `2`（dashboard 加载时刷新变量） |
| `templating.list[0].includeAll` | `true` |
| `templating.list[0].multi` | `true` |
| `templating.list[0].allValue` | `.*` — "All" 选中时展开为匹配所有 service 的正则 |
| `time.from` / `time.to` | `now-1h` / `now` |
| `refresh` | `30s` |

**QueryType 与 LogQL 兼容性**：

- `targets[0].queryType: "range"` — Loki 3.x 取日志内容（log query）必须用 range query，不能用 instant query（`/loki/api/v1/query`）。Grafana 在 queryType=range 时调用 `/loki/api/v1/query_range`，符合 Loki 3.x 要求。
- 纯 metric query（如 `count_over_time`）可用 instant，但本面板只查日志，统一用 range 即可。

**变量查询的时间窗陷阱**：

`label_values(service)` 类查询在 Loki **没有匹配 chunk 的时间窗内**返回 `{"status":"success"}`（**无 `data` 字段**），Grafana 前端 React 组件读取 `data.keys` 时抛 `TypeError: Cannot read properties of undefined (reading 'keys')`，整张 dashboard 加载失败。

复现条件：dashboard 默认时间窗内 Loki 没有该 label 的数据（例如服务刚启动还没推日志、或上次启动是几小时前）。`/ready` 200、push 路径正常、datasource 探活都 OK，但 dashboard 一打开就崩。

防范（已在本 dashboard 内置）：

| 措施 | 位置 | 作用 |
|------|------|------|
| 变量 `timeRange: now-24h` | `templating.list[0].timeRange` | 变量查询**独立于 dashboard 时间窗**，24h 窗口基本保证有数据 |
| dashboard 默认 `time: now-6h` | 顶层 `time` | 比 1h 默认更宽松，日常使用不容易撞空窗 |
| 变量 `refresh: 2` | `templating.list[0].refresh` | dashboard 加载时刷新变量，新服务可即时出现 |

> 如果看到 dashboard 报 `Cannot read properties of undefined (reading 'keys')`，第一时间扩 dashboard 时间窗或变量 `timeRange`，而不是去查网络/datasource（那些会报 5xx，不会报 React TypeError）。

**Loki 3.x allValue 选 All 的正则限制**：

变量 `allValue` 选 All 时会展开到 panel query 里。Loki 3.x **拒绝"空兼容"正则**（`=~".*"`），会报：

```
parse error: queries require at least one regexp or equality matcher that 
does not have an empty-compatible value. For instance, app=~".*" does not 
meet this requirement, but app=~".+" will
```

错误表现：选具体服务 OK，**选 All dashboard 报 query parse error 或白屏**（取决于 client 处理）。

修法：`allValue` 用 `".+"`（至少一个字符）而非 `".*"`。本 dashboard 已用 `allValue: ".+"`。

```jsonc
{
  "allValue": ".+",   // ✅ Loki 3.x 兼容
  // "allValue": ".*" // ❌ Loki 3.x 拒，empty-compatible
}
```

> 这条只影响 `includeAll: true` + `multi: true` 的变量。普通 `=~"具体值"` 不受影响。

## 数据目录与权限

容器内 Grafana 以 UID 472 (`grafana` user) 运行。`start.sh` 启动前会 `chown -R 472:472 data/`，否则 sqlite 写不进去，admin 密码、session、用户偏好等非 provisioning 配置无法持久化。

## 凭据

- 默认 admin 凭据 `admin/admin` 在 `start.sh` 通过 `GF_SECURITY_ADMIN_USER` / `GF_SECURITY_ADMIN_PASSWORD` 注入
- 首次登录后 Grafana 会要求改密码（公网部署必须改）
- 开发/内网部署可保留默认

## 与 Loki 部署的关系

- Loki 单实例部署详见 `script/env-script/04-loki/Configuration.md`
- Identity 服务启动时通过 Serilog GrafanaLoki Sink 推送日志，service label 固定为 `QuantumZhou.Identity`（其他服务用对应名）
- 详见独立仓库的 [QuantumZhou.Identity Configuration](https://github.com/philfanzhou/QuantumZhou.Identity/blob/main/docs/development/Configuration.md)

## 相关文档

- `README.md`（同级）— 启动、停止、目录结构
- `script/env-script/04-loki/Configuration.md` — Loki 配置
