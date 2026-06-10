# AdminPortalAccountBinding — 任务拆解

## 开发任务

- [ ] 核对 `LinkIdentityAccountToStudent` 的幂等性实现
- [ ] 核对 `UnlinkIdentityAccountFromStudent` 的最少账户保护逻辑

## 文档任务

- [ ] 保持本功能点与 `IdentityAccountMapping` 集成文档的描述一致

## 验证任务

- [ ] 验证账户绑定和解绑
- [ ] 验证解绑最后一个账户被拒绝
- [ ] 验证重复绑定幂等返回成功
