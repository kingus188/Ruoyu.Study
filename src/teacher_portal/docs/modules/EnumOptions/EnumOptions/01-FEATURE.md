# 枚举选项 (EnumOptions)

## 核心用户故事

> 作为前端应用，我希望获取所有枚举选项的映射表，以便在界面中显示中文名称。

## 功能名称和一句话概括

枚举选项：返回上传状态、年级、科目、审核状态的枚举映射。

## 补充约束

- AllowAnonymous 访问
- 数据来源于 Ruoyu.Study.Common.Constants 中的静态常量
- 不再返回 ErrorType（错题错误类型已下线，参见 [ruoyu.common/constants.md](../../../../ruoyu.common/docs/constants.md) 历史记录）

## 关键验收条件摘要

1. [ ] 返回所有 4 类枚举
2. [ ] 每个选项包含 value、name、displayName

## 明确列出"范围外"

- 不支持按类别单独查询

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
