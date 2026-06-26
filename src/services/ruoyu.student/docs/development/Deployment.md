# 部署与运�?

## 构建与部�?

- Dockerfile：`src/Host/Dockerfile`
- 部署脚本：`scripts/3.student/2.deploy/start.sh`

## 配置�?

### 数据库连�?

```json
{
  "ConnectionStrings": {
    "Default": "Host=ruoyu-postgres;Port=5432;Database=ruoyu_study_student;Username=postgres;Password=postgres"
  }
}
```

### 服务端口

| 端口 | 协议 | 用�?|
|------|------|------|
| 5005 | gRPC | 学生服务 + gRPC 健康检�?|

### 下游服务配置

```json
{
  "HomeworkService": {
    "Address": "http://ruoyu-homework:5008"
  },
  "MistakeService": {
    "Address": "http://ruoyu-mistake:5006"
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

## 健康检�?

- gRPC 健康检查服务（端口 5005�?
- 包含数据库检�?
- 使用 `grpc_health_probe -addr=localhost:5005` 检�?

## 数据库备份与恢复

```bash
# 备份
docker exec ruoyu-postgres pg_dump -U postgres ruoyu_study_student | gzip > backup_student_$(date +%Y%m%d_%H%M%S).sql.gz

# 恢复
gunzip -c backup_student_20240101_020000.sql.gz | docker exec -i ruoyu-postgres psql -U postgres -d ruoyu_study_student
```

## 常见问题排查

### 文件上传失败

1. 检�?SeaweedFS 状态：`docker ps | grep seaweedfs`
2. 检�?OSS 配置（Endpoint、AccessKey、SecretKey�?
3. 检查磁盘空间：`df -h /path/to/seaweedfs/data`
