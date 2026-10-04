# MistakeBff.HttpClients — HTTP Client 共享库

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/`

引用方：`MistakeReviewBff.Shared`、`MistakeUploadBff.Shared`（不直接被 Portal 引用）

## 存在原因

`MistakeReviewBff.Shared` 和 `MistakeUploadBff.Shared` 需要调用 Mistake 和 Student 服务的 HTTP API。将 HTTP Client + DTO 抽到一个独立共享库中，避免各 BFF 共享库重复定义类型，也方便 Portal 直接引用。

## 包含内容

### MistakeHttpClient (`IMistakeHttpClient`)

- 14 个 HTTP 方法，对应 Mistake 服务 HTTP 端点
- 包含所有 Mistake 相关 DTO（`MistakeItemDto`、`PendingReviewUploadDto`、`ReanalyzeJobDto` 等）
- 使用 `HttpClient` + JSON 序列化调用 Mistake 服务

### StudentHttpClient (`IStudentHttpClient`)

- 25+ 个 HTTP 方法，对应 Student 服务 HTTP 端点
- 包含所有 Student 相关 DTO（`StudentDto`、`UploadRecordDto`、`PresignedUrlResult` 等）
- 使用 `HttpClient` + JSON 序列化调用 Student 服务

## 依赖

- `Microsoft.Extensions.Http` — `AddHttpClient` DI 扩展
- `Microsoft.Extensions.Logging.Abstractions` — 结构化日志

## 固定 HTTP 合同与实际消费验证

14 个 Mistake 方法引用 [mistake-http-v1](../../../services/ruoyu.mistake/docs/Integration/MachineHttpContract.md) 的同一 embedded artifact；只 source-link 纯 schema 校验器，不引用服务 DTO、Domain 或 Database。反序列化前检查必需字段、type/null、数值 enum 与 managed pending；添加字段仍可忽略，JsonException/取消沿原调用方失败路径传播。普通列表旧 HTTP failure-to-empty 映射不在此改写。

Delete 保留内层 success，不能以外层 true 代表已删除。Review 镜像保留 operationId/returnState/confirmedRecordId/errorKind，202 内层 false 及固定提示与 Completed200 true 保持原可见语义。

`common/test/Ruoyu.Study.MistakeBff.HttpClients.Tests/MistakeHttpContractConsumerTests.cs` 对每个具体方法验证请求、nullable/缺失/type/enum/error/取消；ReviewBFF 的 managed 测试通过实际 DI 注册 MistakeHttpClient 解析 HTTP，不用 mock IMistakeHttpClient 代替解析。其他业务逻辑测试仍可 mock 接口；provider wire、发布资源与差异检查入口见上述权威合同。
