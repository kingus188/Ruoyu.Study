# 完成审核 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：完成上传记录审核
- [ ] FR-02：成功后清理上传记录（RemoveImagesFromRecord + DeleteUploadRecordAfterReview）

## 详细的验收标准

### AC-FR-01：完成审核
- Given sourceUploadId 存在，所有条目已审核
- When 调用 POST /api/mistake/complete-review
- Then Mistake Service 返回成功，Student Service 清理记录

## 测试策略

- [当前无测试覆盖]
