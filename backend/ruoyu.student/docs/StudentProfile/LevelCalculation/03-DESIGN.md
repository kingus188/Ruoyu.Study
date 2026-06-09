# LevelCalculation — 设计说明 (DESIGN)

## 本功能在项目中的目录与文件结构

```
backend/ruoyu.student/
├── src/
│   └── Domain/
│       ├── Models/
│       │   └── Level.cs                         # 等级枚举定义
│       └── Services/
│           └── StudentProfileDomainService.cs   # 领域服务 (CalculateLevelAsync)
├── test/
│   └── Services/
│       └── LevelCalculationTests.cs             # 单元测试
└── docs/StudentProfile/LevelCalculation/        # 本文档所在目录
    ├── FEATURE.md
    ├── SPEC.md
    ├── DESIGN.md
    ├── TASKS.md
    ├── TESTS.md
    └── CONVENTIONS.md
```

## 关键接口签名和数据结构定义

### 等级枚举

```csharp
// src/Domain/Models/Level.cs
public enum Level
{
    Low = 1,      // 低 (< 90)
    Medium = 2,   // 中 (90-119)
    High = 3      // 高 (≥ 120)
}
```

### 等级名称映射

| 枚举值 | 中文名称 | 分数范围 |
| --- | --- | --- |
| `Level.Low` | 低 | < 90 |
| `Level.Medium` | 中 | 90-119 |
| `Level.High` | 高 | ≥ 120 |

### 领域服务方法签名

```csharp
// src/Domain/Services/StudentProfileDomainService.cs
public Task<Level> CalculateLevelAsync(int score)
```

> 注：虽然方法名带 `Async` 后缀，但实际为纯同步计算，返回 `Task<Level>` 以保持与其他领域方法的一致性。也可设计为同步方法 `Level CalculateLevel(int score)`。

### 计算逻辑

```csharp
public Level CalculateLevel(int score)
{
    if (score < 90) return Level.Low;
    if (score < 120) return Level.Medium;
    return Level.High;
}
```

## 数据流描述（步骤序列）

### 等级计算流程

1. 调用方传入分数 `score`（int 类型）。
2. 判断 `score < 90` → 返回 `Level.Low`。
3. 判断 `score < 120` → 返回 `Level.Medium`。
4. 否则 → 返回 `Level.High`。

## 错误处理策略

- **纯函数无异常**：等级计算为纯函数，不抛出异常。
- **调用方负责输入校验**：负数分数或非数值输入由调用方在 gRPC 层校验，计算方法不做额外校验。

## 依赖的外部模块接口

无外部依赖。等级计算为纯函数，不依赖任何仓储、数据库或外部服务。

## 可测试性设计

- **纯函数**：等级计算为纯函数，输入确定则输出确定，无需 Mock 任何依赖。
- **边界值可验证**：89/90/119/120 为关键边界值，测试应覆盖。
- **幂等性**：相同输入始终返回相同结果。
