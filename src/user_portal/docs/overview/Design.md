# 服务级架构 (Design)

## 架构概述

User Portal 采用 BFF（Backend for Frontend）架构，作为前端与后端微服务之间的适配层。
所有 OSS 操作通过 gRPC 代理到 Student/Mistake 服务完成，User Portal 自身不持有 OSS 凭证。

```
┌─────────────────────────────────────────────┐
│                User Portal                   │
│                                              │
│  ┌──────────┐  ┌──────────┐  ┌───────────┐ │
│  │AuthCtrl │  │MistakeCtrl│  │StudentCtrl│ │
│  └────┬─────┘  └─────┬────┘  └─────┬─────┘ │
│       │              │             │        │
│       │              │             │        │
│  ┌────┴──────────────┴─────────────┴────┐  │
│  │  Ruoyu.Study.MistakeUploadBff.Shared │  │
│  │  - ImageUploadController             │  │
│  │  - UploadRecordController            │  │
│  │  - Mappings (枚举映射)               │  │
│  │  - gRPC Client (Student + Mistake)  │  │
│  └─────────────────────────────────────┘  │
│                                              │
│  ┌──────────────────────────────────────┐   │
│  │  Infrastructure                      │   │
│  │  - JWT Authentication                │   │
│  │  - CORS                              │   │
│  │  - Swagger                           │   │
│  └──────────────────────────────────────┘   │
└─────────────────────────────────────────────┘
```

## 技术栈

| 类别 | 技术 | 版本 |
|------|------|------|
| 运行时 | .NET | 10.0 |
| Web 框架 | ASP.NET Core | 10.0 |
| 认证 | JWT Bearer | Microsoft.AspNetCore.Authentication.JwtBearer 10.0.13 |
| gRPC 客户端 | Grpc.Net.Client | (通过共享库传递引用) |
| API 文档 | Swashbuckle.AspNetCore | 6.5.0 |
| 前端 | Vue 3 + Vite + TypeScript | (独立部署) |

## 项目依赖

| 项目 | 类型 | 说明 |
|------|------|------|
| Ruoyu.Study.Common | ProjectReference | 共享库：枚举常量 |
| Ruoyu.Study.MistakeUploadBff.Shared | ProjectReference | 共享 BFF：图片上传 + 上传记录 Controller + gRPC Client + DTO |

> 注：Student.Contract / Mistake.Contract 的 gRPC Client 由 `MistakeUploadBff.Shared` 传递提供，User Portal 不再单独引用 proto 文件。

## BFF 共享库重构

为支持 assistant_portal 复用 user_portal 的错题上传端点，将原 `ImageController` + `UploadRecordController` 抽到共享库：

| 共享库 | 内容 | 引用方 |
|--------|------|--------|
| `Ruoyu.Study.MistakeUploadBff.Shared` | ImageUploadController（4 端点）+ UploadRecordController（8 端点）+ gRPC Client + DTO + Mappings | user_portal, assistant_portal |

user_portal 自身保留：
- `AuthController` — 学生端登录
- `MistakeController` — 学生端错题 list/get/delete
- `StudentController` / `EnumOptionsController`

详细共享库设计见 `src/assistant_portal/docs/modules/Mistake/Design.md`。

## 分层说明

User Portal 是单层结构（无 Domain/Repository 层），因为它是纯代理服务：

1. **Controllers** — 接收 HTTP 请求，调用 gRPC 客户端，映射响应
2. **Models** — 请求/响应 DTO
3. **Infrastructure** — Program.cs 中的服务注册和中间件配置

## OSS 访问模式

User Portal **不直接访问 OSS**，所有 OSS 操作通过 gRPC 代理到后端服务：

| 操作 | 代理目标 | gRPC 方法 |
|------|---------|-----------|
| 图片暂存上传 | Student Service | `StudentLearningGrpcService.StageImage` |
| 获取图片预签名 URL (uploads/) | Student Service | `StudentLearningGrpcService.GetPresignedUrl` |
| 获取图片预签名 URL (mistakes/) | Mistake Service | `MistakeGrpcService.GetPresignedUrl` |

图片查看接口 (`GET /api/image`) 返回 302 重定向到预签名 URL，由 OSS/CDN 直接提供图片服务。

## 详细设计

各功能的详细设计请参阅 [modules/](../modules/README.md) 目录下对应功能点的 03-DESIGN.md。
