# MarkUploadRecordAsReturned — 测试说明

## 重点测试场景

- 正常退回标记：记录状态从 UnderReview/Failed 变为 Returned
- Processing 状态拒绝：记录正在处理中时拒绝退回
- studentId 不匹配：返回 `success = false`
- 记录不存在：返回 `success = false`
- comments 更新：退回后 comments 被正确写入

## 已实现单元测试

- `StudentLearningGrpcServiceTests` 中已有 MarkUploadRecordAsReturned 相关测试
- `ImageUploadDomainServiceTests` 中已有 `MarkUploadRecordAsReturnedAsync_ShouldReturnFalseWhenStudentIdMismatch`

## 关键断言

- 退回成功后记录状态为 Returned
- Processing 状态时返回 false
- studentId 不匹配时返回 false
