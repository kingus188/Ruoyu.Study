# MistakeReviewBff.Shared — 错题审核共享库

路径：`src/services/ruoyu.common/src/Ruoyu.Study.MistakeReviewBff.Shared/`

引用方：teacher_portal、assistant_portal

提供错题审核、查看、重新分析等 11 个端点，通过 `ISubjectResolver` 接口解耦科目权限。

## 端点清单（11 个）

| 方法 | 路径 | 用途 | 实现位置（行号） |
|------|------|------|-----------------|
| GET | `/api/mistake/pending-items` | 待审核错题条目分页 | `MistakeReviewController.cs:38` |
| GET | `/api/mistake/pending-reviews` | 待审核上传列表 | `MistakeReviewController.cs:215` |
| GET | `/api/mistake/review-detail/{sourceUploadId}` | 审核详情 | `MistakeReviewController.cs:293` |
| POST | `/api/mistake/review-item` | 审核单条错题（确认/退回） | `MistakeReviewController.cs:345` |
| POST | `/api/mistake/add-item` | 手动补录错题 | `MistakeReviewController.cs:416` |
| GET | `/api/mistake/list` | 学生错题列表 | `MistakeReviewController.cs:453` |
| GET | `/api/mistake/{id}` | 错题详情 | `MistakeReviewController.cs:557` |
| POST | `/api/mistake/{id}/reanalyze` | 重新分析（需 `studentId` 查询参数） | `MistakeReviewController.cs:624` |
| GET | `/api/mistake/reanalyze/jobs` | 批量查询 Job 状态 | `MistakeReviewController.cs:706` |
| GET | `/api/mistake/reanalyze/active-jobs` | 活跃 Job | `MistakeReviewController.cs:760` |
| POST | `/api/mistake/{id}/return` | 退回错题 | `MistakeReviewController.cs:806` |

## ISubjectResolver 接口

路径：`src/services/ruoyu.common/src/Ruoyu.Study.MistakeReviewBff.Shared/ISubjectResolver.cs`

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

## reanalyze 端点的 studentId 要求

`POST /api/mistake/{id}/reanalyze` 强制校验 `studentId` 查询参数非空：

```csharp
if (string.IsNullOrWhiteSpace(studentId))
{
    return BadRequest(new ReanalyzeMistakeResponse { Success = false, Message = "缺少学生ID" });
}
```

各 Portal 调用此端点时必须传入 `studentId`：
- teacher_portal：从 `selectedStudent.value?.id` 获取（学生选择器）
- assistant_portal：从 `targetStudentId.value` 获取（手动输入的目标学生 ID）

## DTO 定义

路径：`src/services/ruoyu.common/src/Ruoyu.Study.MistakeReviewBff.Shared/Models/MistakeReviewModels.cs`

主要类型：
- `MistakeListResponse` / `MistakeItem`
- `PendingReviewItemDto` / `PendingReviewItemListResponse` / `PendingReviewUploadItem` / `PendingReviewListResponse`
- `ReviewMistakeItemRequest` / `ReturnMistakeRequest`
- `ReanalyzeMistakeRequest` / `ReanalyzeMistakeResponse` / `StartReanalyzeJobResponse` / `ReanalyzeJobStatusDto`
- `AddMistakeItemApiRequest` / `SourceRegionItem` / `BoundingBoxItem`
- `Mappings` 静态类（SubjectToName / GradeToName / ReviewStatusToName 等）

## 依赖

- `Ruoyu.Study.MistakeBff.GrpcClients`（Mistake HTTP Client `IMistakeHttpClient` + Student HTTP Client `IStudentHttpClient`）
- `Ruoyu.Study.Common`（共享常量）
- ASP.NET Core（Controller 基础设施）
