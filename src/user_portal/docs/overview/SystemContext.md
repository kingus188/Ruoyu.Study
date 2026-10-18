# 系统上下文 (SystemContext)

## 服务定位

User Portal 是面向学生用户的 BFF（Backend for Frontend）服务，为 Vue 3 前端提供统一的 REST API 入口。它将前端请求路由到下游 gRPC 微服务，并处理认证、图片代理、缩略图生成等横切关注点。

## 系统拓扑

```
                    +------------------+
                    |   Vue 3 Frontend |
                    | (localhost:5173) |
                    +--------+---------+
                             |
                        HTTP REST
                             |
                    +--------v---------+
                    |   User Portal    |
                    |  (port 5003)     |
                    |  ASP.NET Core 10  |
                    +--+----+----+-----+
                       |    |    |
          +------------+    |    +------------+
          |                 |                  |
     gRPC :5001        gRPC :5005         gRPC :5006
          |                 |                  |
  +-------v------+  +------v-------+  +-------v------+
  |   Identity   |  |   Student    |  |   Mistake    |
  |   Service    |  |   Service    |  |   Service    |
  +--------------+  +------+-------+  +--------------+
                           |                |
                    +------v-------+        |
                    |  OSS (S3/    |        |
                    |  MinIO/Local)|        |
                    +--------------+        |
                                            |
                                     +------v-------+
                                     |  OSS (S3/    |
                                     |  MinIO/Local)|
                                     +--------------+

          +------------+
          |  Teacher   |
          |  Portal    |
          | (port 5004)|
          +------------+
               ^
               |  HTTP (X-Admin-Key)
               |
          (User Portal 调用)
```

## 上游调用方

| 调用方 | 用途 | 协议 |
|--------|------|------|
| Vue 3 前端 (localhost:5173) | 学生端 Web 应用，所有业务操作 | HTTP REST + JWT |

## 下游依赖

| 下游服务 | 地址 | 协议 | 用途 |
|----------|------|------|------|
| Identity Service | gRPC: localhost:5001, Auth: localhost:5002 | gRPC / JWT | 用户认证、令牌管理 |
| Student Service (Learning) | gRPC: localhost:5005 | gRPC | 图片上传、上传记录管理、图片查重 |
| Student Service (Management) | gRPC: localhost:5005 | gRPC | 学生信息查询、默认学生设置 |
| Mistake Service | gRPC: localhost:5006 | gRPC | 错题查询与删除 |
| Teacher Portal | HTTP: localhost:5004 | HTTP (X-Admin-Key) | 教师身份检查 |

> OSS 访问由 Student Service 和 Mistake Service 内部代理，User Portal 不直接连接 OSS。

## 服务边界

- User Portal **不持有任何数据库**，所有数据由下游服务管理
- User Portal **不做业务逻辑决策**，仅做请求路由、格式转换和横切处理
- User Portal **负责**：JWT 认证校验、CORS、图片缩略图生成、枚举映射
- User Portal **不负责**：数据持久化、业务规则校验（由下游服务负责）
