# 枚举选项查询 (EnumOptionsQuery)

## 核心用户故事

作为前端应用，我希望获取所有枚举选项，以便展示统一的下拉选项和状态标签。

## 功能名称和一句话概括

枚举选项查询 — 一次性返回所有业务枚举的值/名称/显示名。

## 补充约束

- 允许匿名访问
- 返回 5 类枚举：UploadStatus、Grade、Subject、Classification、ReviewStatus
- 每个枚举项包含 Value(int)、Name(英文)、DisplayName(中文)

## 关键验收条件摘要

1. [ ] 返回所有 5 类枚举选项
2. [ ] 每个枚举项包含 Value、Name、DisplayName 三个字段
3. [ ] 允许匿名访问

## 明确列出"范围外"

- 不处理枚举的动态配置
- 不处理枚举的国际化
- 不返回 MistakeType（错题错误类型已下线，参见 [ruoyu.common/constants.md](../../../../ruoyu.common/docs/constants.md) 历史记录）

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
