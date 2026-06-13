# 获取当前用户 (GetCurrentUser)

## 核心用户故事

> 作为已登录教师，我希望查看自己的用户信息和关联的学生列表，以便确认当前身份和关联状态。

## 功能名称和一句话概括

获取当前用户：已认证教师获取个人信息、科目和关联学生列表。

## 补充约束

- 需要 Bearer Token 认证
- 从 JWT Claims 中提取 userId、username、phone、roles
- 如果教师未分配科目，返回提示消息
- Student Service 查询失败时降级处理

## 关键验收条件摘要

1. [ ] 未认证请求返回 401
2. [ ] 返回用户信息包含 userId、username、phone、roles、subjects
3. [ ] 教师未分配科目时 Message 包含提示
4. [ ] Student Service 不可用时 HasStudent=false

## 明确列出"范围外"

- 不修改用户信息
- 不处理 Token 刷新

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
