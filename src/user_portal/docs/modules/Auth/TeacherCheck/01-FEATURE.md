# 教师身份检查 (TeacherCheck)

## 核心用户故事

作为已登录用户，我希望检查自己是否具有教师身份，以便决定是否跳转到教师端界面。

## 功能名称和一句话概括

教师身份检查 — 查询当前用户是否为教师并获取教师门户配置。

## 补充约束

- Teacher Portal 不可用时降级为 isTeacher=false
- HTTP 调用超时 3 秒
- SSO 导航需返回 teacher portal 公共访问 URL（`TeacherPortal:PublicUrl`），前端据此 POST 表单

## 关键验收条件摘要

1. [ ] 已登录用户检查教师身份，Teacher Portal 返回结果
2. [ ] Teacher Portal 不可用时返回 isTeacher=false
3. [ ] 获取教师门户 SSO 配置（无需认证），含公共 URL 与 ssoPath

## 明确列出"范围外"

- 不处理教师端 SSO 跳转的实际执行
- 不处理教师端 Token 交换
- 不处理教师权限的细粒度判断

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
