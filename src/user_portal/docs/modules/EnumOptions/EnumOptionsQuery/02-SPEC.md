# 枚举选项查询 — 详细需求规格 (SPEC)

## 功能概述和用户故事

作为前端应用，我希望获取所有枚举选项，以便展示统一的下拉选项和状态标签。

## 功能要求清单

- [ ] FR-01：返回所有业务枚举选项

## 详细的验收标准

### AC-FR-01：返回枚举选项

- **Given** 任意请求
- **When** 调用 GET /api/enum-options
- **Then** 返回 200，包含 UploadStatuses、Grades、Subjects、Classifications、ReviewStatuses、MistakeTypes 6 个数组

- **Given** 返回的枚举项
- **When** 检查结构
- **Then** 每项包含 Value(int>0)、Name(非空)、DisplayName(非空)

## 非功能需求

| 类别 | 需求 |
|------|------|
| 安全 | 允许匿名访问 |
| 性能 | 数据来自静态常量，无 IO 开销 |

## 测试策略

- 覆盖率目标：核心路径 ≥ 80%
- 必须验证：6 类枚举均非空、结构正确
