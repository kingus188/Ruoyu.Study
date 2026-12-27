# MistakeBff.HttpClients — HTTP Client 共享库

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/`

引用方：`MistakeReviewBff.Shared`、`MistakeUploadBff.Shared`、`PortalAuthBff.Shared`，以及两个 Portal 的业务 Controller。

## 存在原因

`MistakeReviewBff.Shared` 和 `MistakeUploadBff.Shared` 需要调用 Mistake 和 Student 服务的 HTTP API。将 HTTP Client + DTO 抽到一个独立共享库中，避免各 BFF 共享库重复定义类型，也方便 Portal 直接引用。

## 包含内容

### MistakeHttpClient (`IMistakeHttpClient`)

- 13 个 HTTP 方法，对应错题服务（现为外部仓库 Emenda，ADR-0031）HTTP 端点
- 包含所有 Mistake 相关 DTO（`MistakeItemDto`、`PendingReviewUploadDto` 等）
- 使用 `HttpClient` + JSON 序列化调用错题服务
- 调用方凭据：`AddMistakeHttpClient(baseAddress, apiKey)` 在 `apiKey` 非空时由 `MistakeApiKeyHandler` 为每个请求附加 `X-Emenda-Api-Key`——Emenda standalone 产品模式接受的唯一凭据；空值不附加任何头。类型化客户端（如 Portal 管理端 Console 客户端）通过 `AddMistakeApiKey(apiKey)` 获得相同行为。配置键 `MistakeService:ApiKey`（Portal appsettings + 部署脚本 `MISTAKE_API_KEY`，默认空）；凭据值不写日志。历史上的调用方 JWT 透传（`MistakeBearerPassThroughHandler`）已随服务退役移除，Portal 不再向错题提供方转发用户 Authorization 头。

### StudentSharedOriginals

User Portal uses this client to attach and read original images held by a specific student conversation. It sends `SharedOriginals:PortalKey` only to the configured `StudentService:Url` (HTTPS or loopback HTTP), without browser headers, redirects or retries. The historical upload gallery keeps its existing URLs. Its anonymous `/api/image` route never signs the `uploads/originals/` namespace. See [Learning tools](../../../user_portal/docs/modules/AiTutor/LearningTools.md) for configuration and authorization.

### StudentHttpClient (`IStudentHttpClient`)

- Portal HTTP client for uploads, upload records, account lookup, default student, open subjects and homework images. Emenda owns the polling client.
- 包含 Student 调用所需 DTO（`StudentInfoDto`、`UploadRecordDto`、`PresignedUrlResult` 等）
- 使用 `HttpClient` + JSON 序列化调用 Student 服务

原 Admin 专用的学生 CRUD、账户绑定写入、开放学科设置、全量上传记录查询与图片管理客户端方法及其专用 DTO 已移除。Student 服务端对应 HTTP 端点继续保留，不受本共享库裁剪影响：Ruoyu.Admin 停用（ADR-0030）后，User Portal 管理端以自己的 `ConsoleStudentClient` 调用它们。

### Homework downloads

After the portal verifies access, `HomeworkFileResult` streams worksheet PDFs, practice PDFs and photos, and homework annotation JPEGs to the HTTP response. The upstream client timeout covers the body and a browser disconnect cancels the copy. Successful responses must have the expected media type. A mismatch returns 502 before writing bytes. A failed transfer after headers have been sent aborts the response. Files use `private, no-store`.

## 依赖

- `Microsoft.AspNetCore.App` FrameworkReference — 提供 `AddHttpClient` DI 扩展（`Microsoft.Extensions.Http`）与结构化日志（`Microsoft.Extensions.Logging.Abstractions`）；.NET 10 升级后 SDK 将这两项显式 PackageReference 标记为冗余（NU1510）并移除，API 仍可用

## 固定 HTTP 合同与实际消费验证

13 个 Mistake 方法引用同一 embedded v3 artifact（本库 `Contracts/mistake-http-v3.json`）；机器合同由外部仓库 Emenda 发布并主责（ADR-0031），本库持有的是 consumer 快照副本与纯 schema 校验器 `Contracts/MistakeHttpContract.cs`（vendor 副本参与编译），不引用服务 DTO、Domain 或 Database。当前 producer v3 沿用 v2 的可信退回身份、持久 Capturing 与 Admin 安全状态读取，仅登记合法 LegacyReturns 开启后的恢复可用性；历史 v1/v2 bytes 原样保留供核对。默认认证开关没有改变，所有 Rejected 仍必须校验操作身份。

### Docker 构建输入

两个 Portal API 的 Docker 构建上下文必须使用仓库根目录。合同工件（`Contracts/MistakeHttpContract.cs` 与 v1/v2/v3 JSON）已作为 vendor 副本随本库目录一起进入版本库，`COPY src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients/` 整目录复制即可完成发布，不再依赖 Mistake 服务树（ADR-0031）。

## 失败与取消边界

所有方法共享一次请求、一次结果分类。在 compatibility、已配置 strict 与 resource 模式中，合法 200 DTO（Review 也可为合法 202）保持原形；合法空列表仍成功，详情实际 404 返回 null，合法空 presigned URL 由图片代理返回 404。外层 true 不能覆盖内层 false：Delete、legacy complete-review 及其他领域失败保留 false。Review 202 必须带 operationId、合法 pending returnState、return_pending 和内层 false，固定提示“退回处理中，请稍后重试”；只有 durable Completed 的 200/内层 true 才成功。

合法应用 MessageError/IntakeError 的 400、409 抛出 `MistakeFailureException`，供 Portal 保留相同状态码和固定提示。其他状态（包括 provider 401/403、不适用的 404、429、5xx、3xx）、ProblemDetails、空或非 JSON body、媒体错误、缺字段/type/enum、矛盾 pending、传输失败及非调用方 timeout 统一为安全 502。provider 401 不转为 Portal 登录 401；不使用认证失败到成功空列表的回退。

异常只包含固定分类/提示，不保留远端 body/message、原异常或 InnerException。客户端日志只记录固定 FailureKind；该 typed client 关闭自动 URI 日志和重定向，不自动 retry/fallback。DELETE 使用显式零字节内容，避免运行时在响应断开后重发 bodyless DELETE；请求 payload 仍为空。写入后响应未知不能据此宣称未提交。

调用方 CancellationToken / RequestAborted 的预取消、发送中取消和读取中取消均透传安全 OperationCanceledException，停止后续 I/O。timeout 仍为 502；取消不承诺服务端回滚。以上边界适用于 Mistake client；Student 的严格上传记录查询边界见下节，其他原有方法保持原样。

## Student 上传记录严格查询

`IStudentHttpClient.GetUploadRecordStrictAsync(studentId, recordId, ct)` 使用现有 `GET /api/students/{studentId}/uploads/{recordId}`，分别转义两个路径段。仅实际 HTTP 404 返回 null；200 必须有成功 envelope、非空记录、与请求 GUID 身份一致的记录 ID 及合法状态 1–5。GUID 大小写或其他有效拼写不改变身份。非 200/404、超时、网络故障、JSON/类型错误、空或不匹配记录、未知状态抛出固定消息的 `UploadRecordLookupException`，不携带远端响应、URL、原异常或内部异常，不重试；该方法独立使用禁用自动 URI 日志和重定向的具名 HttpClient，不改变旧方法的传输设置；调用方取消透传。

共享 `batch-status` 使用该方法，避免把不可用或部分列表当作不存在。原 `GetUploadRecordAsync`、列表方法及其其他调用方合同保持原样。本方法没有数据写入，回退只需还原客户端、BFF 与对应文档，不涉及数据回滚。

## 验证与回退

`StudentUploadRecordLookupTests` 用实际 HttpMessageHandler 覆盖严格 Student 查询的合法状态、404、错误/载荷矩阵、路径转义、GUID 身份与取消；`BatchStatusLookupTests` 用真实共享控制器 HTTP 和实际客户端覆盖超过 100/500 条、重复顺序与整批失败。

`common/test/Ruoyu.Study.MistakeBff.HttpClients.Tests/` 对全部 13 个具体方法执行固定合同、合法结果、错误矩阵、合成敏感 canary、三阶段取消、并发隔离与真实 TCP 断响应不重发测试。User、Teacher 实际 Program 的 HTTP 测试通过 DI typed client 验证 13 个不同 action（User 3、共享 Review 9、共享图片 1），展开为 User 4 / Teacher 10 共 14 个实际入口。provider 实际 host 的 compatibility/strict/resource 代表测试与故障 wire 注入分别记录。

旧版本共享客户端按当时规格保留列表 HTTP failure-to-empty 和原调用方异常路径；这是历史行为。完整 Portal binary 回退会恢复旧错误报告，不能宣称回退后仍满足这里的新负向断言。回退不得放松 producer 严格入口、managed 数据与永久来源 pins。协议发布/业务验证入口见上述权威合同。


## Lifecycle consumer contract (mistake-http-v15)

The v15 read contract adds an optional examId list filter and sourceExam detail. The filtered client requires the provider to echo the requested exam ID, so a provider that ignores the filter cannot return an unrelated list.

The current learner list uses the read-only filter `LearnerVisible=4`: confirmed mistakes. It is not a persisted review status. List/detail responses explicitly use the vendored Emenda `mistake-http-v15.json` validator (`Emenda.HttpContracts`), while legacy upload/write callers retain the existing v3 validator namespace. The source-owned v15 document is vendored byte-for-byte from Emenda; no Compile links or deleted service source tree are required. Historical v1/v2/v3/v5/v7/v9/v10 artifacts remain immutable (only v1, v2, v3 and v15 are embedded). `python3 tests/contracts/check_mistake_http.py` checks the existing v3 gate; `--check-v5` separately checks the historical v5 transition against product v4.

v11 retires Emenda conversation collection: the conversation routes, `conversationSource`, `conversationActive` and the `conversation` source kind are gone, and every content image has `role` `question`. Portal no longer reads conversation snapshots, attempts or saved analyses.

### Unified mistake source

v7 added two required members to every `MistakeItemDto`: `sourceKind` (`extraction` or `legacy` since v11) and `content`, the question in one shape for every source (`statement`, `studentAnswer`, `referenceAnswer`, `explanation`, `evidence`, `knowledgePoints`, and `images[i]` with `path`, `role` and `box`). `content.images[i]` describes `sourceRegions[i]`. Emenda withholds extraction text unless the item is pending review or confirmed, exactly as it did for the v6 `analysisSnapshot`. Portal reads them as follows:

- Source checks use `MistakeSourceKind` (`IsManaged` routes extraction pictures through the per-mistake image route) instead of the `extract:` prefix.
- Question text comes from `content`. The learner detail shows it for every source and the learner list for extraction mistakes; the tutor source view and the tutor `read_mistake` detail no longer carry it (it was conversation-only).
- The tutor detail labels image `i` with `content.images[i].role`. A response whose images do not match its regions is rejected.
- `MistakeImages.IsRetiredConversationPath` keeps refusing the retired `mistakes/conversation/` prefix on the anonymous `/api/image` route.

List and detail image projections preserve Emenda’s display, strip, fullscreen and original choices on local Portal routes. The BFF exposes ordered `imageUrls`, `thumbnailUrls`, `fullscreenUrls` and `originalUrls` on archive details. Repeated regions keep their original indexes.

List and detail reads remain compatible with Emenda v0.1.1-rc.19 or later (the first release serving v7): against an older Emenda, list and detail reads fail with `invalid_contract`. Deploy Emenda first.



Extraction and conversation mistake images use `MistakeImages`: URLs point at the authenticated item/image route with an optional display `size`, and the bytes come from Emenda's caller-scoped `GET /api/mistakes/{id}/images/{index}?size=` through `IEmendaHttpClient.ReadMistakeImageAsync`, so no storage URL is signed or reaches the browser. `EmendaImageSize` is the closed size vocabulary (full/medium/small/thumbnail; large aliases full). Student reads reauthorize the current canonical Student association; staff reads retain the existing staff/subject gates. All three Portal hosts register the redirect/cookie-disabled image client. Anonymous shared signing rejects the normalized conversation namespace without changing legacy upload images.

The Portal no longer calls practice routes. Schema v28 in Emenda retires practice storage and the v9 contract removes its operations. Deploy the Portal update before upgrading the service.

## Exam reports

`EmendaHttpClient.ReportAsync` targets the [Emenda private report API v1](https://github.com/philfanzhou/Emenda/blob/main/docs/Integration/ExamAnalysisProvider.md#private-portal-report-api-v1). Reuse the portal-specific Emenda configuration and student assertion signer. Configure the respective reader and editor caller names in Emenda, bind the evidence owner to the archive and use the same evidence scope for the existing v15 mistake reads. No credentials enter the browser. Sign each exact path, method, student and trusted actor. Never forward an arbitrary URL, actor, raw provider error or unrestricted report payload.

Require `X-Emenda-Report-Version: 1`, bound JSON size and explicit document profile. The [portal routes](MistakeReviewBff.md#exam-report-and-corrections-routes) return a typed projection without extraction jobs, storage paths, review evidence, edit tokens or private publication metadata. `ExamCorrections` uses the confirmed filter with the current paper ID. Verify the echoed exam ID, page counts, item ownership, confirmation and subject on every page. A supplied item-level exam ID must also match.
