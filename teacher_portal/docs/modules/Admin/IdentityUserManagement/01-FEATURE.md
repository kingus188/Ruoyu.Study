# 身份用户管理 (IdentityUserManagement)

## 核心用户故事

> 作为管理员，我希望搜索 Identity Service 中的用户并授予/撤销教师角色，以便快速管理教师权限。

## 功能名称和一句话概括

身份用户管理：管理员搜索 Identity 用户，一键授权或撤销教师角色。

## 补充约束

- 搜索用户时调用 Identity HTTP Gateway
- 授予教师角色时自动从 Identity 获取用户手机号和显示名
- Identity 服务不可用时降级返回空列表

## 关键验收条件摘要

1. [ ] 搜索 Identity 用户并标注是否为教师
2. [ ] 授予教师角色（创建 teacher_account + 科目）
3. [ ] 撤销教师角色（删除 teacher_account）
4. [ ] Identity 不可用时降级处理

## 明确列出"范围外"

- 不修改 Identity Service 中的用户信息
- 不处理 Identity Service 中的角色同步

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
