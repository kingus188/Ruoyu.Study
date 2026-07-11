# 部署与运�?

## 构建与部�?

- Dockerfile：`src/Host/Dockerfile`
- 部署脚本：`scripts/4.homework/2.deploy/start.sh`

## 配置�?

### 服务端口

| 端口 | 协议 | 用�?|
|------|------|------|
| 5008 | gRPC | 作业服务（**deprecated**，存量 9 RPC，迁移窗口期保留；迁移完成后下线）|
| 5009 | HTTP | 作业服务 HTTP（**唯一长期协议**，新 API 仅通过此端口暴露）|

> 协议策略（ADR-003）：homework 目标态为 WebAPI-Only。新 API 仅走 HTTP（5009）；gRPC 5008 处于 deprecation，按单独 task 迁移存量 RPC 后下线。

### 数据�?

SQLite（轻量级部署），数据文件：`data/sqlite/ruoyu_study_homework.db`
