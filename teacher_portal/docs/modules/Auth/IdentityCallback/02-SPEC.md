# 身份回调 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：接收 Identity Service 回调请求
- [ ] FR-02：根据 user_id 查询是否为教师
- [ ] FR-03：教师用户返回 roles=["teacher"]

## 详细的验收标准

### AC-FR-02：教师判断
- Given userId 在 teacher_accounts 表中存在
- When 调用 POST /api/auth/callback
- Then 返回 CallbackResponse { roles: ["teacher"] }

### AC-FR-02-NonTeacher：非教师
- Given userId 不在 teacher_accounts 表中
- When 调用 POST /api/auth/callback
- Then 返回 CallbackResponse { roles: [] }

## 测试策略

- [当前无测试覆盖]
