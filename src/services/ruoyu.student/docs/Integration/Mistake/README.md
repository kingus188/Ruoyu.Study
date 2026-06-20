# Mistake

本功能块描述 `ruoyu.student` 与 `ruoyu.mistake` 之间的交互点。

## 当前功能点

- [GetProcessingUploadRecords](./GetProcessingUploadRecords/01-FEATURE.md) — mistake 轮询已分类的上传记录
- [RemoveProcessedImages](./RemoveProcessedImages/01-FEATURE.md) — mistake 处理完图片后移除已处理路径
- [CreateReturnedUploadRecord](./CreateReturnedUploadRecord/01-FEATURE.md) — mistake 审核退回后创建退回记录

## 边界说明

- **依赖方向**：仅 `mistake -> student`（单向，无循环依赖）
- `mistake -> student`（轮询采集）：Mistake 服务定时轮询 Student 的 Processing 状态上传记录，获取标记为 "mistake" 的图片
- `mistake -> student`（处理完成）：Mistake 处理完图片后通知 Student 移除已处理路径，Student 自动删除空记录
- `mistake -> student`（退回）：Mistake 审核退回时创建新的 Returned 上传记录，与原始记录无关
- **不再有 student -> mistake 调用**：Student 服务不再调用 Mistake 服务，VL 分析已移至 Mistake
