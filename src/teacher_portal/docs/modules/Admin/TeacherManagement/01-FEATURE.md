# 教师管理 (TeacherManagement)

## 核心用户故事

> 作为管理员，我希望通过手机号或用户ID添加/删除教师账号，以便控制哪些用户可以访问教师端功能。

## 功能名称和一句话概括

教师管理：管理员通过 JWT（`role:admin`）认证后，增删教师账号。

## 补充约束

- 所有接口需要 JWT 认证并具备 `admin` 角色（`[Authorize(Roles="admin")]`），JWT 来自 Identity 服务并通过 admin_portal 的 callback 注入 `role:admin`
- 手机号必须为 11 位
- 科目值必须为 1-9
- 添加教师时至少需要一个科目
- 同一手机号/用户ID不能重复添加
- 通过 userId 添加时，如果手机号已存在且未绑定 userId，自动绑定
- 教师列表使用数据库分页；page 默认 1，pageSize 默认 20 且限制在 1-100
- 列表关键词在数据库侧匹配 userId、手机号或用户名，subject 在数据库侧匹配教师学科

## 关键验收条件摘要

1. [ ] 手机号格式验证（11 位）
2. [ ] 科目值验证（1-9）
3. [ ] 至少一个科目
4. [ ] 重复手机号/用户ID 返回错误
5. [ ] 删除不存在的教师返回失败
6. [ ] 通过 userId 添加时自动绑定已有手机号记录
7. [ ] 教师列表按 keyword/subject 过滤并返回 total/page/pageSize
8. [ ] 教师列表使用数据库 Count + Skip/Take，不返回全表后由调用方分页

## 明确列出"范围外"

- 不修改教师密码
- 不处理教师角色在 Identity Service 中的同步

## 文档索引

- [详细需求规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
- [任务清单](./04-TASKS.md)
- [测试计划](./05-TESTS.md)
- [约定与规范](./06-CONVENTIONS.md)
