# 服务级架构 (Design)

## 架构概述

Teacher Portal 采用单体 Web API 架构，作为微服务系统中的 BFF（Backend for Frontend）层。

## 技术栈

| 类别 | 技术 | 版本 |
|------|------|------|
| 运行时 | .NET | 8.0 |
| Web 框架 | ASP.NET Core | 8.0 |
| ORM | Entity Framework Core | 8.0.11 |
| 数据库 (开发) | SQLite | - |
| 数据库 (生产) | PostgreSQL (via Npgsql) | 8.0.11 |
| 认证 | JWT Bearer | 8.0.11 |
| gRPC 客户端 | Grpc.Net.Client | - |
| 图片处理 | SixLabors.ImageSharp | 3.1.12 |
| API 文档 | Swashbuckle (Swagger) | 6.5.0 |
| 对象存储 | S3 兼容 (IOssService) | - |
| 测试 | xUnit + Moq + FluentAssertions | 2.7.0 / 4.20.70 / 6.12.0 |

## 项目分层

```
TeacherPortal.sln
├── backend/TeacherWebApi          # 主项目
│   ├── Controllers/               # HTTP API 入口层
│   ├── Database/                  # 数据访问层
│   │   ├── Entity/                # EF Core 实体
│   │   ├── Migrations/            # 数据库迁移
│   │   ├── TeacherDbContext.cs    # DbContext
│   │   └── TeacherDbService.cs    # 数据服务（封装 DbContext 操作）
│   ├── Models/                    # 请求/响应模型
│   ├── Services/                  # 业务服务（ThumbnailService）
│   └── Program.cs                 # 启动配置
└── test/TeacherWebApi.Tests/      # 单元测试
```

## 依赖关系图

```
TeacherWebApi
  ├── QuantumZhou.Identity.Contract  (gRPC 契约)
  ├── Ruoyu.Study.Common             (通用库：OSS、常量、数据库初始化)
  ├── Ruoyu.Study.Mistake.Contract   (gRPC 契约)
  └── Ruoyu.Study.Student.Contract   (gRPC 契约)
```

## 配置参考

配置文件：`backend/appsettings.json`，详细配置说明见 [development/LocalSetup.md](../development/LocalSetup.md)。

## 详细设计

各功能点的详细设计见 [modules/](../modules/) 目录。
