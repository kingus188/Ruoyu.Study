# 获取当前用户 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：从 JWT Claims 提取用户信息
- [ ] FR-02：查询教师的科目列表
- [ ] FR-03：查询关联的学生列表
- [ ] FR-04：未分配科目时返回提示消息

## 详细的验收标准

### AC-FR-01：JWT 解析
- Given 合法 Bearer Token
- When 调用 GET /api/auth/me
- Then 返回 userId、username、phone、roles

### AC-FR-04：未分配科目提示
- Given 教师科目列表为空
- When 调用 GET /api/auth/me
- Then Message 包含"尚未分配科目"提示

## 测试策略

- [当前无测试覆盖]
