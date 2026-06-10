# 上传记录管理 — 约定与规范 (CONVENTIONS)

## 命名约定

| 类别 | 约定 | 示例 |
|------|------|------|
| 状态映射 | gRPC UploadStatus → Portal 字符串 | PENDING→"processing", FAILED→"failed", RETURNED→"returned" |
| 排序权重 | returned=0, failed=1, pending=2, processing=3 | SortOrder 字段 |
| 追加图片 staging | mistakes/staging/{partId}/upload.jpg | 与 ImageUpload 的 uploads/staging/ 不同 |

## 日志和安全要求

| 场景 | 日志级别 | 日志消息格式 |
|------|----------|-------------|
| 待处理列表查询失败 | Error | `待处理列表查询失败, StudentId: {StudentId}` |
| 上传记录列表查询失败 | Error | `上传记录列表查询失败, StudentId: {StudentId}` |
| 上传记录详情查询失败 | Error | `上传记录详情查询失败, Id: {Id}` |
| 删除图片失败 | Error | `删除图片失败, RecordId: {Id}, ImageIndex: {Index}` |
| 上传记录删除失败 | Error | `上传记录删除失败, Id: {Id}` |
| 追加图片服务调用失败 | Error | `追加图片服务调用失败, RecordId: {Id}` |

## 错误消息格式约定

| 场景 | HTTP 状态码 | 消息文本 |
|------|------------|---------|
| 缺少学生ID | 400 | "缺少学生ID" |
| 请至少上传一张图片 | 400 | "请至少上传一张图片" |
| 无效的上传片段标识 | 400 | "无效的上传片段标识" |
| 记录不存在 | 200 | "记录不存在" |
| 记录不存在或无权操作 | 200 | "记录不存在或无权操作" |
| 记录已锁定，无法删除 | 200 | "记录已锁定，无法删除" |
| 删除成功 | 200 | "删除成功" |
| 追加成功 | 200 | "追加成功" |
| 图片处理失败 | - | "图片处理失败，请重新上传" |
