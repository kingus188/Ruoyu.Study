# 退回错题 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：退回错题（删除条目 + 标记上传记录为已退回）
- [ ] FR-02：支持退回原因

## 详细的验收标准

### AC-FR-01：成功退回
- Given 错题 ID 存在，studentId 有效
- When 调用 POST /api/mistake/{id}/return?studentId=xxx
- Then 删除错题条目，标记上传记录为已退回

## 测试策略

- [当前无测试覆盖]
