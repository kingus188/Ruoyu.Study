# 科目管理 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：获取教师科目列表
- [ ] FR-02：整体设置教师科目（替换模式）
- [ ] FR-03：添加单个科目
- [ ] FR-04：移除单个科目
- [ ] FR-05：获取可用科目列表

## 详细的验收标准

### AC-FR-02：设置科目
- Given userId 存在，subjects=[1,2,3]
- When 调用 PUT /api/admin/teachers/{userId}/subjects
- Then 教师科目被替换为 [1,2,3]

### AC-FR-03：添加科目
- Given 教师已有科目 [1]，添加科目 2
- When 调用 POST /api/admin/teachers/{userId}/subjects/2
- Then 教师科目变为 [1,2]

### AC-FR-03-Idempotent：添加已存在科目
- Given 教师已有科目 [1]
- When 调用 POST /api/admin/teachers/{userId}/subjects/1
- Then 返回当前教师信息，科目不变

## 测试策略

- [当前无测试覆盖]
