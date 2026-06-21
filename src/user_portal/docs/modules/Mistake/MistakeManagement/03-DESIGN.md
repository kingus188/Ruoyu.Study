# 错题管理 — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/
├── Controllers/
│   └── MistakeController.cs       # list, {id}, DELETE {id}
├── Models/
│   └── AuthModels.cs              # MistakeListResponse, MistakeItem, MistakeDetailResponse, MistakeDetailItem, MistakeDeleteResponse
└── Program.cs                     # MistakeGrpcServiceClient 注册
```

## 关键接口签名和数据结构定义

```csharp
[Route("api/mistake")]
public class MistakeController : ControllerBase
{
    [HttpGet("list")]
    Task<IActionResult> MistakeList(CancellationToken ct);

    [HttpGet("{id}")]
    Task<IActionResult> GetMistake(string id, CancellationToken ct);

    [HttpDelete("{id}")]
    Task<IActionResult> DeleteMistake(string id, CancellationToken ct);
}

// 关键模型
public class MistakeItem { string Id; int Status; string CreatedAt; int Subject; string SubjectName; int Grade; string GradeName; int Type; string ErrorTypeName; string? ThumbnailUrl; string? ImageUrl; int ImageCount; string? Description; List<string> ThumbnailUrls; }
public class MistakeDetailItem { string Id; int Status; string StatusName; ... List<string> ImageUrls; List<string> ThumbnailUrls; int ImageCount; string? Description; }
```

## 依赖的数据库表/字段/索引

无。本服务不拥有数据库。错题数据由 Mistake Service 管理。

## 数据流/调用链

```
GET /api/mistake/list
  → MistakeController.MistakeList()
    → 解析查询参数（studentId, page, pageSize, subject, grade）
    → subject/grade 使用 int.TryParse 直接解析数字编码（与 teacher_portal 一致）
    → MistakeGrpcService.GetMistakeItemList(studentId, page, size, ReviewStatus=Confirmed, subject?, grade?)
    → 映射响应：枚举值→中文名，拼接图片 URL
    → 返回 MistakeListResponse

GET /api/mistake/{id}
  → MistakeController.GetMistake()
    → MistakeGrpcService.GetMistakeItem(id)
    → 映射响应
    → 返回 MistakeDetailResponse

DELETE /api/mistake/{id}
  → MistakeController.DeleteMistake()
    → MistakeGrpcService.GetMistakeItem(id)  // 先查询状态
    → if Confirmed: 返回 "该错题已确认，无法删除"
    → MistakeGrpcService.DeleteMistakeItem(id)
    → 返回 MistakeDeleteResponse
```

## 关键设计决策和取舍理由

1. **删除前先查询**：DELETE 操作先调用 GetMistakeItem 检查状态，确认不是 Confirmed 后才执行删除。这增加了一次 gRPC 调用，但保证了业务约束。
2. **列表固定 ReviewStatus=Confirmed**：学生端只看已确认的错题，待审核/已驳回的错题不在学生端展示。
3. **图片 URL 拼接**：User Portal 将 imagePaths 拼接为 `/api/image?path=...&size=...`，前端直接使用。
