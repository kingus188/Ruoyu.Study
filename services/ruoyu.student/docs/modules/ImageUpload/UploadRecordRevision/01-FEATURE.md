# 上传记录修订 (UploadRecordRevision)

## 功能名称和一句话概括

上传记录修订 — 为学生端提供教师退回后的图片修改重传能力，包括图片追加、移除、状态标记（退回/完成/重置）、审核后清理等，基于 SHA-256 指纹实现去重，支持 PostgreSQL 持久化与阿里云 OSS 存储。

## 核心用户故事

1. **教师退回后学生重传**：作为学生，我希望当教师把某次上传退回时，可以从记录中删除个别不合格的图片或追加新图片，而不必整批重传，从而高效地完成修改。

## 关键验收条件摘要

- AC-1：状态为 `Processing` 的记录不得被退回、追加或移除图片，必须在 `Pending/UnderReview/Failed/Returned` 状态下才可操作。
- AC-2：移除最后一张图片应自动删除整条记录；批量移除指定 OSS 路径时，若路径全部被移除同样删除记录。
- AC-3：Mark 为 UnderReview/Returned、Reset 状态、追加图片后重置为 Pending 并重入分析队列，所有写操作必须在事务中完成。
- AC-4：审核后清理：若记录没有剩余图片则删除，否则保留并返回 false。

## 明确列出"范围外"（不做什么）

- 不处理首次上传图片创建记录的流程（由 [ImageUploadSubmit](../ImageUploadSubmit/01-FEATURE.md) 负责）。
- 不处理记录的查询与分页列表（由 [ImageUploadSubmit](../ImageUploadSubmit/01-FEATURE.md) 负责）。
- 不处理用户认证与权限校验（由上层 API 层负责）。
- 不实现 OSS 存储桶配置变更与生命周期管理（由运维侧 `IOssService` 实现处理）。
- 不处理图片的语义识别、分类、OCR 等分析逻辑（由分析队列消费者负责）。
- 不提供跨学生的数据查询或聚合接口。
- 不实现前端 UI 组件与交互细节。

## 关联功能

- [ImageUploadSubmit](../ImageUploadSubmit/01-FEATURE.md) — 学生首次上传图片

## 文档索引

- [02-SPEC.md](./02-SPEC.md) — 详细需求与验收标准清单
- [03-DESIGN.md](./03-DESIGN.md) — 架构设计、接口签名与数据流
- [04-TASKS.md](./04-TASKS.md) — 开发/验证任务列表
- [05-TESTS.md](./05-TESTS.md) — 单元测试与集成测试计划
- [06-CONVENTIONS.md](./06-CONVENTIONS.md) — 约定与规范
