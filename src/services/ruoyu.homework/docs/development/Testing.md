# 单元测试规范

> 协议策略（ADR-003）：homework 为 **WebAPI-Only**。gRPC 已于 2026-07-12 下线，所有测试聚焦 HTTP 端点 + Domain 层。

本文件描述 `ruoyu.homework` 服务的单元测试项目结构、覆盖范围与约定。

## 测试项目结构

| 项目 | 路径 | 覆盖范围 |
|------|------|---------|
| `Ruoyu.Study.Homework.Domain.Tests` | `src/Tests/Ruoyu.Study.Homework.Domain.Tests/` | Domain 层 `HomeworkDomainService`（Normal 9 + PeriodicCheckIn 5 + CalculateScore） |
| `Ruoyu.Study.Homework.Service.Tests` | `src/Tests/Ruoyu.Study.Homework.Service.Tests/` | Service 层 `NormalHttpEndpoints`（HTTP 端点错误码映射） |

## 测试框架与依赖

- xUnit 2.5.3
- Moq 4.20.70
- FluentAssertions 6.12.0
- coverlet.collector 6.0.0
- Microsoft.NET.Test.Sdk 17.8.0

## Service.Tests 覆盖范围

### NormalHttpEndpointsTests

通过反射调用 `NormalHttpEndpoints` 的 private static 端点方法，验证 02-SPEC §3 定义的细粒度错误码映射：

| 测试场景 | 期望 errorCode |
|---------|---------------|
| `CreateAsync_EmptyStudentId` | `HOMEWORK_STUDENT_IDS_REQUIRED` |
| `CreateAsync_InvalidSubject` | `HOMEWORK_INVALID_SUBJECT` |
| `CreateAsync_EmptyImagesAndComments_SucceedsForNormalType` | `success=true`（Normal 类型不强制 images/comments）|
| `SubmitAsync_EmptyImagesAndComments` | `HOMEWORK_IMAGE_OR_COMMENT_REQUIRED` |
| `GetAsync_HomeworkNotFound` | `HOMEWORK_NOT_FOUND` |
| `DeleteAsync_HomeworkNotFound` | `HOMEWORK_NOT_FOUND` |
| `UpdateAsync_HomeworkNotFound` | `HOMEWORK_NOT_FOUND` |
| `ReviewAsync_HomeworkNotFound` | `HOMEWORK_NOT_FOUND` |
| `LogProcessAsync_HomeworkNotFound` | `HOMEWORK_NOT_FOUND` |
| `CreateAsync_ValidRequest` | `success=true`（M2 响应信封验证）|

## Domain.Tests 覆盖范围

### HomeworkDomainServiceTests + HomeworkDomainServiceAdditionalTests

覆盖 `HomeworkDomainService` 的 Normal 9 个方法：
- CreateHomework / GetHomework / GetHomeworkList / UpdateHomework / DeleteHomework
- SubmitHomework / ReviewHomework / LogHomeworkProcess / GetHomeworkProcessHistory

### PeriodicCheckInDomainServiceTests

覆盖 PeriodicCheckIn 5 个方法 + CalculateScore 评分引擎：
- CreatePeriodicTask / GetCalendar / DailySubmit / GetStudentsProgress / ReviewPeriodic
- CalculateScore（8 个评分场景：全勤、半勤、缺勤、迟到、window absence、overdue 等）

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
