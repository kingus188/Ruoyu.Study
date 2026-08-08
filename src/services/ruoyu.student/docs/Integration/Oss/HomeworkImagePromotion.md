# Homework 图片转正

- `POST /api/oss/homework-images/promote` 接收 `studentId`、`homeworkId`、1–9 个 `partIds`。
- 源路径固定为 `uploads/staging/{partId}/upload.jpg`，目标路径固定为 `uploads/homework/{homeworkId}/{studentId}/{partId}.jpg`。
- 全部复制成功后才删除暂存源；部分失败时删除本次新建目标。目标已存在时按幂等成功处理。
- `POST /api/oss/homework-images/delete` 只允许删除与 homework/student 专属前缀匹配的路径，用于 BFF 提交失败补偿。
- `POST /api/oss/homework-review-images/promote` 把单个暂存 JPEG 转正到 `uploads/homework/{homeworkId}/{studentId}/reviews/{revisionId}.jpg`；所有 ID 必须为规范 UUID，已存在目标按幂等成功处理。
- `POST /api/oss/homework-review-images/delete` 只能删除上述 `reviews/` 专属前缀，用于 Teacher BFF 在 Homework 版本写入失败时补偿。Student 只代理 OSS 写入，不拥有批注或 Review 生命周期。
- `GET /api/oss/homework-image-content` 只接受 `uploads/homework/` 路径，供已在 Portal 边界完成作业归属校验的 BFF 同源读取 Canvas 原图；不向浏览器暴露内部 OSS 地址。

跨上下文依据见 [ADR-0005](../../../../../../docs/adr/0005-homework-image-promotion-and-reference-ownership.md)。
