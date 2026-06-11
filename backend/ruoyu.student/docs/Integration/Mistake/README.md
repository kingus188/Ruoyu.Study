# Mistake

本功能块描述 `ruoyu.student` 与 `ruoyu.mistake` 之间的交互点。

当前功能点：

- [SubmitMistakeUpload](./SubmitMistakeUpload/01-FEATURE.md)
- [RemoveImagesFromRecord](./RemoveImagesFromRecord/01-FEATURE.md)
- [MarkUploadRecordAsReturned](#markuploadrecordasreturned)（待补充完整文档集）
- [DeleteUploadRecordAfterReview](#deleteuploadrecordafterreview)（待补充完整文档集）

边界说明：

- `student -> mistake`：把上传分析后的图片分组提交为错题条目
- `mistake -> student`：在审核或清理完成后回清 student 侧上传记录

## MarkUploadRecordAsReturned

mistake 在审核后将上传记录标记为 Returned（退回），拒绝 Processing 状态的记录。

关键行为：
- 请求包含 `recordId`、`studentId`、`comments`
- 记录状态为 Processing 时拒绝操作，返回 `success = false`
- 成功时将记录状态设为 Returned，并更新 comments
- 使用 `GetByIdAndStudentIdAsync(id, studentId)` 校验 studentId 与记录的归属关系，防止越权操作

## DeleteUploadRecordAfterReview

mistake 在审核完成后删除已无图片的上传记录。

关键行为：
- 请求包含 `recordId`、`studentId`
- 记录不存在时返回 `success = true`（视为已达目标状态）
- 记录仍有图片时拒绝删除，返回 `success = false`
- 成功时删除记录及关联指纹（不删除 OSS 文件——mistake 服务在审核完成后已复制/处理了图片，student 侧无需再清理 OSS）
