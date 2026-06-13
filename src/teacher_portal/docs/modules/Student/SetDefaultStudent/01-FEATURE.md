# 设置默认学生 (SetDefaultStudent)

## 核心用户故事

> 作为教师，我希望设置默认的学生身份，以便系统自动使用该学生身份进行后续操作。

## 功能名称和一句话概括

设置默认学生：教师从关联的学生列表中选择一个作为默认学生。

## 补充约束

- 需要 Bearer Token 认证
- 从 JWT Claims 中提取 userId
- 调用 Student Service 的 SetDefaultStudent gRPC 接口

## 关键验收条件摘要

1. [ ] 未认证请求返回 401
2. [ ] 缺少 studentId 返回 400
3. [ ] 成功设置返回 success=true
4. [ ] Student Service 不可用返回 502

## 明确列出"范围外"

- 不处理学生列表获取（由 Auth/me 接口提供）

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
