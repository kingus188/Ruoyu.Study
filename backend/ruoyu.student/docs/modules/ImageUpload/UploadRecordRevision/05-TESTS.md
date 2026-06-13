# UploadRecordRevision — 测试计划 (TESTS)

测试工具：`xUnit + Moq`。测试基类：`TestBase`（提供 EF Core 测试数据库上下文、OSS Moq、队列 Moq）。现有测试文件：`test/Services/ImageUploadDomainServiceTests.cs`。

## 单元测试 — Given-When-Then 格式

### UT-01 标记退回（验证 SPEC FR-06）

- **Given**：Pending 状态记录；以及 Processing 状态记录。
- **When**：分别调用 `MarkUploadRecordAsReturnedAsync(id, studentId, "图片不清晰")`。
- **Then**：第一条返回 `true` 且 `Status==Returned` 且 `Comments=="图片不清晰"`；第二条返回 `false`。

### UT-02 移除最后一张图片（验证 SPEC FR-02）

- **Given**：含 1 张图片的 Pending 记录。
- **When**：调用 `RemoveImageFromRecordAsync(id, studentId, 0)`。
- **Then**：`result.Success==true`；`result.RecordDeleted==true`；`result.RemainingImageCount==0`；再查询为 `null`。

### UT-03 追加图片（验证 SPEC FR-01）

- **Given**：mock `OSS.DownloadAsync` 返回可计算哈希的字节，`CopyObjectAsync` 成功；已有一条 Returned 状态记录存在。
- **When**：调用 `AppendImagesToRecordAsync`。
- **Then**：`Success==true`；`Record.ImagePaths` 数量增加；追加后记录 `Status` 被重置为 Pending 并触发 `Enqueue`。

### UT-04 审核后删除：保留有图片的记录（验证 SPEC FR-08）

- **Given**：UnderReview 状态且含 2 张图片的记录。
- **When**：调用 `DeleteUploadRecordAfterReviewAsync`。
- **Then**：返回 `false`；记录仍存在。

### UT-05 审核后删除：删除无图片的记录（验证 SPEC FR-08）

- **Given**：先删除记录全部图片，再调用审核后删除。
- **When**：同上。
- **Then**：返回 `true`；记录不可查询。

### UT-06 审核后删除：记录不存在时幂等（验证 SPEC FR-08）

- **Given**：从未存在的 `Guid.NewGuid()` 与随机 studentId。
- **When**：调用 `DeleteUploadRecordAfterReviewAsync`。
- **Then**：返回 `true`；无抛异常。

### UT-07 旋转图片（验证 SPEC FR-09）

- **Given**：一张有效 JPEG 字节已上传。
- **When**：分别以 0/90/180/270/45 度、越界索引、错误 studentId 调用 `RotateUploadImageAsync`。
- **Then**：0/90/180/270 返回 true；45 度、越界索引、错误 studentId 返回 false；成功路径会删除旧指纹并写入新指纹。

### UT-08 创建退回记录（验证 SPEC FR-07）

- **Given**：mock `OSS.DownloadAsync` 返回可计算哈希的字节。
- **When**：调用 `CreateReturnedRecordAsync(studentId, [path1, path2], "重新上传")`。
- **Then**：`Success==true`；`Record.Status == (int)UploadStatus.Returned`；指纹表写入 2 条。

## 集成测试

### IT-01 退回 → 追加 → 重入队列 → 完成

1. 使用真实的测试数据库上下文与 mock OSS/队列。
2. 创建上传记录（依赖 [ImageUploadSubmit](../ImageUploadSubmit/05-TESTS.md) 的测试流程）。
3. `MarkUploadRecordAsReturnedAsync(id, studentId, "请修改")` 成功，状态变为 Returned。
4. `AppendImagesToRecordAsync(id, studentId, stagingPaths)` 成功，状态重置为 Pending，`Enqueue` 被调用。
5. `MarkUploadRecordUnderReviewAsync(id, studentId)` 成功，状态变为 UnderReview。

### IT-02 退回 → 移除图片 → 记录自动删除

1. 创建含 1 张图片的上传记录。
2. `MarkUploadRecordAsReturnedAsync` 成功。
3. `RemoveImageFromRecordAsync(id, studentId, 0)` 返回 `RecordDeleted=true`。
4. `GetUploadRecordAsync(id, studentId)` 返回 `null`；指纹表无残留。

## 边界和异常测试

- EX-01 图片索引越界（负数或 `>= ImagePaths.Count`）→ `RemoveImageFromRecordAsync` / `RotateUploadImageAsync` 返回失败消息。
- EX-02 旋转角度非法（非 0/90/180/270）→ `RotateUploadImageAsync` 返回 `false`。
- EX-03 重复调用 `MarkUploadRecordUnderReviewAsync` → 幂等成功。
- EX-04 `Processing` 状态下调用 `MarkUploadRecordAsReturnedAsync` / `AppendImagesToRecordAsync` / `RemoveImageFromRecordAsync` → 均返回失败。
- EX-05 `OSS.DeleteAsync` 自身抛异常 → `SafeDeleteOssFileAsync` 捕获并记录警告，不中断主流程。

## 现有测试映射（到 SPEC 功能要求）

| 测试方法 | 验证 SPEC 项 |
| --- | --- |
| `MarkUploadRecordAsReturnedAsync_ShouldMarkRecordAsReturned` | FR-06 |
| `MarkUploadRecordAsReturnedAsync_ShouldFailWhenProcessing` | FR-06 |
| `RemoveImageFromRecordAsync_WhenLastImage_ShouldDeleteRecord` | FR-02 |
| `AppendImagesToRecordAsync_ShouldAppendImages` | FR-01 |
| `DeleteUploadRecordAfterReviewAsync_ShouldNotDeleteWhenRecordHasRemainingImages` | FR-08 |
| `DeleteUploadRecordAfterReviewAsync_ShouldDeleteWhenNoRemainingImages` | FR-08 |
| `DeleteUploadRecordAfterReviewAsync_ShouldReturnTrueWhenRecordNotFound` | FR-08 |
| `CreateReturnedRecordAsync_ShouldCreateReturnedRecord` | FR-07 |
| `RotateUploadImageAsync_WhenImageRotated_ShouldUpdateRecord` | FR-09 |
| `RotateUploadImageAsync_WhenInvalidRotation_ShouldReturnFalse` | FR-09 |
| `RotateUploadImageAsync_WhenImageIndexInvalid_ShouldReturnFalse` | FR-09 |
| `RotateUploadImageAsync_WhenStudentIdMismatch_ShouldReturnFalse` | FR-09 |
