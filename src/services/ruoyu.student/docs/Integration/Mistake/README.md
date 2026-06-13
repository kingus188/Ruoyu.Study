# Mistake

本功能块描述 `ruoyu.student` 与 `ruoyu.mistake` 之间的交互点。

## 当前功能点

- [SubmitMistakeUpload](./SubmitMistakeUpload/01-FEATURE.md) — 向 mistake 服务提交错题上传
- [RemoveImagesFromRecord](./RemoveImagesFromRecord/01-FEATURE.md) — mistake 审核后移除图片
- [MarkUploadRecordAsReturned](./MarkUploadRecordAsReturned/01-FEATURE.md) — mistake 审核退回后标记记录状态
- [DeleteUploadRecordAfterReview](./DeleteUploadRecordAfterReview/01-FEATURE.md) — mistake 审核完成后删除空记录

## 边界说明

- `student -> mistake`：把上传分析后的图片分组提交为错题条目
- `mistake -> student`：在审核或清理完成后回清 student 侧上传记录
