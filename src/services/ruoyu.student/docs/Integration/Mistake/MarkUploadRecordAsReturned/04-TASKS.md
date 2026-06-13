# MarkUploadRecordAsReturned — 任务拆解

## 开发任务

- [x] 确认 `MarkUploadRecordAsReturnedAsync` 使用 `GetByIdAndStudentIdAsync` 校验归属
- [x] 确认 Processing 状态拒绝逻辑已实现
- [x] 核对请求字段与 proto 的一致性

## 文档任务

- [x] 补充完整 6 件套文档

## 验证任务

- [x] 验证正常退回标记
- [x] 验证 Processing 状态拒绝
- [x] 验证 studentId 不匹配时返回 false
