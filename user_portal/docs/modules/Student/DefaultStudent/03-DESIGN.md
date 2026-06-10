# 设置默认学生 — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/
├── Controllers/
│   └── StudentController.cs       # POST set-default
├── Models/
│   └── AuthModels.cs              # SetDefaultStudentRequest
└── Program.cs                     # StudentManagementGrpcServiceClient 注册
```

## 关键接口签名和数据结构定义

```csharp
[Route("api/student")]
public class StudentController : ControllerBase
{
    [HttpPost("set-default")]
    Task<IActionResult> SetDefault(WebApi.Models.SetDefaultStudentRequest request, CancellationToken ct);
}

public class SetDefaultStudentRequest { string StudentId; }
```

## 依赖的数据库表/字段/索引

无。本服务不拥有数据库。

## 数据流/调用链

```
POST /api/student/set-default
  → StudentController.SetDefault()
    → 从 JWT Claims 提取 userId
    → 校验 studentId 非空
    → StudentManagementGrpcService.SetDefaultStudentAsync(studentId, identityAccountId=userId)
    → 返回 { success, message }
```

## 关键设计决策和取舍理由

1. **userId 来自 JWT**：从 ClaimTypes.NameIdentifier 或 "sub" claim 提取，确保用户只能为自己设置默认学生。
