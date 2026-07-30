# 系统上下文 (SystemContext)

## 服务定位

Teacher Portal 是教师端的 Web 门户服务，为教师提供错题审核、学生管理和作业管理等功能。它作为微服务架构中的 BFF（Backend for Frontend）层，通过 HTTP 聚合 Identity、Student、Mistake、Homework 下游服务，为教师前端提供统一的 REST API。

## 上下游调用关系

```
Teacher Frontend :5174
        |
        | HTTP REST
        v
Teacher Portal API :5004
        |-- HTTP --> Identity Service :5002
        |-- HTTP --> Student Service  :5005
        |-- HTTP --> Mistake Service  :5007
        `-- HTTP --> Homework Service :5009
```

## 上游调用方

| 调用方 | 协议 | 典型用途 |
|--------|------|----------|
| Teacher Frontend | HTTP REST | 教师通过浏览器访问所有功能 |
| Identity Service | HTTP POST (callback) | 身份服务回调本服务验证教师角色 |

## 下游依赖

| 依赖服务 | 协议 | 用途 | 默认地址 |
|----------|------|------|----------|
| Identity Service | HTTP | 用户认证、Token 获取、角色验证、用户搜索与批量查询 | localhost:5002 |
| Student Service | HTTP | 获取关联学生、设置默认学生、管理上传记录和获取图片预签名 URL | localhost:5005 |
| Mistake Service | HTTP | 错题条目的增删改查、审核和获取图片预签名 URL | localhost:5007 |
| Homework Service | HTTP | 作业查询、创建、提交和评审代理 | localhost:5009 |

## 共享库依赖

| 库 | 用途 |
|----|------|
| Ruoyu.Study.Common | 通用数据库初始化、常量定义（科目/年级/审核状态等） |
| Ruoyu.Study.Consul.Shared | Consul 配置源、缓存回退与启动诊断 |
| Ruoyu.Study.MistakeBff.HttpClients | Student / Mistake HTTP Client 与共享 DTO |
| Ruoyu.Study.MistakeReviewBff.Shared | 错题审核、查看与重新分析端点 |
| Ruoyu.Study.MistakeUploadBff.Shared | 图片上传、代理与上传记录端点 |
| Ruoyu.Study.PortalAuthBff.Shared | Portal 认证、默认学生与枚举端点 |

## 服务边界

- Teacher Portal **拥有** teacher_accounts 和 teacher_subjects 表的数据
- Teacher Portal **不拥有**学生数据、错题数据、作业数据和用户身份数据
- Teacher Portal 不直接写入下游服务的数据库，通过 HTTP Client 或共享 BFF 端点交互
- 图片存储在 OSS；`GET /api/image` 通过 Student 或 Mistake HTTP API 获取预签名 URL 后重定向，不直接读取 OSS
