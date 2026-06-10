# LevelCalculation — 任务清单 (TASKS) **[待实现]**

> **实现状态**：仅 IMPL-01（Level 枚举）已完成，其余任务均未开始。`StudentProfileDomainService` 中无 `CalculateLevel` 方法，无测试代码。

> 说明：本功能代码待实现，下列任务为 **开发与验证** 任务。

```json
[
  {
    "id": "IMPL-01",
    "depends_on": [],
    "action": "创建 Level 枚举：定义 Level.Low=1, Level.Medium=2, Level.High=3，放置于 src/Domain/Models/Level.cs。",
    "files": ["src/Domain/Models/Level.cs"],
    "acceptance": "dotnet build；枚举值与 SPEC 一致。",
    "notes": "枚举值从 1 开始，0 保留为未指定。",
    "status": "✅ 已完成"
  },
  {
    "id": "IMPL-02",
    "depends_on": ["IMPL-01"],
    "action": "在 StudentProfileDomainService 中实现 CalculateLevel 方法：score < 90 返回 Level.Low，score < 120 返回 Level.Medium，否则返回 Level.High。",
    "files": ["src/Domain/Services/StudentProfileDomainService.cs"],
    "acceptance": "dotnet build；方法签名与 DESIGN 一致。",
    "notes": "方法可为同步方法，无需 Async 后缀（纯计算）。",
    "status": "❌ 待实现"
  },
  {
    "id": "TEST-01",
    "depends_on": ["IMPL-02"],
    "action": "执行等级计算测试：传入分数 0/50/89 断言返回 Level.Low，传入 90/100/119 断言返回 Level.Medium，传入 120/150/999 断言返回 Level.High。",
    "files": ["test/Services/LevelCalculationTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~LevelCalculationTests",
    "notes": "边界值 89/90/119/120 必须覆盖。",
    "status": "❌ 待实现"
  },
  {
    "id": "TEST-02",
    "depends_on": ["TEST-01"],
    "action": "执行幂等性测试：对同一分数连续调用多次，断言结果一致。",
    "files": ["test/Services/LevelCalculationTests.cs"],
    "acceptance": "dotnet test --filter FullyQualifiedName~LevelCalculationTests_Idempotent",
    "notes": "",
    "status": "❌ 待实现"
  },
  {
    "id": "BUILD-01",
    "depends_on": ["TEST-01", "TEST-02"],
    "action": "在 Release 配置下编译解决方案并运行所有测试，打印覆盖率摘要。",
    "files": ["backend/ruoyu.student/*.sln", "backend/ruoyu.student/src/**/*.cs", "backend/ruoyu.student/test/**/*.cs"],
    "acceptance": "dotnet test --configuration Release --filter FullyQualifiedName~LevelCalculation",
    "notes": "必须零警告，无测试失败。",
    "status": "❌ 待实现"
  }
]
```
