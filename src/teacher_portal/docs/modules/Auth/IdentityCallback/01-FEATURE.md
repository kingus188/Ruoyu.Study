# 身份回调 (IdentityCallback)

## 核心用户故事

> 作为 Identity Service，我希望在用户登录时回调教师端验证其角色，以便在 JWT Token 中注入教师角色声明。

## 功能名称和一句话概括

身份回调：Identity Service 在用户认证时回调本接口，返回该用户的教师角色信息。

## 补充约束

- 如果 userId 为空，返回空角色列表
- 如果 userId 对应的用户不是教师，返回空角色列表
- 如果是教师，返回 roles=["teacher"]

## 关键验收条件摘要

1. [ ] userId 为空时返回空 CallbackResponse
2. [ ] 非教师用户返回空 CallbackResponse
3. [ ] 教师用户返回 roles=["teacher"]

## 明确列出"范围外"

- 不处理权限（permissions）返回
- 不处理自定义声明（custom_claims）

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
