# IdentityAccountMapping — 任务拆解

## 开发任务

- [ ] 确认 portal 登录后是否统一调用 `GetStudentsByIdentityAccountId`
- [ ] 核对 `LinkIdentityAccountToStudent` 的幂等表现
- [ ] 核对 `UnlinkIdentityAccountFromStudent` 的最少账户保护逻辑
- [ ] 核对 GUID 格式校验是否覆盖所有入口

## 文档任务

- [ ] 保持本功能点与 `SystemContext.md` 的 Identity 关系描述一致
- [ ] 保持本功能点与 `DataOwnership.md` 的 IdentityAccountId 引用规则一致

## 验证任务

- [ ] 验证查询账户关联学生
- [ ] 验证绑定和解绑账户
- [ ] 验证解绑最后一个账户被拒绝
- [ ] 验证无效 GUID 格式返回 InvalidArgument
