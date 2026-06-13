# 身份用户管理 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：搜索 Identity 用户（分页）
- [ ] FR-02：授予教师角色（含科目）
- [ ] FR-03：撤销教师角色

## 详细的验收标准

### AC-FR-01：搜索用户
- Given Admin-Key 合法，keyword="张"
- When 调用 GET /api/admin/identity-users?keyword=张
- Then 返回匹配用户列表，每条标注 isTeacher

### AC-FR-02：授予教师角色
- Given userId 不是教师，subjects=[1,2]
- When 调用 POST /api/admin/identity-users/{userId}/grant-teacher
- Then 创建 teacher_account 记录，自动填充 phone 和 displayName

### AC-FR-03：撤销教师角色
- Given userId 是教师
- When 调用 POST /api/admin/identity-users/{userId}/revoke-teacher
- Then 删除 teacher_account 记录

## 测试策略

- [当前无测试覆盖]
