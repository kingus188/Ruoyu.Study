# 审核详情 — 设计说明 (DESIGN)

## 文件结构

```
backend/Controllers/MistakeController.cs   # ReviewDetail, GetMistake
```

## 关键接口签名

```csharp
[HttpGet("review-detail/{sourceUploadId}")]
Task<IActionResult> ReviewDetail(string sourceUploadId, CancellationToken cancellationToken)

[HttpGet("{id}")]
Task<IActionResult> GetMistake(string id, CancellationToken cancellationToken)
```

## 依赖的外部服务

- Mistake Service: GetMistakeItemsByUpload, GetMistakeItem
