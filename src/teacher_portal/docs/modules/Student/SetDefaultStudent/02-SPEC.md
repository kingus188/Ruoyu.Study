# 设置默认学生 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：验证用户身份（从 JWT 获取 userId）
- [ ] FR-02：调用 Student Service 设置默认学生

## 详细的验收标准

### AC-FR-01：未认证
- Given 无 Bearer Token
- When 调用 POST /api/student/set-default
- Then 返回 401

### AC-FR-02：成功设置
- Given 合法 Token，studentId 有效
- When 调用 POST /api/student/set-default
- Then 返回 success=true

## 测试策略

- [当前无测试覆盖]
