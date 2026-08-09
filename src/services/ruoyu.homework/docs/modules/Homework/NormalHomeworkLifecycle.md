# 一次性作业生命周期

Normal 作业必须记录创建教师。教师列表同时返回 Normal 单项和按批次聚合的 PeriodicCheckIn。

- Normal 在 `Pending`、`Submitted` 和 `Reviewed` 状态都允许提交图片；首次提交将 `Pending` 更新为 `Submitted`，后续提交追加图片并保持当前状态和已有批阅结果。
- 每次提交最多包含 9 张新图片，单个作业累计最多 30 张；正式路径必须匹配 `uploads/homework/{homeworkId}/{studentId}/`。未提供新备注时保留原提交备注。
- 提交后持久化 `submission_comments` 和 `submitted_at`。
- 仅作业所属教师可在 `Submitted` 状态批阅，分数范围 0–100；成功后持久化 `score`、`review_comments`、`reviewed_by`、`reviewed_at`。
- 作业要求、学生提交备注、教师评语分别使用 `assignment_instructions`、`submission_comments`、`review_comments`。
- `/api/admin/homework/teacher/tasks` 提供教师统一任务列表；`/api/admin/storage/image-references` 向 OSS 审计提供正式图片引用。
- 教师可在 `Submitted` 或 `Reviewed` 状态为任一学生原图保存批注。原始 `image_paths` 不被替换；每次保存只创建记录完整矢量文档的 Annotation Revision，不生成新的永久图片。
- 批注写入使用 `baseRevisionNumber` 做乐观并发校验。整版回退以及按 mark、按 `batchId` 的选择性撤回或恢复，都追加新 Revision 并移动当前指针，不删除原版本、原图或历史 OSS 对象。
- Revision 的 `changeKind` 区分普通保存、整版回退、单标记/整批撤回和单标记/整批恢复。详情列表只内嵌当前矢量文档；教师可通过指定 Revision 查询接口读取历史完整文档，再将选定内容合并为新版本。
- 教师详情以学生原图和当前 Revision JSON 在前端叠加展示。历史版本已有的批改渲染图继续进入 `/api/admin/storage/image-references`，避免在独立清理决策形成前被 OSS 审计误删；新 Revision 不再创建渲染图。

学生图片转正与引用主责见 [ADR-0005](../../../../../../docs/adr/0005-homework-image-promotion-and-reference-ownership.md)，批注 JSON 权威决定见 [ADR-0006](../../../../../../docs/adr/0006-homework-annotation-json-authority.md)。
