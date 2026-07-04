# 服务级架构 (Design)

## 架构概述

User Portal 采用 BFF（Backend for Frontend）架构，作为前端与后端微服务之间的适配层。
所有 OSS 操作通过 gRPC 代理到 Student/Mistake 服务完成，User Portal 自身不持有 OSS 凭证。

```
┌─────────────────────────────────────────────┐
│                User Portal                   │
│                                              │
│  ┌──────────┐  ┌──────────┐  ┌───────────┐ │
│  │AuthCtrl  │  │ImageCtrl │  │MistakeCtrl │ │
│  └────┬─────┘  └────┬─────┘  └─────┬─────┘ │
│       │              │               │       │
│  ┌────┴─────┐  ┌────┴─────┐  ┌─────┴─────┐ │
│  │StudentCtrl│  │UploadRec │  │EnumOpts   │ │
│  └──────────┘  │  Ctrl    │  │  Ctrl     │ │
│                └──────────┘  └───────────┘ │
│                                              │
│  ┌──────────────────────────────────────┐   │
│  │  Mappings (枚举映射)                  │   │
│  └──────────────────────────────────────┘   │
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
| 运行时 | .NET | 8.0 |
| Web 框架 | ASP.NET Core | 8.0 |
| 认证 | JWT Bearer | Microsoft.AspNetCore.Authentication.JwtBearer 8.0.11 |
| gRPC 客户端 | Grpc.Net.Client | (通过 Contract 项目引用) |
| API 文档 | Swashbuckle.AspNetCore | 6.5.0 |
| 前端 | Vue 3 + Vite + TypeScript | (独立部署) |

## 项目依赖

| 项目 | 类型 | 说明 |
|------|------|------|
| Ruoyu.Study.Student.Contract | ProjectReference | Student Service gRPC 协议定义 |
| Ruoyu.Study.Mistake.Contract | ProjectReference | Mistake Service gRPC 协议定义 |
| Ruoyu.Study.Common | ProjectReference | 共享库：枚举常量 |

> 注：`QuantumZhou.Identity.Contract` 项目引用已在 Identity 去 gRPC Phase 1 中移除。Identity 服务通过命名 HttpClient `IdentityService` 调用 `POST /api/auth/token`。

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
