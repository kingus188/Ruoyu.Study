# 用户昵称管理 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01: 获取个人资料（GET /api/profile/me）
- [ ] FR-02: 修改昵称（PATCH /api/profile/nickname）

## 详细的验收标准

### AC-FR-01
- **Given** 有效的 JWT Bearer Token
- **When** GET /api/profile/me
- **Then** 返回 UserId、Nickname、IsActive、CreatedAt

### AC-FR-02
- **Given** 有效的 JWT Bearer Token，昵称不超过 100 字符
- **When** PATCH /api/profile/nickname
- **Then** 更新昵称，返回成功

## 测试策略

- [当前无测试覆盖]
