# Ruoyu.Study Docker 环境

本目录包含运行 gRPC 服务所需的基础设施 Docker 启动脚本。

## 基础设施服务

- **PostgreSQL** - 关系型数据库 (端口: 5432)
  - ruoyu_study_questionbank (题目库服务)
  - ruoyu_study_mistake (错题分析服务)
  - quantumzhou_identity (身份认证服务)

- **MinIO** - 对象存储服务 (API 端口: 9000, Console 端口: 9001)
  - 用于存储题目图片和其他文件

- **Redis** - 缓存服务 (端口: 6379)
  - 用于身份验证、短信验证码缓存等

## 使用说明

```bash
# 启动 PostgreSQL
bash docker-env/start-postgres.sh

# 启动 MinIO
bash docker-env/start-minio.sh

# 启动 Redis
bash docker-env/start-redis.sh
```

## 连接信息

### PostgreSQL
- Host: localhost
- Port: 5432
- Username: postgres
- Password: postgres
- Databases:
  - ruoyu_study_questionbank
  - ruoyu_study_mistake
  - quantumzhou_identity

### MinIO
- API Endpoint: localhost:9000
- Console: http://localhost:9001
- AccessKey: minioadmin
- SecretKey: minioadmin
- BucketName: ruoyu-study

### Redis
- Host: localhost
- Port: 6379
- Password: 无

## 注意事项

1. 确保 Docker 已安装并运行
2. 确保端口 5432、9000、9001、6379 未被占用
3. 数据存储在 Docker 数据卷中，停止服务不会丢失数据
4. 脚本启动时会自动检测并停止已存在的同名容器后重新创建
