# MistakeReviewBff.Shared — 错题审核共享库

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/`

引用方：teacher_portal

提供错题列表、详情、图片读取、重新分析等 6 个端点，通过 `ISubjectResolver` 接口解耦科目权限；宿主 Portal 负责教职身份校验（见[授权模型](#授权模型)）。

## 端点清单（6 个）

| 方法 | 路径 | 用途 | 实现位置（行号） |
|------|------|------|-----------------|
| GET | `/api/mistake/list` | 学生错题列表 | `MistakeReviewController.cs:51` |
| GET | `/api/mistake/{id}/images/{index}` | Read a question image within student and subject scope | `MistakeReviewController.cs:168` |
| GET | `/api/mistake/{id}` | 错题详情 | `MistakeReviewController.cs:197` |
| POST | `/api/mistake/{id}/reanalyze` | 重新分析（需 `studentId` 查询参数） | `MistakeReviewController.cs:285` |
| GET | `/api/mistake/reanalyze/jobs` | 批量查询 Job 状态 | `MistakeReviewController.cs:384` |
| GET | `/api/mistake/reanalyze/active-jobs` | 活跃 Job | `MistakeReviewController.cs:447` |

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

## 授权模型

本节是 Teacher Portal 上这 6 个端点的授权规则（IKMFVO）。

1. **教职身份**：宿主 Portal 注册的 `StaffPortalAuthorizationFilter` 要求本 Portal 登记的教职人员（Teacher Portal 为教师），在模型绑定前执行；否则返回 403 `STAFF_FORBIDDEN`，校验不可用时返回 503 `STAFF_CHECK_UNAVAILABLE`，均不调用 Mistake 或 Student。规则见 [教职 Portal 的共享错题端点授权](../authentication.md#教职-portal-的共享错题端点授权)。
2. **科目**：通过教职身份校验后，按 `ISubjectResolver` 返回的授权科目执行：

| 端点 | 科目规则 |
|---|---|
| `list` | Results are limited to the reviewer’s authorized subjects. |
| `GET /api/mistake/{id}` | 读取错题后，科目不在授权科目内返回 403 `MISTAKE_SUBJECT_FORBIDDEN` |
| `{id}/reanalyze` | 原有行为：错题科目不在授权科目内返回 200 `success=false` "您没有该科目的操作权限" |
| `reanalyze/jobs`、`reanalyze/active-jobs` | 不按科目过滤；Mistake 只返回 reviewer 为当前调用者的 Job |

`MISTAKE_SUBJECT_FORBIDDEN` 的响应体固定为 `{ "success": false, "errorCode": "MISTAKE_SUBJECT_FORBIDDEN", "message": "您没有该科目的查看权限" }`。未分配任何科目的教职人员调用 `{id}` 时直接返回该 403，不调用 Mistake。

3. **按错题本身的学生执行**：`{id}/reanalyze` 发起分析时使用读取到的错题 `studentId`，查询参数中的 `studentId` 不再决定作用于哪个学生；错题缺少所属学生时返回 400，不执行后续写入。

执行顺序：教职身份 → 读取错题（沿用下方失败合同）→ 科目规则 → 写入；前一步失败或被拒绝时不会进入后续写入。

不保证的事项：教职人员仍可在授权科目内代任意学生操作；匿名 `GET /api/image` 仍按已知对象路径返回图片；Mistake 自身的逐资源授权默认关闭。

## reanalyze 端点的 studentId 要求

`POST /api/mistake/{id}/reanalyze` 仍强制要求 `studentId` 查询参数非空，缺少时返回 400 "缺少学生ID"。这个值只为兼容保留：分析任务始终按错题本身的 `studentId` 发起（见上节），因此前端传入的学生与错题所属学生不一致时（例如在待审核列表中审核其他学生的错题）也不会把任务挂到错误的学生上。

各 Portal 前端调用此端点时传入当前选择的学生：teacher_portal 通过共享 `useStudentContext().currentStudentId` 获取。

## DTO 定义

路径：`src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared/Models/MistakeReviewModels.cs`

主要类型：
- `MistakeListResponse` / `MistakeItem`
- `ReanalyzeMistakeRequest` / `ReanalyzeMistakeResponse` / `StartReanalyzeJobResponse` / `ReanalyzeJobStatusDto`
- `Mappings` 静态类（SubjectToName / GradeToName / SubjectsToNames）

## 依赖

- `Ruoyu.Study.MistakeBff.HttpClients`（Mistake HTTP Client `IMistakeHttpClient` + Student HTTP Client `IStudentHttpClient`）
- `Ruoyu.Study.Common`（共享常量）
- ASP.NET Core（Controller 基础设施）

## Mistake 结果与后续操作边界

6 个 action 共用 [Mistake HTTP 失败/取消合同](./MistakeBff.HttpClients.md)。合法列表为空和详情 404 保持原响应；普通内层 false 保持业务失败。应用 400/409 返回对应状态码及固定安全提示，其余未知/认证拒绝/合同或传输失败返回安全 502，不公开远端 message、body、异常、URI 或 signed URL。

reanalyze 的前置读取失败立即终止后续 Mistake 写入。调用方取消透传，并停止后续 I/O；响应未知不能宣称未提交或取消已回滚。

旧版审核、手动补录和退回端点（`review-detail`、`review-item`、`add-item`、`{id}/return`）已移除：它们唯一的前端调用方 `ReviewDetail.vue` 在 !372 取消跨学生待审列表后不再被挂载，待审错题改在 [Emenda 工作区](./EmendaExtraction.md) 内联确认或移除。其中 `add-item` 调用的 Emenda `POST /api/mistakes` 已随 Emenda 独立化移除。

共享 controller 测试及 Teacher 实际 Program 的 DI/HTTP 专项覆盖全部 action，包括发送/读取/RequestAborted 取消、并发请求隔离、故障停止后续 I/O 和 连接中断。回退须使用完整 Portal 版本；旧版本错误报告与新负向断言的边界见共享 HTTP client 文档。
