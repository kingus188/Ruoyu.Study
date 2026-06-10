# LevelCalculation — 测试计划 (TESTS) **[待实现]**

> **实现状态**：当前代码库中无任何等级计算相关的测试文件。`test/Services/LevelCalculationTests.cs` 不存在，以下所有测试用例均为待实现状态。

测试工具：`xUnit`。测试文件：`test/Services/LevelCalculationTests.cs` ❌ 待创建。

## 单元测试 — Given-When-Then 格式

### UT-01 分数 < 90 返回 LOW（验证 SPEC FR-01）

- **Given**：分数为 0。
- **When**：调用 `CalculateLevel(0)`。
- **Then**：返回 `Level.Low`。

### UT-02 分数 = 50 返回 LOW（验证 SPEC FR-01）

- **Given**：分数为 50。
- **When**：调用 `CalculateLevel(50)`。
- **Then**：返回 `Level.Low`。

### UT-03 分数 = 89（边界值）返回 LOW（验证 SPEC FR-01）

- **Given**：分数为 89。
- **When**：调用 `CalculateLevel(89)`。
- **Then**：返回 `Level.Low`。

### UT-04 分数 = 90（边界值）返回 MEDIUM（验证 SPEC FR-02）

- **Given**：分数为 90。
- **When**：调用 `CalculateLevel(90)`。
- **Then**：返回 `Level.Medium`。

### UT-05 分数 = 100 返回 MEDIUM（验证 SPEC FR-02）

- **Given**：分数为 100。
- **When**：调用 `CalculateLevel(100)`。
- **Then**：返回 `Level.Medium`。

### UT-06 分数 = 119（边界值）返回 MEDIUM（验证 SPEC FR-02）

- **Given**：分数为 119。
- **When**：调用 `CalculateLevel(119)`。
- **Then**：返回 `Level.Medium`。

### UT-07 分数 = 120（边界值）返回 HIGH（验证 SPEC FR-03）

- **Given**：分数为 120。
- **When**：调用 `CalculateLevel(120)`。
- **Then**：返回 `Level.High`。

### UT-08 分数 = 150 返回 HIGH（验证 SPEC FR-03）

- **Given**：分数为 150。
- **When**：调用 `CalculateLevel(150)`。
- **Then**：返回 `Level.High`。

### UT-09 幂等性测试（验证 SPEC FR-05）

- **Given**：分数为 100。
- **When**：连续调用 `CalculateLevel(100)` 3 次。
- **Then**：3 次结果均为 `Level.Medium`。

## 边界和异常测试

- EX-01 分数 = 0 → 返回 `Level.Low`。
- EX-02 分数 = 89 → 返回 `Level.Low`（LOW 上界）。
- EX-03 分数 = 90 → 返回 `Level.Medium`（MEDIUM 下界）。
- EX-04 分数 = 119 → 返回 `Level.Medium`（MEDIUM 上界）。
- EX-05 分数 = 120 → 返回 `Level.High`（HIGH 下界）。

## 现有测试映射（到 SPEC 功能要求）

| 测试方法 | 验证 SPEC 项 |
| --- | --- |
| `CalculateLevel_ScoreBelow90_ShouldReturnLow` | FR-01 |
| `CalculateLevel_Score90To119_ShouldReturnMedium` | FR-02 |
| `CalculateLevel_ScoreAbove120_ShouldReturnHigh` | FR-03 |
| `CalculateLevel_Idempotent_ShouldReturnSameResult` | FR-05 |
