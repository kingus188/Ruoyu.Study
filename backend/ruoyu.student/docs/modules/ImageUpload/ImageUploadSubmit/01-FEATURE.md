# 图片上传提交 (ImageUploadSubmit)

## 功能名称和一句话概括

图片上传提交 — 为学生端提供首次图片上传记录的创建与查询能力，基于 SHA-256 指纹实现去重，支持 PostgreSQL 持久化与阿里云 OSS 存储。

## 核心用户故事

1. **学生上传图片记录作业**：作为学生，我希望上传图片来提交作业（建议不超过 9 张，为 VL 分析能力边界），系统自动防止重复提交相同图片，让我专注于完成任务而不必担心误操作。

## 关键验收条件摘要

- AC-1：创建上传记录时，若图片在本次提交中出现重复或与该学生历史记录存在 SHA-256 碰撞，操作必须失败并返回重复项信息（记录 ID、图片索引、时间）。
- AC-2：按 `id + studentId` 查询单条记录；分页列表必须按创建时间倒序，每页最多 100 条。
- AC-3：删除记录必须同时清理其关联的指纹表条目；当 `deleteOssFiles=true` 时还需清理 OSS 文件。
- AC-4：状态为 `Processing` 或 `UnderReview` 的记录不得被删除，必须在 `Pending/UnderReview/Failed/Returned` 状态下才可操作（注：UnderReview 状态下删除、移除图片、追加图片均被阻止）。

> **UnderReview 状态锁定**：当 UploadRecord 处于 UnderReview (status=3) 状态时，学生端操作（删除记录、移除图片、追加图片）被阻止。UnderReview 语义为"审核中"——Assign 后标记，图片已分配给 MistakeItem，此时不允许学生修改记录内容。

## 明确列出"范围外"（不做什么）

- 不处理教师退回与学生重传流程（由 [UploadRecordRevision](../UploadRecordRevision/01-FEATURE.md) 负责）。
- 不处理图片追加（`AppendImagesToRecordAsync`）与移除（`RemoveImageFromRecordAsync`/`RemoveImagesFromRecordAsync`）。
- 不处理记录状态标记为 `Returned`/`UnderReview`、状态重置等修订流程。
- 不处理用户认证与权限校验（由上层 API 层负责）。
- 不实现 OSS 存储桶配置变更与生命周期管理（由运维侧 `IOssService` 实现处理）。
- 不处理图片的语义识别、分类、OCR 等分析逻辑（由分析队列消费者负责）。
- 不提供跨学生的数据查询或聚合接口。
- 不实现前端 UI 组件与交互细节。

## 关联功能

- [UploadRecordRevision](../UploadRecordRevision/01-FEATURE.md) — 教师退回后学生修改重传

## 文档索引

- [02-SPEC.md](./02-SPEC.md) — 详细需求与验收标准清单
- [03-DESIGN.md](./03-DESIGN.md) — 架构设计、接口签名与数据流
- [04-TASKS.md](./04-TASKS.md) — 开发/验证任务列表
- [05-TESTS.md](./05-TESTS.md) — 单元测试与集成测试计划
- [06-CONVENTIONS.md](./06-CONVENTIONS.md) — 约定与规范
