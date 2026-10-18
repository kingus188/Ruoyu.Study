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

### UT-03 ReviewItem_WithRejectStatus_ShouldDeleteItemAndMarkUploadAsReturned
- **Given**：退回成功，无剩余条目
- **When**：调用 ReviewItem (reviewStatus=3)
- **Then**：调用 DeleteMistakeItem 和 MarkUploadRecordAsReturned

### UT-04 ReviewItem_WithConfirm_ShouldMigrateImagesAndCleanupUploadRecord
- **Given**：确认成功，有 removedImagePaths
- **When**：调用 ReviewItem (reviewStatus=2)
- **Then**：调用 RemoveImagesFromRecord 和 DeleteUploadRecordAfterReview

### UT-05 ReviewItem_WithRejectAndEmptySourceUploadId_ShouldNotMarkUploadAsReturned
- **Given**：退回成功但 sourceUploadId 为空
- **When**：调用 ReviewItem (reviewStatus=3)
- **Then**：不调用 MarkUploadRecordAsReturned

### UT-06 ReviewItem_WithRejectAndMarkReturnedFailure_ShouldStillReturnSuccess
- **Given**：退回成功但 MarkUploadRecordAsReturned 抛出异常
- **When**：调用 ReviewItem (reviewStatus=3)
- **Then**：仍返回 success

## 科目权限校验测试

实现位于共享测试 `src/ruoyu.common/test/Ruoyu.Study.MistakeReviewBff.Shared.Tests/MistakeReviewSubjectRuleTests.cs`（IKMMZ1）。

### UT-07 ReviewItem_ReviewerWithoutSubjects_Returns403WithoutMistakeCall
- **Given**：教师未分配科目
- **When**：调用 ReviewItem
- **Then**：返回 403 `MISTAKE_SUBJECT_FORBIDDEN`，不调用 Mistake

### UT-08 ReviewItem_RequestedSubjectOutOfScope_Returns403WithoutMistakeCall
- **Given**：请求 Subject=3，错题 Subject=1，教师科目为 [1,2]
- **When**：调用 ReviewItem
- **Then**：返回 403 `MISTAKE_SUBJECT_FORBIDDEN`，不调用 Mistake

### UT-09 ReviewItem_InSubjectItemWithInSubjectRequestedSubject_ForwardsTheReview
- **Given**：错题 Subject=1，请求 Subject=1 或 2（授权科目之间改科目），教师科目为 [1,2]
- **When**：调用 ReviewItem
- **Then**：正常执行审核，把请求的 Subject 透传给 Mistake；不带 Subject 且错题在授权科目内时同样执行（`ReviewItem_InSubjectItemWithoutRequestedSubject_ForwardsTheReview`）

### UT-10 ReviewItem_ItemOutOfSubject_Returns403WithoutReview
- **Given**：错题 Subject=3，教师科目为 [1,2]；请求带授权科目内的 Subject=1，或不带 Subject
- **When**：调用 ReviewItem
- **Then**：返回 403 `MISTAKE_SUBJECT_FORBIDDEN`，不调用审核写入（`ReviewItem_ItemOutOfSubjectWithInSubjectRequestedSubject_Returns403WithoutReview`、`ReviewItem_ItemOutOfSubjectWithoutRequestedSubject_Returns403WithoutReview`）；错题不存在返回 404（`ReviewItem_ItemNotFound_Returns404WithoutReview`）

## 审核编排逻辑 UT（ReviewItem + 完成审核）

### UT-11 ReviewItem_Confirm_ShouldMigrateImagesAndCleanupUploadRecord
- **Given**：确认审核成功，Mistake 返回 removedImagePaths，Student RemoveImagesFromRecord 和 DeleteUploadRecordAfterReview 均成功
- **When**：调用 ReviewItem (reviewStatus=2)
- **Then**：调用 RemoveImagesFromRecord 传入 removedImagePaths，调用 DeleteUploadRecordAfterReview，返回 success=true

### UT-12 ReviewItem_Confirm_WhenRemoveImagesFails_ShouldStillReturnSuccess
- **Given**：确认审核成功，但 Student RemoveImagesFromRecord 抛出异常
- **When**：调用 ReviewItem (reviewStatus=2)
- **Then**：记录错误日志，仍返回 success=true（图片清理失败不阻塞审核确认）

### UT-13 ReviewItem_Confirm_WhenDeleteUploadRecordFails_ShouldStillReturnSuccess
- **Given**：确认审核成功，RemoveImagesFromRecord 成功，但 DeleteUploadRecordAfterReview 抛出异常
- **When**：调用 ReviewItem (reviewStatus=2)
- **Then**：记录错误日志，仍返回 success=true

### UT-14 ReviewItem_Reject_NoRemainingItems_ShouldDeleteItemAndMarkUploadReturned
- **Given**：退回成功，该上传记录下无剩余待审核条目，sourceUploadId 非空
- **When**：调用 ReviewItem (reviewStatus=3)
- **Then**：调用 DeleteMistakeItem，调用 MarkUploadRecordAsReturned，返回 success=true

### UT-15 ReviewItem_Reject_HasRemainingItems_ShouldNotMarkUploadReturned
- **Given**：退回成功，该上传记录下仍有其他待审核条目
- **When**：调用 ReviewItem (reviewStatus=3)
- **Then**：调用 DeleteMistakeItem，不调用 MarkUploadRecordAsReturned

### UT-16 ReviewItem_Reject_EmptySourceUploadId_ShouldNotMarkUploadReturned
- **Given**：退回成功，但 sourceUploadId 为空
- **When**：调用 ReviewItem (reviewStatus=3)
- **Then**：调用 DeleteMistakeItem，不调用 MarkUploadRecordAsReturned

### UT-17 ReviewItem_Reject_MarkReturnedFails_ShouldStillReturnSuccess
- **Given**：退回成功，MarkUploadRecordAsReturned 抛出异常
- **When**：调用 ReviewItem (reviewStatus=3)
- **Then**：记录错误日志，仍返回 success=true
