# 部署与运维

## 构建与部署

- Dockerfile：`src/Host/Dockerfile`
- 部署脚本：`start.sh`

## 配置项

### 配置加载策略

Student 服务采用 Consul KV 作为共享基础设施配置源，与 Doctheca（原 DocLibrary，已迁出，ADR-0012）/ Homework 服务保持一致。启动时通过 `AddRuoyuConsulConfiguration` 从 Consul 加载 PostgreSQL 连接信息、OSS 配置等共享参数；`start.sh` 仅传递 Consul 地址和服务标识（数据库名），不再硬编码连接串或凭证。

Student 可部署在独立的局域网宿主机。调用方通过 Consul `config/ruoyu/service-endpoints.json` 中的 `StudentService:Url` 访问其 host 映射端口，不依赖 Docker 容器名解析。

> **HTTP 监听端口固定为 5005**：硬编码在 `Program.cs` 的 `ConfigureKestrel` 中，不通过配置键 `Endpoints:Http` 读取，启动脚本也不再注入 `Endpoints__Http` 环境变量。host 端口映射通过 `start.sh` 的 `Port` 变量控制（`-p ${Port}:5005`）。

启动顺序：
1. 从 `appsettings.json` 读取 Consul 连接参数（Host/Port/Token 等）
2. 从 Consul KV `config/ruoyu/` 前缀加载共享配置
3. 使用 `SharedPostgreSqlConnectionStringFactory` 组装连接串
4. 环境变量优先级高于 Consul（用于临时覆盖）

### Consul 配置节

```json
{
  "Consul": {
    "Host": "192.168.100.10",
    "Port": 8500,
    "ServiceName": "Ruoyu.Study.Student",
    "KvPrefix": "config/ruoyu",
    "TimeoutMs": 3000,
    "RetryCount": 3,
    "EnableCache": true,
    "CacheDirectory": "./data/consul"
  }
}
```

### 从 Consul 获取的共享配置

| 配置键 | 说明 |
|--------|------|
| `PostgreSql:Host` | PostgreSQL 主机地址 |
| `PostgreSql:Port` | PostgreSQL 端口 |
| `PostgreSql:Username` | PostgreSQL 用户名 |
| `PostgreSql:Password` | PostgreSQL 密码 |
| `Oss:InternalEndpoint` | 后端实际连接的 S3/SeaweedFS 地址（`host:port`） |
| `Oss:InternalSecure` | 内部 S3 连接是否使用 HTTPS |
| `Oss:AccessKey` | OSS Access Key |
| `Oss:SecretKey` | OSS Secret Key |
| `Oss:BucketName` | OSS Bucket 名 |
| `Oss:PublicBaseUrl` | OSS 预签名公共基础 URL（当前为 `https://ry.zhoufan.asia/oss`） |

### 服务本地配置

| 配置键 | 说明 | 来源 |
|--------|------|------|
| `Database:Name` | 数据库名（`ruoyu_study_student`） | 环境变量 / appsettings.json |
| `ConnectionStrings:StudentDb` | 连接串兜底（开发环境） | appsettings.json |
| `FingerprintCleanup` | 指纹清理配置 | appsettings.json |

> HTTP 监听端口固定为 5005，不再通过 `Endpoints:Http` 配置。

### 启动脚本与跨主机地址

| 变量 | 默认值 | 说明 |
|------|--------|------|
| `CONSUL_HTTP_ADDR` | `192.168.100.10:8500` | Consul HTTP API 地址；仓库值是示例内网地址，部署时替换为实际地址 |
| `CONSUL_TOKEN` | （空） | Consul ACL token（启用 ACL 时必需） |
| `Database__Name` | `ruoyu_study_student` | Student 数据库名 |
| `Port` | `5005` | host 端口映射 |

`start.sh` 使用 Docker 默认 bridge 网络，不再创建或加入 `ruoyu-net`，也不再通过 `host.docker.internal` 访问 Consul。部署时必须保证容器能访问 `CONSUL_HTTP_ADDR`、Consul 中的 PostgreSQL 地址和 `Oss:InternalEndpoint`。

调用方使用以下共享配置：

```json
{
  "StudentService": {
    "Url": "http://192.168.100.10:5005"
  }
}
```

仓库地址仅为示例。Consul 初始化脚本使用 `cas=0`，修改 seed JSON 不会覆盖已有实时 KV；迁移时必须同时更新 live KV。Mistake、User Portal API、Teacher Portal API、Admin Portal API 和 Assistant Portal API 在启动时读取该配置，更新 live KV 后需要逐个重启并检查。

部署后的冒烟检查应在 Student 目标宿主机上通过 host 映射端口访问，默认地址为 `http://127.0.0.1:5005/health`；跨服务业务验证见 [`docs/deploy-test/`](../../../../../docs/deploy-test/README.md)。

### 服务端口

| 端口 | 协议 | 用途 |
|------|------|------|
| 5005（容器内固定） | HTTP | 学生服务唯一端口（gRPC 已下线） |
| host 映射端口 | — | host 访问容器服务的映射端口（`start.sh` 的 `Port` 变量，`-p ${Port}:5005`） |

> 协议策略遵循 [ADR-001](../overview/ADR-001-student-webapi-only.md)：WebAPI-Only，gRPC 端口 5005 已于 2026-07-12 转为 HTTP。

### 指纹清理配置

```json
{
  "FingerprintCleanup": {
    "IntervalHours": 6,
    "CompletedRetentionDays": 30,
    "FailedRetentionDays": 7,
    "ReturnedRetentionDays": 30,
    "StalePendingRetentionDays": 7,
    "BatchSize": 500
  }
}
```

## 健康检查

- `GET /`：返回服务状态字符串。
- `GET /health`：执行包含 PostgreSQL 的健康检查，成功时返回 `Healthy`。
- 跨主机切换后，应从每个调用方宿主机或其 Docker 网络访问 `http://<student-host>:5005/health`。

## 数据库备份与恢复

部署 Processing 游标读取时，先备份 Student 数据库并发布 Student（其启动过程应用 `AddProcessingScanFence` 迁移），核验 `/api/uploads/processing/scan` 成功后再发布 Mistake。反序期间 Mistake 轮询会显式记录读取失败并在下一轮重试，不能自动退回旧 offset 分页。旧 Mistake 仍可调用保留的 `/api/uploads/processing`。迁移不会删除已有上传记录；需要恢复旧应用时保留新增可空列与触发器。数据库结构回退须先停写、备份并停用新消费者。

```bash
# 备份
docker exec ruoyu-postgres pg_dump -U postgres ruoyu_study_student | gzip > backup_student_$(date +%Y%m%d_%H%M%S).sql.gz

# 恢复
gunzip -c backup_student_20240101_020000.sql.gz | docker exec -i ruoyu-postgres psql -U postgres -d ruoyu_study_student
```

## 常见问题排查

### 文件上传失败

1. 检查 Consul 中的 `Oss:InternalEndpoint`、`InternalSecure`、AccessKey 和 SecretKey。
2. 从 Student 容器所在宿主机验证实际 SeaweedFS 地址可达。
3. 在 SeaweedFS 所在宿主机检查服务状态和磁盘空间。
