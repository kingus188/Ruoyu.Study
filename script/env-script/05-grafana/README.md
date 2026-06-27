# Grafana 部署

Grafana 单实例部署，作为 Loki 的可视化前端，提供日志查询面板。

## 部署模式：单实例

当前仓库只跑 1 个 Grafana 进程（容器名 `ruoyu-grafana`），不构成集群。所有 provisioning 文件通过宿主机目录 bind-mount 注入，**容器内 `/var/lib/grafana/provisioning` 完整挂载到 `script/env-script/05-grafana/conf/provisioning`**。

启动脚本：`script/env-script/05-grafana/start.sh`
配置目录：`script/env-script/05-grafana/conf/provisioning/`
数据目录：`script/env-script/05-grafana/data/`

## 启动与停止

```bash
# 启动
cd script/env-script/05-grafana
./start.sh

# 停止
docker stop ruoyu-grafana

# 重启（provisioning 文件改动需要重启才生效）
docker restart ruoyu-grafana
```

## 端口与访问

容器内 Grafana 监听 3000。宿主机通过 `docker run -p 3000:3000` 暴露。

| 入口 | 地址 | 凭据 |
|------|------|------|
| Web UI | `http://<host>:3000` | `admin` / `admin` |
| 默认 datasource | Loki（uid `loki`） | 自动配置 |

## 目录结构

```
script/env-script/05-grafana/
├── start.sh
├── conf/
│   └── provisioning/
│       ├── datasources/
│       │   └── loki.yaml        # Loki 数据源配置（uid: loki）
│       └── dashboards/
│           ├── dashboards.yaml  # dashboard provider 配置
│           └── services-logs.json  # 共享日志查询面板
└── data/                        # Grafana sqlite 数据库、缓存等
```

### provisioning 加载顺序

1. Grafana 启动时扫描 `${GF_PATHS_PROVISIONING}/datasources/` 下的 yaml → 注册数据源
2. 扫描 `${GF_PATHS_PROVISIONING}/dashboards/` 下的 yaml → 加载 dashboard provider
3. provider 按其 `options.path` 加载该目录下的所有 `.json` → 注册 dashboard

## Dashboard 设计原则

仓库只维护**一张通用日志 dashboard**（`services-logs.json`），不做"一个服务一个 dashboard"。

- 顶部一个 `service` 变量（query Loki `label_values(service)`），自动列出所有已推送过日志的服务名
- 单一 panel，LogQL `=~` 匹配所选 service
- 新增服务：只要对应服务在 Serilog 里加 `service=<名>` label 并 push 到 Loki，**dashboard 下拉自动多一项，无需改 JSON**

详见 `Configuration.md` 的 dashboard 章节。

## 与 Loki 的连接

Grafana → Loki 通过 `http://host.docker.internal:3100` 访问。`start.sh` 加了 `--add-host=host.docker.internal:host-gateway` 兼容 Linux Docker（Mac/Windows Docker Desktop 天然支持此 host 名）。

> 若 Loki 跑在另一台机器，编辑 `conf/provisioning/datasources/loki.yaml` 把 url 改成 `http://<loki-host>:3100` 并重启 Grafana。

## 防火墙要求

`start.sh` 注释强调：宿主机防火墙对外按需开放 3000。Grafana 默认 `admin/admin`，公网暴露前必须改密码或反向代理鉴权。
