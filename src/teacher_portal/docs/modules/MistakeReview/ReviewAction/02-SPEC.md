# 审核操作 — 详细需求规格 (SPEC)

## 功能要求清单

- [ ] FR-01：单条审核（确认/驳回）
- [ ] FR-02：批量审核（支持 Ids 列表或 Items 列表）
- [ ] FR-03：确认后清理上传记录（RemoveImagesFromRecord + DeleteUploadRecordAfterReview）
- [ ] FR-04：驳回后删除错题条目
- [ ] FR-05：驳回后如果上传记录无剩余条目，标记为已退回
- [ ] FR-06：批量审核部分失败时返回失败 ID 列表

## 详细的验收标准

### AC-FR-01：单条确认
- Given 错题 ID 存在，reviewStatus=2
- When 调用 POST /api/mistake/review-item
- Then Mistake Service 确认成功，Student Service 清理上传记录

### AC-FR-01：单条驳回
- Given 错题 ID 存在，reviewStatus=3
- When 调用 POST /api/mistake/review-item
- Then Mistake Service 驳回成功，删除条目，检查剩余条目

### AC-FR-02：批量审核
- Given Ids=["id1","id2"]，reviewStatus=2
- When 调用 POST /api/mistake/batch-review
- Then 逐条处理，返回 processedCount 和 failedIds

### AC-FR-06：部分失败
- Given 批量审核中某条 gRPC 调用失败
- When 调用 POST /api/mistake/batch-review
- Then 返回 processedCount 和 failedIds，不阻塞其他条目

## 测试策略

- 已有测试覆盖：MistakeControllerTests 中的 ReviewItem 和 BatchReview 相关测试
- 部分测试被 Skip，标注 "Needs update for per-item review flow"
