# 教师身份检查 (CheckTeacher)

## 核心用户故事

> 作为管理员，我希望通过用户ID或手机号检查某个用户是否是教师，以便在其他系统中判断用户角色。

## 功能名称和一句话概括

教师身份检查：管理员通过 X-Admin-Key 认证后，查询指定用户是否具有教师身份。

## 补充约束

- 需要管理员 API Key 认证（X-Admin-Key 请求头）
- 支持通过 userId 或 phone 查询，优先使用 userId

## 关键验收条件摘要

1. [ ] 缺少 X-Admin-Key 返回 401
2. [ ] 未配置 Admin:ApiKey 返回 503
3. [ ] 提供 userId 时按 userId 查询
4. [ ] 仅提供 phone 时按 phone 查询
5. [ ] 返回 { isTeacher: true/false }

## 明确列出"范围外"

- 不返回教师详细信息，仅返回布尔值

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
