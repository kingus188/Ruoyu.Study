# Mistake Service 集成 — 设计说明

> ⚠️ 共享逻辑（端点实现、DTO、ISubjectResolver 接口、HTTP Client）已迁入 [MistakeReviewBff.Shared 共享库](../../../../ruoyu.common/docs/bff-shared/MistakeReviewBff.md)（HTTP Client 详见 [MistakeBff.HttpClients 共享库](../../../../ruoyu.common/docs/bff-shared/MistakeBff.HttpClients.md)）。本文档保留教师侧 BFF 数据流与前端设计说明；其中 `backend/Controllers/MistakeController.cs` 引用已过期，实际实现在共享库 `MistakeReviewController.cs`。

## 代码文件

```
backend/Controllers/MistakeController.cs  # 所有 Mistake gRPC 调用
backend/Program.cs                        # AddGrpcClient 注册
frontend/src/components/RecordList.vue    # 错题本前端组件
frontend/src/composables/useAuth.ts       # 认证与科目状态管理
```

## gRPC 客户端注册

```csharp
builder.Services.AddGrpcClient<MistakeGrpcService.MistakeGrpcServiceClient>(...)
```

## 关键设计决策

- 上传记录审核不再由 Teacher Portal 调用 CompleteUploadReview 收尾：该步骤已废弃（批量审核端点于 2026-06-20 移除；Emenda 对受管来源的 CompleteReview 返回 409）

## AI 重新分析：异步 Job 架构（已移除）

2026-06 引入的旧版根因重分析（BFF `reanalyze` 三个端点 + 前端 5 秒轮询 `useReanalyzePolling.ts`）已于 2026-11-30 移除：能力 `canLegacyReanalyze` 一直为 false，上游 Emenda 端点已在 Emenda #23 删除。现行按整次上传的重新分析见 [Emenda 工作区](../../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md)。

## 错题本查询优化（2026-06-19）

### 问题描述

1. 跨学科老师查询学生错题时，前端支持多选科目，但实际需求是单选
2. 前端只显示前10条记录，无法查看所有记录
3. 后端实现在内存中过滤和分页，效率低下

### 解决方案

#### 后端修改（MistakeController.cs）

参考 userportal 的实现方式，使用 gRPC 原生分页功能：

```csharp
[HttpGet("list")]
public async Task<IActionResult> MistakeList(CancellationToken cancellationToken)
{
    var studentId = Request.Query["studentId"].ToString();
    if (string.IsNullOrWhiteSpace(studentId))
    {
        return BadRequest(new MistakeListResponse { Success = false, Message = "缺少学生ID" });
    }

    var teacherSubjects = GetTeacherSubjects();
    if (teacherSubjects.Count == 0)
    {
        return Ok(new MistakeListResponse { Success = false, Message = "教师未分配科目，请联系管理员" });
    }

    var page = int.TryParse(Request.Query["page"], out var p) ? p : 1;
    var pageSize = int.TryParse(Request.Query["pageSize"], out var ps) ? ps : 10;
    if (pageSize <= 0) pageSize = 10;
    if (pageSize > 50) pageSize = 50;

    var subjectParam = Request.Query["subject"].ToString();
    int? selectedSubject = null;
    if (!string.IsNullOrWhiteSpace(subjectParam) && int.TryParse(subjectParam, out var subjectVal))
    {
        if (subjectVal > 0 && teacherSubjects.Contains(subjectVal))
        {
            selectedSubject = subjectVal;
        }
    }

    try
    {
        var grpcRequest = new GetMistakeItemListRequest
        {
            StudentId = studentId,
            Page = page,
            Size = pageSize,
            ReviewStatus = ReviewStatus.Confirmed,
        };

        if (selectedSubject.HasValue)
        {
            grpcRequest.Subject = selectedSubject.Value;
        }
        else
        {
            // 如果没有指定科目，使用教师的第一个科目
            grpcRequest.Subject = teacherSubjects.First();
        }

        var grpcResponse = await _mistakeClient.GetMistakeItemListAsync(grpcRequest, cancellationToken: cancellationToken);

        var totalCount = grpcResponse.PageMeta?.TotalCount ?? 0;
        var totalPages = pageSize > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 0;

        var items = grpcResponse.Items
            .Where(item => teacherSubjects.Contains(item.Subject))
            .Select(item =>
            {
                var firstRegion = item.SourceRegions.FirstOrDefault();
                var thumbnailUrl = firstRegion != null
                    ? $"/api/image?path={Uri.EscapeDataString(firstRegion.SourceImagePath)}&size=small"
                    : null;
                var imageUrl = firstRegion != null
                    ? $"/api/image?path={Uri.EscapeDataString(firstRegion.SourceImagePath)}&size=medium"
                    : null;

                return new MistakeItem
                {
                    Id = item.Id,
                    ReviewStatus = (int)item.ReviewStatus,
                    SourceUploadId = item.SourceUploadId,
                    CreatedAt = item.CreatedAt,
                    Subject = item.Subject,
                    SubjectName = Mappings.SubjectToName(item.Subject),
                    Grade = item.Grade,
                    GradeName = Mappings.GradeToName(item.Grade),
                    ThumbnailUrl = thumbnailUrl,
                    ImageUrl = imageUrl,
                    ImageCount = item.SourceRegions.Count,
                    ThumbnailUrls = item.SourceRegions
                        .Select(r => $"/api/image?path={Uri.EscapeDataString(r.SourceImagePath)}&size=small")
                        .ToList(),
                    ImageUrls = item.SourceRegions
                        .Select(r => $"/api/image?path={Uri.EscapeDataString(r.SourceImagePath)}&size=large")
                        .ToList(),
                };
            }).ToList();

        return Ok(new MistakeListResponse
        {
            Success = true,
            Total = totalCount,
            TotalPages = totalPages,
            Page = page,
            PageSize = pageSize,
            Data = items,
        });
    }
    catch (RpcException ex)
    {
        _logger.LogError(ex, "错题列表查询失败, StudentId: {StudentId}", studentId);
        return StatusCode(StatusCodes.Status502BadGateway);
    }
}
```

#### 前端修改（RecordList.vue）

1. 科目选择改为单选：
   - 移除多选逻辑，改为单选
   - 移除"全选"和"清除"按钮
   - 默认选择第一个科目

2. 增加每页显示数量选项：
   - 添加 pageSize 选择器（10/20/50）
   - 默认值改为 20

3. 分页控件保持不变，已经实现

#### 前端修改（useAuth.ts）

1. 移除 `selectedSubjects` 数组，改为 `selectedSubject` 单值
2. 移除 `toggleSubject`、`selectAllSubjects`、`clearSubjectSelection` 方法
3. 添加 `setSelectedSubject` 方法

### 与 userportal 的对比

| 功能 | userportal | teacherportal（修改后） |
|------|------------|------------------------|
| 科目筛选 | 单选（通过 subject 参数） | 单选（通过 subject 参数） |
| 分页 | 使用 gRPC 原生分页 | 使用 gRPC 原生分页 |
| 权限校验 | 无（学生只能看自己的） | 有（检查教师科目权限） |
| 接口路径 | GET /api/mistake/list | GET /api/mistake/list |

修改后，teacherportal 和 userportal 的错题查询接口实现方式一致，便于维护。
