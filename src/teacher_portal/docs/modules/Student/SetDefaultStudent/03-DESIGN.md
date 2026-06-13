# 设置默认学生 — 设计说明 (DESIGN)

## 文件结构

```
backend/Controllers/StudentController.cs
```

## 关键接口签名

```csharp
[HttpPost("set-default")]
Task<IActionResult> SetDefault(SetDefaultStudentRequest request, CancellationToken cancellationToken)
```

## 依赖的外部服务

- Student Service: StudentManagementGrpcService.SetDefaultStudentAsync
