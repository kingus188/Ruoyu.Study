# 审计日志记录 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01: 记录登录事件（成功/失败）
- [ ] FR-02: 记录管理操作（含 before/after 快照）
- [ ] FR-03: 查询审计日志（GET /api/admin/audit-logs）

## 测试策略

- 单元测试：test/Domain/Services/AuditServiceTests.cs
