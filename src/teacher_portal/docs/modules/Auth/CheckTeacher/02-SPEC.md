# 教师身份检查 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：验证管理员 API Key
- [ ] FR-02：通过 userId 查询教师身份
- [ ] FR-03：通过 phone 查询教师身份
- [ ] FR-04：优先使用 userId，如果 userId 查询不是教师再尝试 phone

## 详细的验收标准

### AC-FR-01：管理员认证
- Given X-Admin-Key 不匹配或缺失
- When 调用 GET /api/auth/check-teacher
- Then 返回 401 或 503

### AC-FR-02：userId 查询
- Given userId 在教师表中
- When 调用 GET /api/auth/check-teacher?userId=xxx
- Then 返回 { isTeacher: true }

### AC-FR-03：phone 查询
- Given phone 在教师表中
- When 调用 GET /api/auth/check-teacher?phone=xxx
- Then 返回 { isTeacher: true }

## 测试策略

- [当前无测试覆盖]
