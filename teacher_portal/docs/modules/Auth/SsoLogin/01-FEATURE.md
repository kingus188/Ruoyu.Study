# 单点登录 (SsoLogin)

## 核心用户故事

> 作为教师，我希望从其他已登录的应用通过 SSO 跳转到教师端，以便无需重新输入密码即可访问教师功能。

## 功能名称和一句话概括

单点登录：通过 refresh_token 从其他应用跳转登录教师端。

## 补充约束

- SSO 请求必须来自配置的允许源（Sso:AllowedOrigins）
- 使用 refresh_token 向 Identity Service 交换新的 access_token
- 返回的 HTML 页面通过 JavaScript 将 Token 写入 localStorage 并跳转

## 关键验收条件摘要

1. [ ] 非允许源的请求被拒绝（403）
2. [ ] 缺少 refreshToken 参数返回 400
3. [ ] Token 交换成功且角色包含 teacher 时写入 localStorage 并跳转
4. [ ] Token 交换成功但角色不包含 teacher 时清除 localStorage 并跳转到失败页
5. [ ] Token 交换失败时跳转到失败页
6. [ ] 异常时跳转到错误页

## 明确列出"范围外"

- 不处理首次注册
- 不处理 Token 刷新（仅使用 refresh_token 交换）

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
