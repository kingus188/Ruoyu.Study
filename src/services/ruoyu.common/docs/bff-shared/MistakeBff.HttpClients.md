# MistakeBff.HttpClients — HTTP Client 共享库

路径：`src/services/ruoyu.common/src/Ruoyu.Study.MistakeBff.HttpClients/`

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

## UT

- 客户端本身无业务逻辑，不单独写 UT
- 各 BFF 共享库的 UT 通过 mock `IMistakeHttpClient` / `IStudentHttpClient` 间接覆盖
