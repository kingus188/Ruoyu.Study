# 审核操作 — 测试计划 (TESTS)

测试工具：xUnit + Moq + FluentAssertions
现有测试文件：test/TeacherWebApi.Tests/MistakeControllerTests.cs

## 单元测试 — Given-When-Then 格式

### UT-01 ReviewItem_WithInvalidId_ShouldReturnBadRequest
- **Given**：id 为空
- **When**：调用 ReviewItem
- **Then**：返回 400

### UT-02 ReviewItem_WithInvalidReviewStatus_ShouldReturnBadRequest
- **Given**：reviewStatus=1
- **When**：调用 ReviewItem
- **Then**：返回 400

### UT-03 BatchReview_WithEmptyIds_ShouldReturnBadRequest
- **Given**：Ids 为空列表
- **When**：调用 BatchReview
- **Then**：返回 400，message 包含"未选择任何错题"

### UT-04 BatchReview_WithInvalidReviewStatus_ShouldReturnBadRequest
- **Given**：Ids=["id1"], reviewStatus=1
- **When**：调用 BatchReview
- **Then**：返回 400

### UT-05 BatchReview_WithValidConfirmRequest_ShouldReturnSuccess
- **Given**：Ids=["item-1","item-2"], reviewStatus=2, gRPC 返回成功
- **When**：调用 BatchReview
- **Then**：返回 processedCount=2, failedCount=0

### UT-06 BatchReview_WithGrpcException_ShouldMarkAsFailed
- **Given**：gRPC 调用抛出异常
- **When**：调用 BatchReview
- **Then**：failedIds 包含该 ID

### UT-07 BatchReview_WithRejectAndRemainingItems_ShouldNotMarkUploadAsReturned
- **Given**：驳回后仍有剩余条目
- **When**：调用 BatchReview (reviewStatus=3)
- **Then**：不调用 MarkUploadRecordAsReturned

### UT-08 ReviewItem_WithRejectStatus_ShouldDeleteItemAndMarkUploadAsReturned
- **Given**：驳回成功，无剩余条目
- **When**：调用 ReviewItem (reviewStatus=3)
- **Then**：调用 DeleteMistakeItem 和 MarkUploadRecordAsReturned

### UT-09 ReviewItem_WithConfirm_ShouldMigrateImagesAndCleanupUploadRecord
- **Given**：确认成功，有 removedImagePaths
- **When**：调用 ReviewItem (reviewStatus=2)
- **Then**：调用 RemoveImagesFromRecord 和 DeleteUploadRecordAfterReview

### UT-10 ReviewItem_WithRejectAndEmptySourceUploadId_ShouldNotMarkUploadAsReturned
- **Given**：驳回成功但 sourceUploadId 为空
- **When**：调用 ReviewItem (reviewStatus=3)
- **Then**：不调用 MarkUploadRecordAsReturned

### UT-11 ReviewItem_WithRejectAndMarkReturnedFailure_ShouldStillReturnSuccess
- **Given**：驳回成功但 MarkUploadRecordAsReturned 抛出异常
- **When**：调用 ReviewItem (reviewStatus=3)
- **Then**：仍返回 success

### UT-12 BatchReview_WithItemsArray_ShouldExtractSubjectAndGrade
- **Given**：Items 包含 subject 和 grade
- **When**：调用 BatchReview
- **Then**：gRPC 请求包含正确的 subject 和 grade

## 科目权限校验测试 (REV-06)

### UT-13 ReviewItem_WithNoTeacherSubjects_ShouldReturnError
- **Given**：教师未分配科目
- **When**：调用 ReviewItem
- **Then**：返回 success=false，message 包含"科目"

### UT-14 ReviewItem_WithSubjectNotInTeacherSubjects_ShouldReturnPermissionError
- **Given**：请求 Subject=5，教师科目为 [1,2]
- **When**：调用 ReviewItem
- **Then**：返回 success=false，message 包含"审核权限"

### UT-15 ReviewItem_WithSubjectInTeacherSubjects_ShouldProceed
- **Given**：请求 Subject=1，教师科目为 [1,2]
- **When**：调用 ReviewItem
- **Then**：正常执行审核

### UT-16 ReviewItem_WithoutSubject_ShouldFetchItemAndCheckPermission
- **Given**：请求未提供 Subject，错题 Subject=3，教师科目为 [1,2]
- **When**：调用 ReviewItem
- **Then**：返回 success=false，message 包含"审核权限"

### UT-17 BatchReview_WithSubjectNotInTeacherSubjects_ShouldMarkAsFailed
- **Given**：Items 中 Subject=5，教师科目为 [1,2]
- **When**：调用 BatchReview
- **Then**：failedIds 包含该 ID，processedCount=0

### UT-18 BatchReview_WithNoTeacherSubjects_ShouldReturnError
- **Given**：教师未分配科目
- **When**：调用 BatchReview
- **Then**：返回 success=false，message 包含"科目"

### UT-19 BatchReview_WithIdsOnly_ShouldFetchAndCheckPermission
- **Given**：仅提供 Ids（无 Subject），错题 Subject=3，教师科目为 [1,2]
- **When**：调用 BatchReview
- **Then**：failedIds 包含该 ID

## 审核编排逻辑 UT（ReviewItem + 完成审核）

### UT-20 ReviewItem_Confirm_ShouldMigrateImagesAndCleanupUploadRecord
- **Given**：确认审核成功，Mistake 返回 removedImagePaths，Student RemoveImagesFromRecord 和 DeleteUploadRecordAfterReview 均成功
- **When**：调用 ReviewItem (reviewStatus=2)
- **Then**：调用 RemoveImagesFromRecord 传入 removedImagePaths，调用 DeleteUploadRecordAfterReview，返回 success=true

### UT-21 ReviewItem_Confirm_WhenRemoveImagesFails_ShouldStillReturnSuccess
- **Given**：确认审核成功，但 Student RemoveImagesFromRecord 抛出异常
- **When**：调用 ReviewItem (reviewStatus=2)
- **Then**：记录错误日志，仍返回 success=true（图片清理失败不阻塞审核确认）

### UT-22 ReviewItem_Confirm_WhenDeleteUploadRecordFails_ShouldStillReturnSuccess
- **Given**：确认审核成功，RemoveImagesFromRecord 成功，但 DeleteUploadRecordAfterReview 抛出异常
- **When**：调用 ReviewItem (reviewStatus=2)
- **Then**：记录错误日志，仍返回 success=true

### UT-23 ReviewItem_Reject_NoRemainingItems_ShouldDeleteItemAndMarkUploadReturned
- **Given**：驳回成功，该上传记录下无剩余待审核条目，sourceUploadId 非空
- **When**：调用 ReviewItem (reviewStatus=3)
- **Then**：调用 DeleteMistakeItem，调用 MarkUploadRecordAsReturned，返回 success=true

### UT-24 ReviewItem_Reject_HasRemainingItems_ShouldNotMarkUploadReturned
- **Given**：驳回成功，该上传记录下仍有其他待审核条目
- **When**：调用 ReviewItem (reviewStatus=3)
- **Then**：调用 DeleteMistakeItem，不调用 MarkUploadRecordAsReturned

### UT-25 ReviewItem_Reject_EmptySourceUploadId_ShouldNotMarkUploadReturned
- **Given**：驳回成功，但 sourceUploadId 为空
- **When**：调用 ReviewItem (reviewStatus=3)
- **Then**：调用 DeleteMistakeItem，不调用 MarkUploadRecordAsReturned

### UT-26 ReviewItem_Reject_MarkReturnedFails_ShouldStillReturnSuccess
- **Given**：驳回成功，MarkUploadRecordAsReturned 抛出异常
- **When**：调用 ReviewItem (reviewStatus=3)
- **Then**：记录错误日志，仍返回 success=true

### UT-27 BatchReview_AllConfirm_ShouldMigrateAndCleanupAll
- **Given**：批量确认多个条目，所有条目均成功
- **When**：调用 BatchReview (reviewStatus=2)
- **Then**：每个条目均触发 RemoveImagesFromRecord 和 DeleteUploadRecordAfterReview，processedCount 等于条目数，failedCount=0

### UT-28 BatchReview_MixedConfirmAndReject_ShouldHandleEachCorrectly
- **Given**：批量审核中部分确认、部分驳回
- **When**：调用 BatchReview
- **Then**：确认条目触发图片迁移和清理，驳回条目触发删除和退回检查
