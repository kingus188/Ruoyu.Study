# Homework — 约定与规范 (CONVENTIONS)

## 协议约束

> **ADR-003 已冻结：homework 目标态 WebAPI-Only。**
> - 所有新 API 仅通过 HTTP 协议暴露。
> - 禁止新增 gRPC 端点、禁止扩展 `.proto` RPC 定义、禁止在 `Program.cs` 新增 `MapGrpcService<>()`。
> - 存量 gRPC `HomeworkServiceImpl` 在迁移窗口期保留不动、不扩，按单独 task 迁移到 HTTP。

## 命名约定

- **命名空间**：`Ruoyu.Study.Homework.Domain.*`（领域）；`Ruoyu.Study.Homework.Service.*`（HTTP 端点 / 基础设施）。
- **HTTP 端点类**：`NormalHttpEndpoints`（static partial，9 个 Normal 端点）+ `PeriodicCheckInEndpoints`（5 个打卡）。
- **端点方法**：动词开头，如 `CreateAsync` / `GetAsync` / `SubmitAsync` / `ReviewAsync`。
- **请求/响应 DTO**：`XxxRequest` / `XxxResponse`，JSON 序列化（camelCase）。
- **gRPC 存量类**：`HomeworkServiceImpl`（不动、不扩）；proto-generated DTO 仅在迁移窗口期使用。

## HTTP 响应信封

```json
// 成功
{ "success": true, "data": { ... } }

// 失败
{ "success": false, "errorCode": "HOMEWORK_NOT_FOUND", "message": "..." }
```

- `data` 可为 null（查询不存在时 success=true, data=null 是**禁止的** — 此时返回 success=false + errorCode）。
- `message` 面向终端用户可读（中文 / 英文按项目统一，现有 HomeworkServiceImpl 异常消息使用中文，迁移期保留）。

## 错误消息约定

| 场景 | HTTP | errorCode |
|------|------|-----------|
| 参数无效 | 400 | `HOMEWORK_STUDENT_IDS_REQUIRED` / `HOMEWORK_INVALID_SUBJECT` / ... |
| 越权 | 403 | `HOMEWORK_NOT_OWNER` / `HOMEWORK_FORBIDDEN` |
| 资源不存在 | 404 | `HOMEWORK_NOT_FOUND` / `HOMEWORK_DETAIL_NOT_FOUND` |
| 业务冲突 | 409 | `HOMEWORK_ALREADY_REVIEWED` |
| 内部错误 | 500 | `HOMEWORK_INTERNAL` |

完整表见 02-SPEC.md §3。

## 日志约定

| 场景 | 级别 | 消息模板 |
|------|------|---------|
| 创建作业 | Information | `Homework {Id} created for student {StudentId} by teacher {TeacherId}` |
| 提交作业 | Information | `Student {StudentId} submitted homework {Id} (images={Count})` |
| 批阅作业 | Information | `Teacher {TeacherId} reviewed homework {Id} score={Score}` |
| 删除作业 | Warning | `Homework {Id} deleted by {ActorId}` |
| 打卡提交 | Information | `Student {StudentId} checked in on {Date} for homework {Id}` |
| 逾期打卡 | Warning | `Student {StudentId} late check-in on {Date} for homework {Id} penalty={Penalty}` |
| 评分计算 | Debug | `Scoring homework {Id} student {StudentId}: completion={Pct}% score={Score}` |

## 领域层约定

1. **Domain Service 不直接执行 SQL**：数据访问通过仓储接口。
2. **评分引擎 static**：`CalculateScore` 为 `internal static` 方法，输入纯值类型，便于 UT 直接调用。
3. **图片路径不校验存在性**：Domain Service 只接收 `image_paths: string[]`，不调用 OSS 验证文件是否存在（避免 I/O 耦合）。
4. **幂等 upsert**：DailySubmit 在 Domain Service 内先 `GetAsync(homeworkId, studentId, date)`，null 则 `AddAsync` 否则 `UpdateAsync`。DB UNIQUE 约束作为最后一道防线。

## 端点层约定

1. **身份解析优先**：从 JWT claim 解析 `studentId` / `teacherId`，HTTP body 中的 `student_id` 字段仅用于 admin 为自己学生操作场景。
2. **分页**：列表端点必须接受 `page` (default 1) + `size` (default 20, max 100)，返回 `data.items[]` + `data.pageMeta`。
3. **作业类型分支**：端点在入口处校验 `homework.homework_type`（DailySubmit 仅 PeriodicCheckIn，Submit 仅 Normal），类型不匹配返回 400。
4. **禁用 gRPC 拦截器**：迁移完成后，Program.cs 中 `AddGrpc()` / `MapperGrpcService<HomeworkServiceImpl>()` 调用移除；迁移窗口期保留但标注 deprecated。

## 图片上传约定

- HTTP API **不接受 base64**。前端通过 student 服务 OSS presigned URL 流程上传，获得 `image_paths` 后随 submit body 传回。
- Normal 作业：图片路径直接落到 `homework_detail.image_paths`。
- PeriodicCheckIn 打卡：按天落到 `homework_daily_submission.image_paths`，OSS 路径建议 `uploads/homework_daily/{homework_id}/{student_id}/{date}/`。

## 代码风格

- 文件作用域命名空间，移除未用 `using`。
- 异步方法 `Async` 后缀，避免 `async void`。
- 注释/日志/异常消息用中文（继承现有 HomeworkServiceImpl 习惯，迁移到 HTTP 时保留；未来可统一为英文 + i18n DisplayName）。
- 构造函数注入依赖与 DI 容器注册顺序一致。
- `IHomeworkRepository` 等仓储接口注册为 **Scoped**；`HomeworkDomainService` 注册为 **Scoped**。

## 命名规范

- C# 类型：`PascalCase`。
- 数据库列：蛇形 (`homework_type`, `period_days`, `image_paths`)。
- JSON DTO：camelCase (`homeworkType`, `periodDays`, `imagePaths`)。
- 枚举值：`UPPER_SNAKE` (`HOMEWORK_STATUS_PENDING`)。
- PeriodicCheckIn 评分模型：`completion_rate` | `daily_avg` | `manual`。

## 测试命名规范

- `[Method]_[Scenario]_[ExpectedBehavior]`。
- 异常断言使用 `FluentAssertions` (`Should().ThrowAsync<HomeworkNotFoundException>()`)。
- Mock 仓储通过 Moq `Mock<IHomeworkRepository>`；DomainService 用真实实例 + Mock 仓储（不抽接口）。
- 禁止连接真实 OSS / SQLite 跑 UT；集成测试需 TestContainerLocal。
