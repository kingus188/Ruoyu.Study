# 数据主责 (DataOwnership)

## 本服务拥有的数据实体

**无。** User Portal 不拥有任何数据实体，不包含 DbContext 或数据库。

## 本服务引用的外部数据（只读引用）

| 数据实体 | 来源服务 | 引用方式 | 说明 |
|----------|----------|----------|------|
| 用户认证信息 | Identity Service | gRPC 调用 | 登录时获取 Token 和用户信息 |
| 学生档案 | Student Service | gRPC 调用 | 查询用户关联的学生列表 |
| 上传记录 | Student Service | gRPC 调用 | 查询、删除、追加图片 |
| 错题数据 | Mistake Service | gRPC 调用 | 查询和删除错题 |
| 图片文件 | Student/Mistake Service | gRPC 调用 | 通过 StageImage/GetPresignedUrl 代理访问图片 |

## 本服务写入的外部数据

| 数据实体 | 目标服务 | 写入方式 | 说明 |
|----------|----------|----------|------|
| 图片 staging 文件 | Student Service | gRPC StageImage | 通过 StageImage 上传片段暂存到 `uploads/staging/{partId}/` |
| 教师身份检查请求 | Teacher Portal | HTTP GET | 读取教师身份信息（不写入） |

## 双写禁区

- **禁止**直接写入 Student Service 管理的数据库表
- **禁止**直接写入 Mistake Service 管理的数据库表
- **禁止**直接写入 Identity Service 管理的数据库表
- **禁止**在 User Portal 中引入任何 DbContext

所有数据变更必须通过下游服务的 gRPC 接口进行。
