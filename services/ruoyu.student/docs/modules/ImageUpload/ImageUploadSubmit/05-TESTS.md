# ImageUploadSubmit — 测试计划 (TESTS)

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

### UT-04 按 id+studentId 查询记录（验证 SPEC FR-06）

- **Given**：已创建的上传记录。
- **When**：使用正确 `id` 与正确 `studentId` 查询；再用相同 `id` 与错误 `studentId` 查询。
- **Then**：第一次返回非空且字段一致；第二次返回 `null`。

### UT-05 分页查询参数边界（验证 SPEC FR-07）

- **Given**：已创建 5 条记录。
- **When**：用 `page=0`、`pageSize=200`、`status=0` 查询。
- **Then**：返回 `Items.Count` 受限制为 ≤100；`page` 被视为 1；`status=0` 不过滤。

### UT-06 删除记录与状态保护（验证 SPEC FR-08）

- **Given**：Pending 状态的记录；以及被手工设置为 Processing 状态的记录。
- **When**：分别调用 `DeleteUploadRecordAsync`。
- **Then**：Pending 的删除返回 `true`，再查询为 `null`，OSS.DeleteAsync 被调用 1 次；Processing 的删除返回 `false`，记录仍存在。

### UT-07 从 staging 上传（验证 SPEC FR-05）

- **Given**：mock `OSS.DownloadAsync` 返回可计算哈希的字节，`CopyObjectAsync` 成功。
- **When**：调用 `UploadImagesFromStagingAsync`。
- **Then**：`Success==true`；`Record.ImagePaths` 与 staging 路径无关；staging 路径被 `DeleteAsync`。

### UT-08 图片存在性校验（验证 SPEC FR-09）

- **Given**：先上传 2 张不同图片得到 hash1/hash2。
- **When**：调用 `CheckImagesExistAsync(studentId, [hash1, "not-exist"])`。
- **Then**：返回 `Count == 2`；第 0 项 `Exists==true && UploadRecordId != Guid.Empty`；第 1 项 `Exists==false`。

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
- EX-02 `GetUploadRecordsAsync` 的 `status` 为负数或 `0` → `status=0` 表示"不限状态"。
- EX-03 `OSS.DeleteAsync` 自身抛异常 → `SafeDeleteOssFileAsync` 捕获并记录警告，不中断主流程。

## 现有测试映射（到 SPEC 功能要求）

| 测试方法 | 验证 SPEC 项 |
| --- | --- |
| `UploadImagesAsync_ShouldUploadAndSaveToDb` | FR-01, FR-04 |
| `UploadImagesAsync_WhenSameImageInBatch_ShouldReturnDuplicate` | FR-02 |
| `UploadImagesAsync_WhenImageAlreadyExistsInDb_ShouldReturnDuplicates` | FR-03 |
| `GetUploadRecordAsync_ShouldReturnRecord` | FR-06 |
| `GetUploadRecordAsync_WithWrongStudentId_ShouldReturnNull` | FR-06 |
| `GetUploadRecordsAsync_ShouldReturnPagedResults` | FR-07 |
| `DeleteUploadRecordAsync_WhenPending_ShouldDelete` | FR-08 |
| `DeleteUploadRecordAsync_WhenProcessing_ShouldNotDelete` | FR-08 |
| `UploadImagesFromStagingAsync_ShouldUploadFromStaging` | FR-05 |
| `CheckImagesExistAsync_ShouldReturnCorrectResults` | FR-09 |
