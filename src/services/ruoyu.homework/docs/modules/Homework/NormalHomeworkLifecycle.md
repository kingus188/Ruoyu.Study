# 一次性作业生命周期

Normal 作业必须记录创建教师。教师列表同时返回 Normal 单项和按批次聚合的 PeriodicCheckIn。

- Normal 在 `Pending`、`Submitted` 和 `Reviewed` 状态都允许提交图片；首次提交将 `Pending` 更新为 `Submitted`，后续提交追加图片并保持当前状态和已有批阅结果。
- 每次提交最多包含 9 张新图片，单个作业累计最多 30 张；正式路径必须匹配 `uploads/homework/{homeworkId}/{studentId}/`。未提供新备注时保留原提交备注。
- 提交后持久化 `submission_comments` 和 `submitted_at`。
- 仅作业所属教师可在 `Submitted` 状态批阅，分数范围 0–100；成功后持久化 `score`、`review_comments`、`reviewed_by`、`reviewed_at`。
- 作业要求、学生提交备注、教师评语分别使用 `assignment_instructions`、`submission_comments`、`review_comments`。
- `/api/admin/homework/teacher/tasks` 提供教师统一任务列表；`/api/admin/storage/image-references` 向 OSS 审计提供正式图片引用。

跨上下文的图片转正与引用主责见 [ADR-0005](../../../../../../docs/adr/0005-homework-image-promotion-and-reference-ownership.md)。
