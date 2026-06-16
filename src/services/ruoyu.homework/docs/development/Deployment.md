# 部署与运�?

## 构建与部�?

- Dockerfile：`src/Host/Dockerfile`
- 部署脚本：`scripts/4.homework/2.deploy/start.sh`

## 配置�?

### 服务端口

| 端口 | 协议 | 用�?|
|------|------|------|
| 5008 | gRPC | 作业服务 |
| 5009 | HTTP | 作业服务 HTTP |

### 数据�?

SQLite（轻量级部署），数据文件：`data/sqlite/ruoyu_study_homework.db`
