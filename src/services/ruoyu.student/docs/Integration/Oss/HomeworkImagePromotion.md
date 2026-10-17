# Homework 图片转正

- `POST /api/oss/homework-images/promote` 接收 `studentId`、`homeworkId`、1–9 个 `partIds`。
- 源路径固定为 `uploads/staging/{partId}/upload.jpg`，目标路径固定为 `uploads/homework/{homeworkId}/{studentId}/{partId}.jpg`。
- 全部复制成功后才删除暂存源；部分失败时删除本次新建目标。目标已存在时按幂等成功处理。
- `POST /api/oss/homework-images/delete` 只允许删除与 homework/student 专属前缀匹配的路径，用于 BFF 提交失败补偿。
- 一次性作业提交和周期性打卡的每日提交都使用以上两个接口，合同相同；打卡时 `homeworkId` 为该学生自己的打卡作业 ID。
- 已废弃的 `POST /api/oss/homework-review-images/promote` 与 `POST /api/oss/homework-review-images/delete` 已移除；批注保存不再经过 Student，也不会创建新的 `reviews/` 对象。
- `GET /api/oss/homework-image-content` 只接受 `uploads/homework/` 路径，供已在 Portal 边界完成作业归属校验的 BFF 同源读取 Canvas 原图；不向浏览器暴露内部 OSS 地址。

学生图片转正依据见 [ADR-0005](../../../../../../docs/adr/0005-homework-image-promotion-and-reference-ownership.md)，当前批注 JSON 决定见 [ADR-0007](../../../../../../docs/adr/0007-homework-annotation-current-document.md)。
