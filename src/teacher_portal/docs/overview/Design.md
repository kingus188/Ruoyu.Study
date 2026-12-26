# 服务级架构 (Design)

## 架构概述

Teacher Portal 采用单体 Web API 架构，作为微服务系统中的 BFF（Backend for Frontend）层。
所有 OSS 操作通过 gRPC 代理到 Student/Mistake 服务完成，Teacher Portal 自身不持有 OSS 凭证。

## 技术栈

| 类别 | 技术 | 版本 |
|------|------|------|
| 运行时 | .NET | 10.0 |
| Web 框架 | ASP.NET Core | 10.0 |
| ORM | Entity Framework Core | 10.0.13 |
| 数据库 | PostgreSQL (via Npgsql，Consul 共享配置) | 10.0.3 |
| 认证 | JWT Bearer | 10.0.13 |
| gRPC 客户端 | Grpc.Net.Client | - |
| API 文档 | Swashbuckle (Swagger) | 6.5.0 |
| 测试 | xUnit + Moq + FluentAssertions | 2.7.0 / 4.20.70 / 6.12.0 |

## 项目分层

```
TeacherPortal.sln
├── backend/TeacherWebApi          # 主项目
│   ├── Controllers/               # HTTP API 入口层（AuthController / ImageController / Console*Controller / StudentController / EnumOptionsController）
│   ├── Database/                  # 数据访问层
│   │   ├── Entity/                # EF Core 实体
│   │   ├── Migrations/            # 数据库迁移
│   │   ├── TeacherDbContext.cs    # DbContext
│   │   └── TeacherDbService.cs    # 数据服务（封装 DbContext 操作）
│   ├── Models/                    # 请求/响应模型（Auth/Teacher DTO，Mistake DTO 已移入共享库）
│   ├── Subjects/                  # ISubjectResolver 实现
│   │   └── TeacherSubjectResolver.cs  # 查 teacher_subjects 表返回教师授权科目
│   └── Program.cs                 # 启动配置
└── test/TeacherWebApi.Tests/      # 单元测试
```

## 依赖关系图

```
TeacherWebApi
  ├── Ruoyu.Study.Common                   (通用库：常量、数据库初始化)
  └── Ruoyu.Study.MistakeReviewBff.Shared  (共享 BFF：Mistake 审核/查看 Controller + gRPC Client)
       ├── Ruoyu.Study.Common              (传递)
       ├── Ruoyu.Study.Mistake.Contract    (gRPC 契约，传递)
       └── Ruoyu.Study.Student.Contract    (gRPC 契约，传递)
```

## BFF 共享库重构

The following shared libraries provide the teacher review and lookup endpoints.

| 共享库 | 内容 | 引用方 |
|--------|------|--------|
| `Ruoyu.Study.MistakeReviewBff.Shared` | MistakeReviewController（11 个端点：审核/查看/重分析/退回）+ gRPC Client + DTO | teacher_portal |

### Concurrent teacher administration

A grant saves the account and its subjects together. In PostgreSQL a subject replacement locks the teacher account before reading its existing subjects in a separate statement. Concurrent replacements for one account therefore leave one complete submitted set. The lock does not span an identity service request.

To run `TeacherConcurrencyTests`, set `TEACHER_CONCURRENCY_TEST_CONNECTION` to an isolated PostgreSQL test cluster with database creation rights. The test creates and removes a uniquely named database and checks twelve simultaneous replacements.

### ISubjectResolver 接口

教师端原 `MistakeController.GetTeacherSubjects()` 强耦合 `TeacherDbService`。重构为接口由各 Portal 自行实现：

```csharp
public interface ISubjectResolver
{
    Task<List<int>> GetSubjectIdsAsync(ClaimsPrincipal user, CancellationToken ct);
}
```

teacher_portal 实现 `TeacherSubjectResolver`：从 `teacher_subjects` 表查询当前教师的授权科目 ID。

### gRPC Client 复用

共享库通过 `<Protobuf Include="..." GrpcServices="Client" />` 生成 Mistake / Student 的 gRPC Client，teacher_portal 不再单独引用 proto 文件，所有 gRPC 类型由共享库传递提供。

详细共享库设计见 [ruoyu.common BFF 共享库文档](../../../ruoyu.common/docs/bff-shared/README.md)（端点清单、DTO、ISubjectResolver 接口、UT 策略的单一事实源）。教师侧特有逻辑见 [modules/Mistake/README.md](../modules/Mistake/README.md)。

## OSS 访问模式

Teacher Portal **不直接访问 OSS**，所有 OSS 操作通过 gRPC 代理到后端服务：

| 操作 | 代理目标 | gRPC 方法 |
|------|---------|-----------|
| 获取图片预签名 URL (mistakes/) | Mistake Service | `MistakeGrpcService.GetPresignedUrl` |
| 获取图片预签名 URL (其他路径) | Student Service | `StudentLearningGrpcService.GetPresignedUrl` |

图片查看接口 (`GET /api/image`) 返回 302 重定向到预签名 URL，由 OSS/CDN 直接提供图片服务。

## 配置参考

配置文件：`backend/appsettings.json`，详细配置说明见 [development/LocalSetup.md](../development/LocalSetup.md)。

## 详细设计

各功能点的详细设计见 [modules/](../modules/) 目录。
