# 添加错题 — 设计说明 (DESIGN)

## 文件结构

```
backend/Controllers/MistakeController.cs   # AddItem
```

## 关键接口签名

```csharp
[HttpPost("add-item")]
Task<IActionResult> AddItem(AddMistakeItemApiRequest request, CancellationToken cancellationToken)
```

## 依赖的外部服务

- Mistake Service: AddMistakeItem
