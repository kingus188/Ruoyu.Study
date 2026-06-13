# AdminPortalUploadRecordCrud — 任务拆解

## 开发任务

- [x] 确认 admin_portal 的上传记录管理页面调用了哪些 student 接口
- [x] 核对删除记录时的级联清理逻辑
- [x] 在 proto 中定义 AdminDeleteUploadRecord、AdminResetUploadRecordStatus、AdminRemoveImageFromRecord、AdminCompleteUploadReviewAsUnderReview 四个 RPC
- [x] 在 ImageUploadDomainService 中实现 Admin 版本方法（无需 studentId）
- [x] 在 StudentManagementGrpcServiceImpl 中实现四个管理端 RPC 方法

## 文档任务

- [x] 保持本功能点与 UploadRecord 模块文档的描述一致

## 验证任务

- [x] 验证查看上传记录列表
- [x] 验证删除和重置状态操作
- [x] 验证审核后清理流程
