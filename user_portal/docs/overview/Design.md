# 服务级架构 (Design)

## 架构概述

User Portal 采用 BFF（Backend for Frontend）架构，作为前端与后端微服务之间的适配层。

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
│  ┌──────────────┐  ┌─────────────────────┐  │
│  │ThumbnailSvc  │  │  Mappings (枚举映射) │  │
│  └──────────────┘  └─────────────────────┘  │
│                                              │
│  ┌──────────────────────────────────────┐   │
│  │  Infrastructure                      │   │
│  │  - JWT Authentication                │   │
│  │  - CORS                              │   │
│  │  - IOssService (S3/Local)            │   │
│  │  - MemoryCache                       │   │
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
| 对象存储 | Minio / 本地文件系统 | (通过 Ruoyu.Study.Common) |
| 图片处理 | SixLabors.ImageSharp | 3.1.12 |
| 缓存 | Microsoft.Extensions.Caching.Memory | (内置) |
| API 文档 | Swashbuckle.AspNetCore | 6.5.0 |
| 前端 | Vue 3 + Vite + TypeScript | (独立部署) |

## 项目依赖

| 项目 | 类型 | 说明 |
|------|------|------|
| Ruoyu.Study.Student.Contract | ProjectReference | Student Service gRPC 协议定义 |
| Ruoyu.Study.Mistake.Contract | ProjectReference | Mistake Service gRPC 协议定义 |
| QuantumZhou.Identity.Contract | ProjectReference | Identity Service gRPC 协议定义 |
| Ruoyu.Study.Common | ProjectReference | 共享库：OSS 服务、枚举常量 |

## 分层说明

User Portal 是单层结构（无 Domain/Repository 层），因为它是纯代理服务：

1. **Controllers** — 接收 HTTP 请求，调用 gRPC 客户端，映射响应
2. **Services** — ThumbnailService（缩略图生成）
3. **Models** — 请求/响应 DTO
4. **Infrastructure** — Program.cs 中的服务注册和中间件配置

## 详细设计

各功能的详细设计请参阅 [modules/](../modules/README.md) 目录下对应功能点的 03-DESIGN.md。
