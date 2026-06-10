# 网关用户查询 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01: 搜索用户（GET /api/gateway/users/search）
- [ ] FR-02: 批量查询用户（POST /api/gateway/users/batch）

## 详细的验收标准

### AC-FR-01: 搜索用户
- **Given** 有效的 AppId/AppSecret，搜索关键词
- **When** GET /api/gateway/users/search?username=xxx
- **Then** 返回匹配的用户列表（分页）

### AC-FR-02: 批量查询
- **Given** 有效的 AppId/AppSecret，用户 ID 列表
- **When** POST /api/gateway/users/batch
- **Then** 按请求顺序返回用户信息

## 测试策略

- [当前无测试覆盖]
