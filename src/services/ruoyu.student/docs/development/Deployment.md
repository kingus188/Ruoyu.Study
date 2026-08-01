# 部署与运维

## 构建与部署

- Dockerfile：`src/Host/Dockerfile`
- 部署脚本：`start.sh`

## 配置项

### 配置加载策略

Student 服务采用 Consul KV 作为共享基础设施配置源，与 DocLibrary / Homework 服务保持一致。启动时通过 `AddRuoyuConsulConfiguration` 从 Consul 加载 PostgreSQL 连接信息、OSS 配置等共享参数；`start.sh` 仅传递 Consul 地址和服务标识（数据库名），不再硬编码连接串或凭证。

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
    "Host": "host.docker.internal",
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

### 服务端口

| 端口 | 协议 | 用途 |
|------|------|------|
| 5005（容器内固定） | HTTP | 学生服务唯一端口（32 个 HTTP 端点，gRPC 已下线） |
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

- HTTP 健康检查端点：`GET /` 返回服务状态字符串
- 包含数据库检查

## 数据库备份与恢复

```bash
# 备份
docker exec ruoyu-postgres pg_dump -U postgres ruoyu_study_student | gzip > backup_student_$(date +%Y%m%d_%H%M%S).sql.gz

# 恢复
gunzip -c backup_student_20240101_020000.sql.gz | docker exec -i ruoyu-postgres psql -U postgres -d ruoyu_study_student
```

## 常见问题排查

### 文件上传失败

1. 检查 SeaweedFS 状态：`docker ps | grep seaweedfs`
2. 检查 OSS 配置（InternalEndpoint、InternalSecure、AccessKey、SecretKey）
3. 检查磁盘空间：`df -h /path/to/seaweedfs/data`
