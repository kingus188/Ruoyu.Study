# 枚举选项 — 设计说明 (DESIGN)

## 文件结构

```
backend/Controllers/EnumOptionsController.cs
```

## 关键接口签名

```csharp
[HttpGet]
[AllowAnonymous]
IActionResult GetAll()
```

## 数据来源

- UploadStatusConstants.EnglishNames / DisplayNames
- GradeConstants.EnglishNames / DisplayNames
- SubjectConstants.EnglishNames / DisplayNames
- ReviewStatusConstants.EnglishNames / DisplayNames
- ErrorTypeConstants.EnglishNames / DisplayNames

均来自 Ruoyu.Study.Common.Constants 包。
