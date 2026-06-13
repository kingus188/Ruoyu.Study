# 短信登录 (SmsLogin)

## 核心用户故事

> 作为教师，我希望通过手机号和短信验证码登录系统，以便访问教师端功能。

## 功能名称和一句话概括

短信登录：教师通过手机号+验证码完成身份认证并获取访问令牌。

## 补充约束

- 手机号必须为 11 位
- 手机号必须在 teacher_accounts 表中存在，否则返回"无教师权限"
- Identity Service 返回的角色中必须包含 "teacher"，否则登录失败
- Student Service 查询失败时降级处理，不阻塞登录主流程
- 登录成功后自动更新 teacher_accounts 表中的 user_id 字段

## 关键验收条件摘要

1. [ ] 手机号为空或非 11 位时返回 400
2. [ ] 手机号不在教师表中时返回"无教师权限"
3. [ ] Identity 返回 Token 成功且角色包含 teacher 时返回登录成功
4. [ ] Identity 返回 Token 但角色不包含 teacher 时返回"教师权限验证失败"
5. [ ] Identity 调用失败时返回 502
6. [ ] Student Service 查询失败时登录仍成功，HasStudent=false
7. [ ] 登录成功后 teacher_accounts 表的 user_id 被更新

## 明确列出"范围外"

- 不处理验证码的实际发送（SendSmsCode 仅记录日志，返回固定成功）
- 不处理 Token 刷新逻辑
- 不处理注册新教师账号

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
