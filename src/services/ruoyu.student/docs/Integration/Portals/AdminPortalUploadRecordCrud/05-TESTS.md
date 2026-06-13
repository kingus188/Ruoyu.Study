# AdminPortalUploadRecordCrud — 测试说明

## 重点测试场景

- 查看所有学生的上传记录列表
- 删除上传记录
- 重置上传记录状态
- 删除上传记录中的单张图片
- 审核后清理流程

## 建议测试层级

- 集成测试：验证 portal 到 student 的完整链路
- 单元测试：验证各 RPC 方法的参数校验、正常流程和边界条件

## 关键断言

- 删除记录后指纹和 OSS 文件被清理
- 重置状态后记录重新进入分析队列
- 删除所有图片后记录被自动删除
- 审核清理时仍有图片的记录不可被删除

## 已实现单元测试

### AdminDeleteUploadRecord
- `AdminDeleteUploadRecord_WhenRecordIdIsEmpty_ShouldThrowInvalidArgument`
- `AdminDeleteUploadRecord_WhenRecordNotFound_ShouldReturnFalse`
- `AdminDeleteUploadRecord_WhenRecordIsProcessing_ShouldReturnFalse`
- `AdminDeleteUploadRecord_WhenRecordIsPending_ShouldDeleteRecord`

### AdminResetUploadRecordStatus
- `AdminResetUploadRecordStatus_WhenRecordIdIsEmpty_ShouldThrowInvalidArgument`
- `AdminResetUploadRecordStatus_WhenTargetStatusIsUnspecified_ShouldThrowInvalidArgument`
- `AdminResetUploadRecordStatus_WhenRecordNotFound_ShouldReturnFalse`
- `AdminResetUploadRecordStatus_WhenRecordIsFailed_ShouldResetToPending`

### AdminRemoveImageFromRecord
- `AdminRemoveImageFromRecord_WhenRecordIdIsEmpty_ShouldThrowInvalidArgument`
- `AdminRemoveImageFromRecord_WhenNoImagePaths_ShouldThrowInvalidArgument`
- `AdminRemoveImageFromRecord_WhenRecordNotFound_ShouldReturnFalse`
- `AdminRemoveImageFromRecord_WhenRemovingSomeImages_ShouldUpdateRecord`
- `AdminRemoveImageFromRecord_WhenRemovingAllImages_ShouldDeleteRecord`

### AdminCompleteUploadReviewAsUnderReview
- `AdminCompleteUploadReviewAsUnderReview_WhenRecordIdIsEmpty_ShouldThrowInvalidArgument`
- `AdminCompleteUploadReviewAsUnderReview_WhenRecordNotFound_ShouldReturnTrue`
- `AdminCompleteUploadReviewAsUnderReview_WhenRecordHasNoImages_ShouldDeleteRecord`
- `AdminCompleteUploadReviewAsUnderReview_WhenRecordStillHasImages_ShouldReturnFalse`
