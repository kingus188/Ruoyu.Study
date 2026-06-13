# 部署与运维

## 构建与部署

- API Dockerfile：`scripts/8.teacher-portal/1.build.api/Dockerfile`
- 前端 Dockerfile：`scripts/8.teacher-portal/2.build.web/Dockerfile`
- API 部署脚本：`scripts/8.teacher-portal/3.deploy.api/start.sh`
- 前端部署脚本：`scripts/8.teacher-portal/4.deploy.web/start.sh`

## 配置项

### 数据库连接

```json
{
  "ConnectionStrings": {
    "Default": "Host=ruoyu-postgres;Port=5432;Database=ruoyu_teacher;Username=postgres;Password=postgres"
  }
}
```

### 服务端口

| 端口 | 协议 | 用途 |
|------|------|------|
| 5004 | HTTP | 教师门户后端 + 健康检查 |
| 5174 | HTTP | 教师门户前端 |

### 下游服务配置

| 依赖服务 | 地址 | 协议 |
|----------|------|------|
| Identity 服务 | `http://ruoyu-identity:5001` / `http://ruoyu-identity:5002` | gRPC / HTTP |
| Student 服务 | `http://ruoyu-student:5005` | gRPC |
| Mistake 服务 | `http://ruoyu-mistake:5006` | gRPC |

## 健康检查

- 端点：`/health`（端口 5004）

## 数据库备份与恢复

```bash
# 备份
docker exec ruoyu-postgres pg_dump -U postgres ruoyu_teacher | gzip > backup_teacher_$(date +%Y%m%d_%H%M%S).sql.gz

# 恢复
gunzip -c backup_teacher_20240101_020000.sql.gz | docker exec -i ruoyu-postgres psql -U postgres -d ruoyu_teacher
```
