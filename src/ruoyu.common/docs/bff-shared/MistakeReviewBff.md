# MistakeReviewBff.Shared — 错题审核共享库

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/`

引用方：teacher_portal、assistant_portal

提供错题审核、查看、重新分析等 11 个端点，通过 `ISubjectResolver` 接口解耦科目权限；宿主 Portal 负责教职身份校验（见[授权模型](#授权模型)）。

## 端点清单（11 个）

| 方法 | 路径 | 用途 | 实现位置（行号） |
|------|------|------|-----------------|
| GET | `/api/mistake/pending-items` | 待审核错题条目分页 | `MistakeReviewController.cs:47` |
| GET | `/api/mistake/pending-reviews` | 待审核上传列表 | `MistakeReviewController.cs:226` |
| GET | `/api/mistake/review-detail/{sourceUploadId}` | 审核详情 | `MistakeReviewController.cs:315` |
| POST | `/api/mistake/review-item` | 审核单条错题（确认/退回） | `MistakeReviewController.cs:383` |
| POST | `/api/mistake/add-item` | 手动补录错题 | `MistakeReviewController.cs:469` |
| GET | `/api/mistake/list` | 学生错题列表 | `MistakeReviewController.cs:518` |
| GET | `/api/mistake/{id}` | 错题详情 | `MistakeReviewController.cs:631` |
| POST | `/api/mistake/{id}/reanalyze` | 重新分析（需 `studentId` 查询参数） | `MistakeReviewController.cs:714` |
| GET | `/api/mistake/reanalyze/jobs` | 批量查询 Job 状态 | `MistakeReviewController.cs:813` |
| GET | `/api/mistake/reanalyze/active-jobs` | 活跃 Job | `MistakeReviewController.cs:876` |
| POST | `/api/mistake/{id}/return` | 退回错题 | `MistakeReviewController.cs:931` |

## ISubjectResolver 接口

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/ISubjectResolver.cs`

科目权限通过接口解耦，各 Portal 实现自己的 Resolver：

```csharp
public interface ISubjectResolver
{
    List<int> GetSubjectIds(ClaimsPrincipal user);
}
```

| 实现 | 位置 | 数据源 | 行为 |
|------|------|--------|------|
| `TeacherSubjectResolver` | teacher_portal | `teacher_subjects` 表 | 返回教师授权科目 |
| `AssistantSubjectResolver` | assistant_portal | `assistant_subjects` 表 | 返回助教授权科目 |

## 授权模型

本节是 Teacher Portal 与 Assistant Portal 上这 11 个端点的授权规则（IKMFVO）。

1. **教职身份**：宿主 Portal 注册的 `StaffPortalAuthorizationFilter` 要求本 Portal 登记的教职人员（Teacher Portal 为教师，Assistant Portal 为助教），在模型绑定前执行；否则返回 403 `STAFF_FORBIDDEN`，校验不可用时返回 503 `STAFF_CHECK_UNAVAILABLE`，均不调用 Mistake 或 Student。规则见 [教职 Portal 的共享错题端点授权](../authentication.md#教职-portal-的共享错题端点授权)。
2. **科目**：通过教职身份校验后，按 `ISubjectResolver` 返回的授权科目执行：

| 端点 | 科目规则 |
|---|---|
| `pending-items`、`pending-reviews`、`list` | 只返回授权科目内的数据；只把授权科目（或其与请求科目的交集）传给 Mistake。未分配科目时 `pending-items`/`pending-reviews` 返回空结果且不调用 Mistake，`list` 返回 200 `success=false` "未分配科目，请联系管理员" |
| `GET /api/mistake/{id}` | 读取错题后，科目不在授权科目内返回 403 `MISTAKE_SUBJECT_FORBIDDEN` |
| `review-detail/{sourceUploadId}` | 只返回授权科目内的条目（同一上传可能混有多个科目） |
| `add-item` | 请求的 `subject` 不在授权科目内返回 403 `MISTAKE_SUBJECT_FORBIDDEN`，不调用 Mistake |
| `{id}/return` | 读取错题后、删除之前检查错题科目，不在授权科目内返回 403 `MISTAKE_SUBJECT_FORBIDDEN`，不删除、不标记 |
| `review-item` | 请求带 `subject`（改科目）时，该值必须在授权科目内；无论是否带 `subject`，都先读取错题，错题当前科目也必须在授权科目内（IKMMZ1）。任一不满足返回 403 `MISTAKE_SUBJECT_FORBIDDEN`，不调用审核写入。授权科目之间的改科目仍允许；错题不存在返回 404 |
| `{id}/reanalyze` | 原有行为：错题科目不在授权科目内返回 200 `success=false` "您没有该科目的操作权限" |
| `reanalyze/jobs`、`reanalyze/active-jobs` | 不按科目过滤；Mistake 只返回 reviewer 为当前调用者的 Job |

`MISTAKE_SUBJECT_FORBIDDEN` 的响应体固定为 `{ "success": false, "errorCode": "MISTAKE_SUBJECT_FORBIDDEN", "message": "您没有该科目的查看权限" }`。未分配任何科目的教职人员调用 `{id}`、`review-detail`、`review-item`、`add-item`、`{id}/return` 时直接返回该 403，不调用 Mistake。

3. **按错题本身的学生执行**：`{id}/return` 标记上传记录退回、`{id}/reanalyze` 发起分析时，都使用读取到的错题 `studentId`，查询参数中的 `studentId` 不再决定作用于哪个学生；错题缺少所属学生时返回 400，不执行后续写入。

执行顺序：教职身份 → 读取错题（沿用下方失败合同）→ 科目规则 → 写入；前一步失败或被拒绝时不会进入后续写入。

不保证的事项：教职人员仍可在授权科目内代任意学生操作；匿名 `GET /api/image` 仍按已知对象路径返回图片；Mistake 自身的逐资源授权默认关闭；`return` 中“删除成功但 Student 标记失败”的旧一致性边界不变（见下文）。

## reanalyze 端点的 studentId 要求

`POST /api/mistake/{id}/reanalyze` 仍强制要求 `studentId` 查询参数非空，缺少时返回 400 "缺少学生ID"。这个值只为兼容保留：分析任务始终按错题本身的 `studentId` 发起（见上节），因此前端传入的学生与错题所属学生不一致时（例如在待审核列表中审核其他学生的错题）也不会把任务挂到错误的学生上。

各 Portal 前端调用此端点时传入当前选择的学生：teacher_portal 与 assistant_portal 都通过共享 `useStudentContext().currentStudentId` 获取。

## DTO 定义

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/Models/MistakeReviewModels.cs`

主要类型：
- `MistakeListResponse` / `MistakeItem`
- `PendingReviewItemDto` / `PendingReviewItemListResponse` / `PendingReviewUploadItem` / `PendingReviewListResponse`
- `ReviewMistakeItemRequest` / `ReturnMistakeRequest`
- `ReanalyzeMistakeRequest` / `ReanalyzeMistakeResponse` / `StartReanalyzeJobResponse` / `ReanalyzeJobStatusDto`
- `AddMistakeItemApiRequest` / `SourceRegionItem` / `BoundingBoxItem`
- `Mappings` 静态类（SubjectToName / GradeToName / ReviewStatusToName 等）

## 依赖

- `Ruoyu.Study.MistakeBff.HttpClients`（Mistake HTTP Client `IMistakeHttpClient` + Student HTTP Client `IStudentHttpClient`）
- `Ruoyu.Study.Common`（共享常量）
- ASP.NET Core（Controller 基础设施）

## Mistake 结果与后续操作边界

11 个 action 共用 [Mistake HTTP 失败/取消合同](./MistakeBff.HttpClients.md)。合法列表为空和详情 404 保持原响应；普通内层 false 保持业务失败。应用 400/409 返回对应状态码及固定安全提示，其余未知/认证拒绝/合同或传输失败返回安全 502，不公开远端 message、body、异常、URI 或 signed URL。

pending-items 任一来源取数失败，立即终止当前完整页的成功响应及后续来源读取，不能把已收集条目当作完整结果。review/reanalyze/return 的前置读取失败立即终止后续 Mistake/Student 写入；Return 删除返回 false 时不调用 Student Mark。legacy 删除成功后 Student Mark 失败的旧一致性边界仍存在，本合同不新增补偿或事务。调用方取消透传，并停止后续 I/O；响应未知不能宣称未提交或取消已回滚。

实际 HTTP 客户端按固定机器合同（Emenda 发布的 mistake-http-v3；本仓库消费方快照与校验器见 [MistakeBff.HttpClients](./MistakeBff.HttpClients.md)，ADR-0031）检查受管 review：202 内层 false 保留 operationId/returnState/errorKind 并显示“退回处理中，请稍后重试”，只有 durable Completed 的 200/内层 true 显示成功。不得以外层 success 或 HTTP 成功码代替终态；未知/缺失/矛盾字段进入安全 502。身份、reviewer 绑定、来源交接与永久 pins 沿原 producer guards。

共享 controller 测试及 Teacher/Assistant 实际 Program 的 DI/HTTP 专项覆盖全部 action，包括发送/读取/RequestAborted 取消、并发请求隔离、故障停止后续 I/O 和 TCP DELETE 断响应。回退须使用完整 Portal 版本；旧版本错误报告与新负向断言的边界见共享 HTTP client 文档。

## Pending queue counts

`GET /api/mistake/pending-items` additionally returns `allSubjectsTotal` and `subjectCounts`
(keyed by the teacher's authorized subject IDs, including zero counts). The BFF derives them
from the same authorized upload-summary traversal, then applies the requested subject filter
to the existing list/total/page. It never counts or fetches details outside authorized subjects.
Teacher Portal uses these aggregates instead of one extra list request per subject. Mistake
performs upload grouping, count and paging in PostgreSQL and propagates request cancellation
to database queries. The existing item ordering and pagination contract remains unchanged.

Pending-upload offsets use 64-bit arithmetic. A page beyond the grouped total returns an empty
list with the same total and skips the page query, including very large positive page numbers.
