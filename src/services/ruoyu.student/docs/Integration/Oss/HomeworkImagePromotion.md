# Homework 图片转正

- `POST /api/oss/homework-images/promote` 接收 `studentId`、`homeworkId`、1–9 个 `partIds`。
- 源路径固定为 `uploads/staging/{partId}/upload.jpg`，目标路径固定为 `uploads/homework/{homeworkId}/{studentId}/{partId}.jpg`。
- 全部复制成功后才删除暂存源；部分失败时删除本次新建目标。目标已存在时按幂等成功处理。
- `POST /api/oss/homework-images/delete` 只允许删除与 homework/student 专属前缀匹配的路径，用于 BFF 提交失败补偿。
- `POST /api/oss/homework-review-images/promote` 与 `POST /api/oss/homework-review-images/delete` 仅为历史兼容接口；自 ADR-0006 起 Teacher BFF 的批注保存链路不再调用它们，也不再创建新的 `reviews/` 对象。
- `GET /api/oss/homework-image-content` 只接受 `uploads/homework/` 路径，供已在 Portal 边界完成作业归属校验的 BFF 同源读取 Canvas 原图；不向浏览器暴露内部 OSS 地址。

学生图片转正依据见 [ADR-0005](../../../../../../docs/adr/0005-homework-image-promotion-and-reference-ownership.md)，批注 JSON 权威决定见 [ADR-0006](../../../../../../docs/adr/0006-homework-annotation-json-authority.md)。
