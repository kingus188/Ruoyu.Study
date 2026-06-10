# 添加错题 (AddMistakeItem)

## 核心用户故事

> 作为教师，我希望手动添加一条错题条目，以便记录学生的新错题。

## 功能名称和一句话概括

添加错题：教师手动创建错题条目，包含源图片区域信息。

## 补充约束

- 需要 Bearer Token 认证
- 必须提供 studentId、subject、grade、sourceUploadId
- sourceRegions 包含图片路径和可选的边界框

## 关键验收条件摘要

1. [ ] 成功添加返回 id
2. [ ] Mistake Service 不可用返回 502

## 明确列出"范围外"

- 不处理图片上传
- 不处理自动识别

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
