# 教师管理 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：通过手机号添加教师（含科目列表）
- [ ] FR-02：通过用户ID添加教师（含科目列表和可选手机号）
- [ ] FR-03：通过手机号删除教师（级联删除科目）
- [ ] FR-04：通过用户ID删除教师（级联删除科目）
- [ ] FR-05：获取所有教师列表
- [ ] FR-06：输入验证（手机号格式、科目范围、至少一个科目）

## 详细的验收标准

### AC-FR-01：通过手机号添加
- Given 手机号 "13800138000"，科目 [1,2]，JWT 合法且具备 `admin` 角色
- When 调用 POST /api/admin/teachers
- Then 返回 success=true，data 包含教师信息

### AC-FR-01-Duplicate：重复手机号
- Given 手机号已存在
- When 调用 POST /api/admin/teachers
- Then 返回 success=false，message="Phone number is already a teacher account"

### AC-FR-02：通过用户ID添加
- Given userId "user-123"，科目 [1]，JWT 合法且具备 `admin` 角色
- When 调用 POST /api/admin/teachers/by-user
- Then 返回 success=true

### AC-FR-02-LinkPhone：自动绑定手机号
- Given userId "user-123"，phone "13800138000"，该手机号已存在但未绑定 userId
- When 调用 POST /api/admin/teachers/by-user
- Then 返回 success=true，message="Linked existing phone record to userId"

### AC-FR-03-04：删除教师
- Given 教师存在
- When 调用 DELETE 接口
- Then 返回 success=true，关联科目被级联删除

## 测试策略

- [当前无测试覆盖]
