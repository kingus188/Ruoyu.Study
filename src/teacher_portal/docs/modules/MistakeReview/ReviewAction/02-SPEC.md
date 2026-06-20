# 审核操作 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：单条审核（确认/驳回）通过 POST /api/mistake/review-item
- [ ] FR-02：确认后清理上传记录（RemoveImagesFromRecord + DeleteUploadRecordAfterReview）
- [ ] FR-03：驳回后迁移回原位置并创建退回记录
- [ ] FR-04：驳回后如果上传记录无剩余条目，标记为已退回

## 详细的验收标准

### AC-FR-01：单条确认
- Given 错题 ID 存在，reviewStatus=2
- When 调用 POST /api/mistake/review-item
- Then Mistake Service 确认成功，Student Service 清理上传记录

### AC-FR-02：单条驳回
- Given 错题 ID 存在，reviewStatus=3
- When 调用 POST /api/mistake/review-item
- Then Mistake Service 驳回成功，迁移回原位置，检查剩余条目

## 测试策略

- 已有测试覆盖：MistakeControllerTests 中的 ReviewItem 相关测试
