# 单元测试规范

> 协议策略（ADR-003）：homework 目标态为 **WebAPI-Only**。以下"gRPC RPC 方法测试"章节描述存量 `HomeworkServiceImplTests`（迁移窗口期保留章节）；**新 API 不再新增 gRPC 测试，改为 HTTP 端点集成测试**。

本文件描述 `ruoyu.homework` 服务的单元测试项目结构、覆盖范围与约定。

## 测试项目结构

| 项目 | 路径 | 覆盖范围 |
|------|------|---------|
| `Ruoyu.Study.Homework.Domain.Tests` | `src/Tests/Ruoyu.Study.Homework.Domain.Tests/` | Domain 层 `HomeworkDomainService`（Normal 9 + PeriodicCheckIn 5 + CalculateScore） |
| `Ruoyu.Study.Homework.Service.Tests` | `src/Tests/Ruoyu.Study.Homework.Service.Tests/` | Service 层 `HomeworkServiceImpl`（gRPC RPC 方法，迁移窗口期保留）+ `NormalHttpEndpoints`（HTTP 端点错误码映射） |

## 测试框架与依赖

- xUnit 2.5.3
- Moq 4.20.70
- FluentAssertions 6.12.0
- coverlet.collector 6.0.0
- Microsoft.NET.Test.Sdk 17.8.0
- Grpc.AspNetCore 2.62.0（仅 Service.Tests，用于 `ServerCallContext`）

## Service.Tests 覆盖范围

`HomeworkServiceImpl` 共 9 个 RPC 方法，全部纳入测试覆盖。测试采用「真实 `HomeworkDomainService` + Mock 仓储接口」的方式，避免为 Domain Service 抽取接口而改动被测代码。

### NormalHttpEndpointsTests（M1 修复新增）

通过反射调用 `NormalHttpEndpoints` 的 private static 端点方法，验证 02-SPEC §3 定义的细粒度错误码映射：

| 测试场景 | 期望 errorCode |
|---------|---------------|
| `CreateAsync_EmptyStudentId` | `HOMEWORK_STUDENT_IDS_REQUIRED` |
| `CreateAsync_InvalidSubject` | `HOMEWORK_INVALID_SUBJECT` |
| `CreateAsync_InvalidGrade` | `HOMEWORK_INVALID_GRADE` |
| `CreateAsync_EmptyImagesAndComments` | `HOMEWORK_IMAGE_OR_COMMENT_REQUIRED` |
| `SubmitAsync_EmptyImagesAndComments` | `HOMEWORK_IMAGE_OR_COMMENT_REQUIRED` |
| `GetAsync_HomeworkNotFound` | `HOMEWORK_NOT_FOUND` |
| `DeleteAsync_HomeworkNotFound` | `HOMEWORK_NOT_FOUND` |
| `UpdateAsync_HomeworkNotFound` | `HOMEWORK_NOT_FOUND` |
| `ReviewAsync_HomeworkNotFound` | `HOMEWORK_NOT_FOUND` |
| `LogProcessAsync_HomeworkNotFound` | `HOMEWORK_NOT_FOUND` |
| `CreateAsync_ValidRequest` | `success=true`（M2 响应信封验证）|

### 测试辅助类

- `TestServerCallContextImpl`：继承 `Grpc.Core.ServerCallContext`，提供 gRPC 2.62.0 兼容的最小测试上下文实现。静态工厂 `Create()` 返回可用于 RPC 方法的 `ServerCallContext` 实例。

### 测试场景清单

#### CreateHomework

| 场景 | 期望 |
|------|------|
| StudentId 为空 | `RpcException(InvalidArgument)` |
| Subject 越界（<0 或 >9） | `RpcException(InvalidArgument)` |
| Grade 越界（<0 或 >12） | `RpcException(InvalidArgument)` |
| 图片和备注同时为空 | `RpcException(InvalidArgument)` |
| 仅备注非空（无图片） | 成功，`Success=true` |
| 仅图片非空（无备注） | 成功，`Success=true` |
| Deadline 非空 | 成功，`HomeworkModel.Deadline` 被解析 |
| Domain 抛 `HomeworkValidationException` | 转 `RpcException(InvalidArgument)` |
| 成功路径 | `Success=true`，`HomeworkId` 非空 |

#### GetHomework

| 场景 | 期望 |
|------|------|
| 作业不存在 | `RpcException(NotFound)` |
| StudentId 不匹配 | `RpcException(NotFound)` |
| 作业存在但无 detail | `Homework` 字段填充，`Detail` 为 null |
| 作业存在且有 detail | `Homework` 和 `Detail` 均填充 |

#### GetHomeworkList

| 场景 | 期望 |
|------|------|
| 返回多条 | `Items` 数量正确，`PageMeta.TotalCount` 正确 |
| 返回空列表 | `Items` 为空，`TotalCount=0` |
| TotalPages 向上取整 | `TotalPages = ceil(total/size)` |

#### UpdateHomework

| 场景 | 期望 |
|------|------|
| HomeworkId 为空 | `RpcException(InvalidArgument)` |
| Domain 抛 `HomeworkValidationException` | 转 `RpcException(InvalidArgument)` |
| 成功更新 | `Success=true` |
| 作业不存在（Domain 返回 false） | `Success=false` |
| Subject/Grade/Title/Deadline/Comments 各字段更新 | 委托正确赋值 |

#### DeleteHomework

| 场景 | 期望 |
|------|------|
| 成功删除 | `Success=true` |
| 作业不存在 | `Success=false` |
| 无效 Guid | 抛 `FormatException`（保持现有行为，不引入 try-parse） |

#### SubmitHomework

| 场景 | 期望 |
|------|------|
| 成功提交 | `Success=true` |
| 作业不存在 | `Success=false` |
| StudentId 不匹配 | `Success=false` |
| ImagePaths 为空列表 | `Success=true`（Domain 不强制要求图片） |

#### ReviewHomework

| 场景 | 期望 |
|------|------|
| 成功审阅 | `Success=true` |
| 作业不存在 | `Success=false` |

#### LogHomeworkProcess

| 场景 | 期望 |
|------|------|
| 成功记录 | `Success=true` |
| 作业不存在 | `Success=false` |

#### GetHomeworkProcessHistory

| 场景 | 期望 |
|------|------|
| 返回多条日志 | `Logs` 数量正确，字段映射正确 |
| 返回空列表 | `Logs` 为空 |

## 运行方式

```bash
cd src/services/ruoyu.homework/src
dotnet test Ruoyu.Study.Homework.sln --configuration Release
```

## 约定

- 测试类命名：`<被测类>Tests`，置于与被测类对应的命名空间子路径下。
- Mock 仓储在构造函数中统一创建，复用真实 `HomeworkDomainService` 实例。
- 断言使用 FluentAssertions。
- 不修改被测代码以适配测试；如需可测试性改进，先更新本文档再改代码。
