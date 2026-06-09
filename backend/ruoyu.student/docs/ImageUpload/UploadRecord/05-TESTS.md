# UploadRecord — 测试计划 (TESTS)

测试工具：`xUnit + Moq`。测试基类：`TestBase`（提供 EF Core 测试数据库上下文、OSS Moq、队列 Moq）。现有测试文件：`test/Services/ImageUploadDomainServiceTests.cs`。

## 单元测试 — Given-When-Then 格式

### UT-01 创建上传记录（验证 SPEC FR-01/FR-04）

- **Given**：一个有效的 `ImageUploadRecordModel`（含 `StudentId="student-1"`）和 1 张不同的图片字节。
- **When**：调用 `UploadImagesAsync(record, images)`。
- **Then**：`result.Success == true`；`result.Record != null`；`result.Record.Id != Guid.Empty`；`result.Record.Status == (int)UploadStatus.Pending`；`result.Record.ImagePaths.Count == 1`；`result.Duplicates.Count == 0`。

### UT-02 同批次去重（验证 SPEC FR-02）

- **Given**：同批次两张完全相同的图片字节。
- **When**：调用 `UploadImagesAsync`。
- **Then**：`result.Success == false`；`result.Duplicates.Count >= 1`；`result.Duplicates[i].UploadRecordId == Guid.Empty`；数据库不应存在任何新记录。

### UT-03 跨批次去重（验证 SPEC FR-03）

- **Given**：先成功上传一批图片；随后用相同字节再次上传。
- **When**：第二次调用 `UploadImagesAsync`。
- **Then**：第二次 `result.Success == false`；`result.Duplicates[0].UploadRecordId != Guid.Empty`；第一次上传的记录不受影响。

### UT-04 按 id+studentId 查询记录（验证 SPEC FR-12）

- **Given**：已创建的上传记录。
- **When**：使用正确 `id` 与正确 `studentId` 查询；再用相同 `id` 与错误 `studentId` 查询。
- **Then**：第一次返回非空且字段一致；第二次返回 `null`。

### UT-05 分页查询参数边界（验证 SPEC FR-13）

- **Given**：已创建 5 条记录。
- **When**：用 `page=0`、`pageSize=200`、`status=0` 查询。
- **Then**：返回 `Items.Count` 受限制为 ≤100；`page` 被视为 1；`status=0` 不过滤。

### UT-06 删除记录与状态保护（验证 SPEC FR-14）

- **Given**：Pending 状态的记录；以及被手工设置为 Processing 状态的记录。
- **When**：分别调用 `DeleteUploadRecordAsync`。
- **Then**：Pending 的删除返回 `true`，再查询为 `null`，OSS.DeleteAsync 被调用 1 次；Processing 的删除返回 `false`，记录仍存在。

### UT-07 审核后删除：保留有图片的记录（验证 SPEC FR-15）

- **Given**：Completed 状态且含 2 张图片的记录。
- **When**：调用 `DeleteUploadRecordAfterReviewAsync`。
- **Then**：返回 `false`；记录仍存在。

### UT-08 审核后删除：删除无图片的记录（验证 SPEC FR-15）

- **Given**：先删除记录全部图片，再调用审核后删除。
- **When**：同上。
- **Then**：返回 `true`；记录不可查询。

### UT-09 审核后删除：记录不存在时幂等（验证 SPEC FR-15）

- **Given**：从未存在的 `Guid.NewGuid()` 与随机 studentId。
- **When**：调用 `DeleteUploadRecordAfterReviewAsync`。
- **Then**：返回 `true`；无抛异常。

### UT-10 标记退回（验证 SPEC FR-08）

- **Given**：Pending 状态记录；以及 Processing 状态记录。
- **When**：分别调用 `MarkUploadRecordAsReturnedAsync(id, studentId, "图片不清晰")`。
- **Then**：第一条返回 `true` 且 `Status==Returned` 且 `Comments=="图片不清晰"`；第二条返回 `false`。

### UT-11 移除最后一张图片（验证 SPEC FR-10）

- **Given**：含 1 张图片的 Pending 记录。
- **When**：调用 `RemoveImageFromRecordAsync(id, studentId, 0)`。
- **Then**：`result.Success==true`；`result.RecordDeleted==true`；`result.RemainingImageCount==0`；再查询为 `null`。

### UT-12 从 staging 上传 / 追加（验证 SPEC FR-05 / FR-02 / FR-03 追加分支）

- **Given**：mock `OSS.DownloadAsync` 返回可计算哈希的字节，`CopyObjectAsync` 成功；已有一条记录存在。
- **When**：调用 `UploadImagesFromStagingAsync` 或 `AppendImagesToRecordAsync`。
- **Then**：`Success==true`；`Record.ImagePaths` 与 staging 路径无关；staging 路径被 `DeleteAsync`；追加后记录 `Status` 被重置为 Pending 并触发 `Enqueue`。

### UT-13 旋转图片（验证 SPEC FR-17）

- **Given**：一张有效 JPEG 字节已上传。
- **When**：分别以 0/90/180/270/45 度、越界索引、错误 studentId 调用 `RotateUploadImageAsync`。
- **Then**：0/90/180/270 返回 true；45 度、越界索引、错误 studentId 返回 false；成功路径会删除旧指纹并写入新指纹。

### UT-14 图片存在性校验（验证 SPEC FR-16）

- **Given**：先上传 2 张不同图片得到 hash1/hash2。
- **When**：调用 `CheckImagesExistAsync(studentId, [hash1, "not-exist"])``。
- **Then**：返回 `Count == 2`；第 0 项 `Exists==true && UploadRecordId != Guid.Empty`；第 1 项 `Exists==false`。

### UT-15 创建退回记录（验证 SPEC FR-09）

- **Given**：mock `OSS.DownloadAsync` 返回可计算哈希的字节。
- **When**：调用 `CreateReturnedRecordAsync(studentId, [path1, path2], "重新上传")`。
- **Then**：`Success==true`；`Record.Status == (int)UploadStatus.Returned`；指纹表写入 2 条。

## 集成测试

### IT-01 端到端上传 → 查询 → 删除 → 再查询

1. 使用真实的测试数据库上下文与 mock OSS/队列。
2. 创建 5 张图片上传。
3. `GetUploadRecordsAsync(studentId, 0, 1, 10)` 应返回该条记录。
4. `DeleteUploadRecordAsync(id, studentId, true)` 成功。
5. `GetUploadRecordAsync(id, studentId)` 返回 `null`；`GetByHashesAndStudentIdAsync` 返回空列表；`OSS.DeleteAsync` 被调用 5 次。

### IT-02 上传失败回滚

1. mock `OSS.UploadAsync` 在第 2 张图片抛出 `HttpRequestException`。
2. 调用 `UploadImagesAsync` 时应抛出异常。
3. 断言：数据库中无记录；第 1 张成功上传的 OSS 文件已触发 `DeleteAsync`。

## 边界和异常测试

- EX-01 `imagePaths` 传入 `null` 或空列表 → 由调用方处理，领域服务不抛异常但按空列表处理。
- EX-02 图片索引越界（负数或 `>= ImagePaths.Count`）→ `RemoveImageFromRecordAsync` / `RotateUploadImageAsync` 返回失败消息。
- EX-03 旋转角度非法（非 0/90/180/270）→ `RotateUploadImageAsync` 返回 `false`。
- EX-04 重复调用 `MarkUploadRecordCompletedAsync` → 幂等成功。
- EX-05 `OSS.DeleteAsync` 自身抛异常 → `SafeDeleteOssFileAsync` 捕获并记录警告，不中断主流程。
- EX-06 `GetUploadRecordsAsync` 的 `status` 为负数或 `0` → `status=0` 表示"不限状态"。

## 现有测试映射（到 SPEC 功能要求）

| 测试方法 | 验证 SPEC 项 |
| --- | --- |
| `UploadImagesAsync_ShouldUploadAndSaveToDb` | FR-01, FR-04 |
| `UploadImagesAsync_WhenSameImageInBatch_ShouldReturnDuplicate` | FR-02 |
| `UploadImagesAsync_WhenImageAlreadyExistsInDb_ShouldReturnDuplicates` | FR-03 |
| `GetUploadRecordAsync_ShouldReturnRecord` | FR-12 |
| `GetUploadRecordAsync_WithWrongStudentId_ShouldReturnNull` | FR-12 |
| `GetUploadRecordsAsync_ShouldReturnPagedResults` | FR-13 |
| `DeleteUploadRecordAsync_WhenPending_ShouldDelete` | FR-14 |
| `DeleteUploadRecordAsync_WhenProcessing_ShouldNotDelete` | FR-14 |
| `DeleteUploadRecordAfterReviewAsync_ShouldNotDeleteWhenRecordHasRemainingImages` | FR-15 |
| `DeleteUploadRecordAfterReviewAsync_ShouldDeleteWhenNoRemainingImages` | FR-15 |
| `DeleteUploadRecordAfterReviewAsync_ShouldReturnTrueWhenRecordNotFound` | FR-15 |
| `MarkUploadRecordAsReturnedAsync_ShouldMarkRecordAsReturned` | FR-08 |
| `MarkUploadRecordAsReturnedAsync_ShouldFailWhenProcessing` | FR-08 |
| `UploadImagesFromStagingAsync_ShouldUploadFromStaging` | FR-05 |
| `RemoveImageFromRecordAsync_WhenLastImage_ShouldDeleteRecord` | FR-10 |
| `CreateReturnedRecordAsync_ShouldCreateReturnedRecord` | FR-09 |
| `AppendImagesToRecordAsync_ShouldAppendImages` | FR-02/FR-03（追加路径） |
| `RotateUploadImageAsync_WhenImageRotated_ShouldUpdateRecord` | FR-17 |
| `RotateUploadImageAsync_WhenInvalidRotation_ShouldReturnFalse` | FR-17 |
| `RotateUploadImageAsync_WhenImageIndexInvalid_ShouldReturnFalse` | FR-17 |
| `RotateUploadImageAsync_WhenStudentIdMismatch_ShouldReturnFalse` | FR-17 |
| `CheckImagesExistAsync_ShouldReturnCorrectResults` | FR-16 |
