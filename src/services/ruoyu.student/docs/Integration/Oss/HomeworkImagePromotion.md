# Homework 图片转正

- `POST /api/oss/homework-images/promote` 接收 `studentId`、`homeworkId`、1–9 个 `partIds`。
- 源路径固定为 `uploads/staging/{partId}/upload.jpg`，目标路径固定为 `uploads/homework/{homeworkId}/{studentId}/{partId}.jpg`。
- 全部复制成功后才删除暂存源；部分失败时删除本次新建目标。目标已存在时按幂等成功处理。
- `POST /api/oss/homework-images/delete` 只允许删除与 homework/student 专属前缀匹配的路径，用于 BFF 提交失败补偿。

跨上下文依据见 [ADR-0005](../../../../../../docs/adr/0005-homework-image-promotion-and-reference-ownership.md)。
