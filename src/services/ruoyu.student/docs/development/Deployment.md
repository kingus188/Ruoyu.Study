# 部署与运维

## 构建与部署

- Dockerfile：`src/Host/Dockerfile`
- 部署脚本：`start.sh`

## 配置项

### 数据库连接

```json
{
  "ConnectionStrings": {
    "Default": "Host=ruoyu-postgres;Port=5432;Database=ruoyu_study_student;Username=postgres;Password=postgres"
  }
}
```

### 服务端口

| 端口 | 协议 | 用途 |
|------|------|------|
| 5005 | HTTP | 学生服务唯一端口（32 个 HTTP 端点，gRPC 已下线） |

> 协议策略遵循 [ADR-001](../overview/ADR-001-student-webapi-only.md)：WebAPI-Only，gRPC 端口 5005 已于 2026-07-12 转为 HTTP。

### 下游服务配置

```json
{
  "HomeworkService": {
    "Address": "http://ruoyu-homework:5009"
  },
  "MistakeService": {
    "Address": "http://ruoyu-mistake:5007"
  }
}
```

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

### 对象存储配置

```json
{
  "Oss": {
    "Endpoint": "ruoyu-seaweedfs:8333",
    "AccessKey": "seaweedfs_admin",
    "SecretKey": "seaweedfs_admin",
    "BucketName": "ruoyu-study"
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
2. 检查 OSS 配置（Endpoint、AccessKey、SecretKey）
3. 检查磁盘空间：`df -h /path/to/seaweedfs/data`
