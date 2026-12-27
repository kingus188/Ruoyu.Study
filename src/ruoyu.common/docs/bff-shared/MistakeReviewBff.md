# MistakeReviewBff.Shared — 错题审核共享库

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/`

引用方：teacher_portal

提供错题列表、详情、图片读取 3 个端点，通过 `ISubjectResolver` 接口解耦科目权限；宿主 Portal 负责教职身份校验（见[授权模型](#授权模型)）。

## Mistake item endpoints

| 方法 | 路径 | 用途 | 实现位置（行号） |
|------|------|------|-----------------|
| GET | `/api/mistake/list` | 学生错题列表 | `MistakeReviewController.cs:51` |
| GET | `/api/mistake/{id}/images/{index}` | Read a question image within student and subject scope | `MistakeReviewController.cs:168` |
| GET | `/api/mistake/{id}` | 错题详情 | `MistakeReviewController.cs:197` |

## ISubjectResolver 接口

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/ISubjectResolver.cs`

科目权限通过接口解耦，各 Portal 实现自己的 Resolver：

```csharp
public interface ISubjectResolver
{
    Task<List<int>> GetSubjectIdsAsync(ClaimsPrincipal user, CancellationToken ct);
}
```

| 实现 | 位置 | 数据源 | 行为 |
|------|------|--------|------|
| `TeacherSubjectResolver` | teacher_portal | `teacher_subjects` 表 | 返回教师授权科目 |

## 授权模型

本节是 Teacher Portal 上这 3 个端点的授权规则（IKMFVO）。

1. **教职身份**：宿主 Portal 注册的 `StaffPortalAuthorizationFilter` 要求本 Portal 登记的教职人员（Teacher Portal 为教师），在模型绑定前执行；否则返回 403 `STAFF_FORBIDDEN`，校验不可用时返回 503 `STAFF_CHECK_UNAVAILABLE`，均不调用 Mistake 或 Student。规则见 [教职 Portal 的共享错题端点授权](../authentication.md#教职-portal-的共享错题端点授权)。
2. **科目**：通过教职身份校验后，按 `ISubjectResolver` 返回的授权科目执行：

| 端点 | 科目规则 |
|---|---|
| `list` | Results are limited to the selected authorized subject. The optional integer query parameter `grade` filters confirmed items before counting and pagination. Values 1 through 12 select a grade. Zero or omission includes all grades. Invalid values return HTTP 400. |
| `GET /api/mistake/{id}` | 读取错题后，科目不在授权科目内返回 403 `MISTAKE_SUBJECT_FORBIDDEN` |

`MISTAKE_SUBJECT_FORBIDDEN` 的响应体固定为 `{ "success": false, "errorCode": "MISTAKE_SUBJECT_FORBIDDEN", "message": "您没有该科目的查看权限" }`。未分配任何科目的教职人员调用 `{id}` 时直接返回该 403，不调用 Mistake。

执行顺序：教职身份 → 读取错题（沿用下方失败合同）→ 科目规则；前一步失败或被拒绝时不返回错题内容。

不保证的事项：教职人员仍可在授权科目内代任意学生操作；匿名 `GET /api/image` 仍按已知对象路径返回图片；Mistake 自身的逐资源授权默认关闭。

## DTO 定义

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/Models/MistakeReviewModels.cs`

主要类型：
- `MistakeListResponse` / `MistakeItem`
- `Mappings` 静态类（SubjectToName / GradeToName / SubjectsToNames）

## 依赖

- `Ruoyu.Study.MistakeBff.HttpClients`（Mistake HTTP Client `IMistakeHttpClient` + Student HTTP Client `IStudentHttpClient`）
- `Ruoyu.Study.Common`（共享常量）
- ASP.NET Core（Controller 基础设施）

## Mistake 结果与后续操作边界

3 个 action 共用 [Mistake HTTP 失败/取消合同](./MistakeBff.HttpClients.md)。合法列表为空和详情 404 保持原响应；普通内层 false 保持业务失败。应用 400/409 返回对应状态码及固定安全提示，其余未知/认证拒绝/合同或传输失败返回安全 502，不公开远端 message、body、异常、URI 或 signed URL。

调用方取消透传，并停止后续 I/O。

旧版审核、手动补录和退回端点（`review-detail`、`review-item`、`add-item`、`{id}/return`）已移除：它们唯一的前端调用方 `ReviewDetail.vue` 在 !372 取消跨学生待审列表后不再被挂载，待审错题改在 [Emenda 工作区](./EmendaExtraction.md) 内联确认或移除。其中 `add-item` 调用的 Emenda `POST /api/mistakes` 已随 Emenda 独立化移除。

旧版根因重分析（`{id}/reanalyze`、`reanalyze/jobs`、`reanalyze/active-jobs`）也已移除：前端能力 `canLegacyReanalyze` 一直固定为 false，它们转发的 Emenda `/api/mistakes/{id}/reanalyze`、`/api/mistakes/reanalyze/jobs`、`/api/mistakes/reanalyze/active` 已在 Emenda #23 删除。按整次上传提示重新分析的现行能力见 [Emenda 工作区](./EmendaExtraction.md)。

共享 controller 测试及 Teacher 实际 Program 的 DI/HTTP 专项覆盖全部 action，包括发送/读取/RequestAborted 取消、并发请求隔离、故障停止后续 I/O 和 连接中断。回退须使用完整 Portal 版本；旧版本错误报告与新负向断言的边界见共享 HTTP client 文档。

## Teacher exam archive

`TeacherExamController` is in the staff-guarded assembly. Each request requires current staff membership, the current account-to-student mapping and a subject assignment. The teacher web client uses its own portal base. Routes below are relative to that base.

| Path (GET unless specified) | Scope and response |
|---|---|
| `/api/students/{student}/exams?page=1&subject=3` | The requested assigned subject, or the first assigned subject when omitted. Emenda filters before pagination. The BFF checks every returned row and returns the teacher’s subjects, paper fields and `hasMore`. |
| `/api/students/{student}/exams/{id}` | Current paper ID, title, subject, exam date, scores and page count. An unclassified or out-of-scope paper returns 404. |
| `PUT /api/students/{student}/exams/{id}/score` | Requires the current student link, assigned subject and scoreToken. Forwards only score, maxScore, scoreA, maxScoreA, scoreB, maxScoreB and scoreToken. The BFF derives the subject query from the current paper. Stale edits return 409. |
| `/api/students/{student}/exams/{id}/pages/{position}` | Recheck current paper metadata and one-based page bounds before reading any bytes. Use `size=thumbnail` for covers and the page strip, `size=medium` for display, and omit size for the stored original. |
| `/api/students/{student}/exams/{id}/annotations/summary` | One-based page positions with nonempty marks. |
| `/api/students/{student}/exams/{id}/pages/{position}/annotation` | The current version 1 document and edit token. The initial document has no marks and a null token. |

The last route also accepts PUT with `document` and the last acknowledged `baseEditToken`. The BFF supplies the teacher account ID and current authorized subject. Emenda checks that subject against the paper under a lock and rejects stale tokens with HTTP 409. The request budget is 2 MiB. Only page annotation responses have a 4 MiB JSON read limit. The API never accepts image paths for annotations.

The collection responses use no-store. Teacher routes omit job IDs and analysis results and leave the title, date, subject and originals read-only. Scores use extraction v27. The annotated PDF uses existing signed page and annotation reads independently for each page. Switching subjects or clearing the subject in the student archive changes access on subsequent requests.

Configure the Teacher Portal’s own enabled [Emenda client and trusted assertion signer](EmendaExtraction.md) for exam reads and annotation writes. `src/teacher_portal/start-api.sh` takes `TEACHER_EMENDA_STUDENT_ASSERTION_PRIVATE_KEY_FILE`, `TEACHER_EMENDA_STUDENT_ASSERTION_ISSUER`, `TEACHER_EMENDA_STUDENT_ASSERTION_AUDIENCE` and `TEACHER_EMENDA_CALLER_NAME`. The caller must match its Emenda API key and public-key registration. Missing signing configuration leaves exam reads unavailable. Existing mistake reads can still run independently.

Run the Teacher Portal solution tests and, with both portals built, `node tests/frontend/exam-archive.browser.cjs` and `node --test tests/frontend/teacher-exam-archive.browser.cjs`. The browser fixtures use synthetic data. Check the caller-bound signer against the paired service when deploying.

## Exam report and corrections routes

Both portals use `/api/students/{student:guid}/exams/{id:guid}`. Every request checks current learner mapping and reloads the exact paper. Teacher requests additionally require current staff membership, an assigned subject and a canonical authenticated account for signing. No subject or actor from the browser selects access. All responses use no-store.

| Suffix | Method | Access and response |
| --- | --- | --- |
| `/report/published?revision=N` | GET | Both. Omit revision for current. Returns publication metadata including stale, the safe document, visible sources and profile. |
| `/report/history` | GET | Both. Authorized publication entries in descending order. |
| `/corrections?page=N` | GET | Both. One-based page of 20 confirmed items, examId, pageMeta and hasMore. Each item contains id, statement, studentAnswer, referenceAnswer and explanation. |
| `/report/draft?revision=N` | GET | Teacher. Returns number, body, formatVersion and subject. Omit revision for the latest. |
| `/report/draft` | PUT | Teacher. Send expectedRevision (zero for creation), requestKey (UUID), formatVersion (1), body and reason. Returns the saved revision. |
| `/report/preview` | GET | Teacher. Resolves the latest saved draft and returns revision, published (absent for the first publication), fingerprint, document, sources and profile. |
| `/report/publish` | POST | Teacher. Send expectedRevision, nullable expectedPublished, fingerprint and requestKey from the explicit publish operation. Returns revision, publishedAt and fingerprint. |

Responses have a success flag and data. Preserve local text on 409, use currentRevision when supplied and reload before retrying with new content. Use the identical body and key to retry a lost response. A 422 may carry line and column. Stop on 403 or 404 and clear inaccessible content. Malformed responses produce 502. Unavailable or incompatible report providers produce 503. A missing or mismatched exam filter produces 503 with `EXAM_FILTER_UNSUPPORTED`. Never fall back to subject-wide results. See the [transport requirements](MistakeBff.HttpClients.md#exam-reports).

## Private PDF downloads

Set `EmendaService:ExamExportsEnabled` on each BFF after validating Emenda migration 49 and its [job service](https://github.com/philfanzhou/Emenda/blob/main/docs/Integration/ExamAnalysisProvider.md#private-pdf-jobs). Default off. Append these paths to the individual exam route.

| Suffix | Method | Data |
| --- | --- | --- |
| /exports/options | GET | Published and permitted draft revisions, compilation eligibility and omissions |
| /exports | POST | Send mode, exact revision or null for compilation and requestKey. Returns jobId, mode and revision |
| /exports/{jobId} | GET or DELETE | Read progress, length, digest and failure status or cancel |
| /exports/{jobId}/file | GET | Private application/pdf after repeat authorization |

The BFF derives a signed private binding from account and session claims. Family requests cannot select draft mode. The teacher BFF rechecks the paper subject and assignment before returning bytes. Both recheck learner access. The service limits a complete file to 128 MiB. Preserve request keys across network retries. For a terminal failed job use a new key only after checking the failure. The preview projection also returns optional ready and issues with code, severity and location. Pending item identities remain private.
