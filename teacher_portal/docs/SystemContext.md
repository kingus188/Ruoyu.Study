# 系统上下文 (SystemContext)

## 服务定位

Teacher Portal 是教师端的 Web 门户服务，为教师提供错题审核、学生管理等功能。它作为微服务架构中的一个 BFF（Backend for Frontend）层，聚合了 Identity、Student、Mistake 三个下游服务的接口，为教师前端提供统一的 REST API。

## 上下游调用关系

```
                    +-------------------+
                    |  Teacher Frontend  |
                    |  (Vue 3 + Vite)   |
                    |  localhost:5174    |
                    +--------+----------+
                             |
                             | HTTP REST
                             v
+-----------+     +----------+----------+     +-----------+
| Identity  |<--->|  Teacher Portal API |<--->| Mistake   |
| Service   |     |  (ASP.NET Core 8)   |     | Service   |
| :5001 gRPC|     |  :5004 HTTP         |     | :5006 gRPC|
| :5002 HTTP|     |                     |     |           |
+-----------+     +----------+----------+     +-----------+
                             |
                             | gRPC
                             v
                    +-----------+
                    | Student   |
                    | Service   |
                    | :5005 gRPC|
                    +-----------+
```

## 上游调用方

| 调用方 | 协议 | 典型用途 |
|--------|------|----------|
| Teacher Frontend | HTTP REST | 教师通过浏览器访问所有功能 |
| Identity Service | HTTP POST (callback) | 身份服务回调本服务验证教师角色 |

## 下游依赖

| 依赖服务 | 协议 | 用途 | 默认地址 |
|----------|------|------|----------|
| Identity Service | gRPC | 用户认证、Token 获取、角色验证 | localhost:5001 |
| Identity Service | HTTP | 用户搜索、批量用户查询 | localhost:5002 |
| Student Service (Management) | gRPC | 获取教师关联的学生列表、设置默认学生 | localhost:5005 |
| Student Service (Learning) | gRPC | 上传记录管理（标记退回、删除记录、移除图片） | localhost:5005 |
| Mistake Service | gRPC | 错题条目的增删改查、审核、完成审核 | localhost:5006 |
| OSS (S3 兼容) | HTTP | 图片存储与读取 | 配置的 Endpoint |

## 共享库依赖

| 库 | 用途 |
|----|------|
| Ruoyu.Study.Common | 通用数据库初始化、OSS 服务、常量定义（科目/年级/审核状态等） |
| QuantumZhou.Identity.Contract | Identity Service gRPC 契约 |
| Ruoyu.Study.Student.Contract | Student Service gRPC 契约 |
| Ruoyu.Study.Mistake.Contract | Mistake Service gRPC 契约 |

## 服务边界

- Teacher Portal **拥有** teacher_accounts 和 teacher_subjects 表的数据
- Teacher Portal **不拥有**学生数据、错题数据、用户身份数据，仅通过 gRPC 引用
- Teacher Portal 不直接写入下游服务的数据库，仅通过 gRPC 接口交互
- 图片存储在 OSS，Teacher Portal 通过 IOssService 接口读写
