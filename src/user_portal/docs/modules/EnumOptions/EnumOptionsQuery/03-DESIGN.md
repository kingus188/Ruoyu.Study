# 枚举选项查询 — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/
├── Controllers/
│   └── EnumOptionsController.cs   # GET /api/enum-options
├── Models/
│   └── EnumOptions.cs             # EnumOption record, EnumOptionsResponse record
└── (依赖 Ruoyu.Study.Common/Constants/)
```

## 关键接口签名和数据结构定义

```csharp
[Route("api/enum-options")]
public class EnumOptionsController : ControllerBase
{
    [HttpGet] [AllowAnonymous]
    IActionResult GetAll();
}

public sealed record EnumOption(int Value, string Name, string DisplayName);
public sealed record EnumOptionsResponse(
    List<EnumOption> UploadStatuses,
    List<EnumOption> Grades,
    List<EnumOption> Subjects,
    List<EnumOption> Classifications,
    List<EnumOption> ReviewStatuses,
    List<EnumOption> MistakeTypes
);
```

## 依赖的数据库表/字段/索引

无。数据来自 Ruoyu.Study.Common 的静态常量类。

## 数据流/调用链

```
GET /api/enum-options
  → EnumOptionsController.GetAll()
    → 从静态字段读取 6 类枚举（由 Constants 类初始化）
    → 返回 EnumOptionsResponse
```

## 关键设计决策和取舍理由

1. **静态初始化**：枚举数据在类加载时从 Constants 静态字典构建，无运行时开销。
2. **record 类型**：使用 C# record 简化不可变数据模型的定义。
3. **AllowAnonymous**：枚举选项是公共数据，不需要认证。
