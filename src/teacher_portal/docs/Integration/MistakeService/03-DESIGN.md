# Mistake Service 集成 — 设计说明

> ⚠️ 共享逻辑（端点实现、DTO、ISubjectResolver 接口、gRPC Client）已迁入 [MistakeReviewBff.Shared 共享库](../../../../../services/ruoyu.common/docs/bff-shared/MistakeReviewBff.md)（gRPC Client 详见 [MistakeBff.HttpClients 共享库](../../../../../services/ruoyu.common/docs/bff-shared/MistakeBff.HttpClients.md)）。本文档保留教师侧 BFF 数据流与前端设计说明；其中 `backend/Controllers/MistakeController.cs` 引用已过期，实际实现在共享库 `MistakeReviewController.cs`。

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

- ReviewMistakeItem 返回 removedImagePaths，由 Teacher Portal 决定是否调用 Student Service 清理
- 确认审核后检查上传记录下是否还有待审核条目，全部审核完则调用 CompleteUploadReview

## AI 重新分析：异步 Job 架构（2026-06 重构）

### 问题描述

旧版 `POST /api/mistake/{id}/reanalyze` 同步调用 VL API（60s 超时 × 2 次重试 = 最坏 3 分钟），教师点击后 UI 阻塞、刷新页面后丢失状态，体验差。

### 解决方案

改造为**异步任务模型**：

```
[Frontend]  POST /api/mistake/{id}/reanalyze
            ↓ (202 + jobId, < 200ms)
[BFF]       MistakeController.StartReanalyzeJob
            ↓ gRPC ReanalyzeMistakeItem（仅校验 + 写库）
[Mistake]   ReanalyzeJobService.StartJobAsync
            └─ 写 Job{Status=Pending} → 返回

[HostedService] ReanalyzeJobHostedService
                ├─ 启动时 RecoverStaleRunningJobs（崩溃恢复）
                ├─ ClaimPendingJobs（循环拉 DB）
                ├─ 2 个 Worker 并发（MaxConcurrency = 2 写死）
                └─ 每个 Job:
                    ├─ MarkRunningAsync
                    ├─ IVlAnalyzer.ReAnalyzeAsync
                    ├─ MarkCompletedAsync → 更新 mistake_item.root_cause + ProcessLog
                    └─ MarkFailedAsync → 仅 ProcessLog

[Frontend]  5s 轮询 GET /api/mistake/reanalyze/jobs?ids=...
            └─ 拿到 Completed/Failed → 刷新根因 / 角标
```

### BFF 端点

| 方法 | 路径 | 说明 |
|------|------|------|
| POST | `/api/mistake/{id}/reanalyze?studentId=xxx` | 启动 Job，202 + jobId |
| GET | `/api/mistake/reanalyze/jobs?ids=a,b,c` | 批量状态查询（1-100 个） |
| GET | `/api/mistake/reanalyze/active-jobs` | 教师当前活跃 Job（Pending/Running） |

### 前端 composable

`useReanalyzePolling.ts`（teacher_portal 前端）：

- 维护 `Set<Guid> activeJobIds`
- `setInterval(5000ms)`：批量查询所有 active jobId
- 终态（Completed / Failed）从 Set 移除 + 触发回调
- 卸载时 `clearInterval`

### 关键约束

- **MaxConcurrency = 2 写死**（Hosted Service 静态字段，**不**走配置）
- **不支持取消**（业务决策）
- **VL 失败保留 root_cause**（沿用旧版）
- **30 天保留**（Cleanup Service 每日 03:00 跑）
- **跨教师隔离**（WHERE reviewer_id = JWT.sub）

### 详细文档

- [Mistake 服务侧 ReanalyzeMistakeItem 设计](../../../../services/ruoyu.mistake/docs/modules/MistakeReview/ReanalyzeMistakeItem/03-DESIGN.md)
- [BFF 集成规格（02-SPEC.md）](./02-SPEC.md)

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
