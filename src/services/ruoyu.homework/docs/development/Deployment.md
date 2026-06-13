# 部署与运维

## 构建与部署

- Dockerfile：`scripts/4.homework/1.build/Dockerfile`
- 部署脚本：`scripts/4.homework/2.deploy/start.sh`

## 配置项

### 服务端口

| 端口 | 协议 | 用途 |
|------|------|------|
| 5008 | gRPC | 作业服务 |
| 5009 | HTTP | 作业服务 HTTP |

### 数据库

SQLite（轻量级部署），数据文件：`data/sqlite/ruoyu_study_homework.db`
