# MarkUploadRecordAsReturned

## 功能名称和一句话概括

MarkUploadRecordAsReturned — `ruoyu.mistake` 在审核后将上传记录标记为 Returned（退回），通知 student 侧该记录已被退回处理。

## 所属功能块

- 功能块：`Integration / Mistake`
- 方向：`mistake -> student`

## 核心用户故事

1. **审核退回通知**：作为 Mistake 服务，当审核结果为退回时，我需要通知 student 将上传记录标记为 Returned 状态，以便学生重新提交或教师查看退回原因。
2. **防止越权操作**：作为系统，我希望只有记录所属的学生才能被标记退回，防止误操作其他学生的记录。

## 关键验收条件摘要

- AC-1：mistake 通过 `StudentLearningGrpcService.MarkUploadRecordAsReturned` 调用 student
- AC-2：请求必须包含 `record_id`、`student_id`、`comments`
- AC-3：student 校验 `studentId` 与记录的归属关系，防止越权
- AC-4：记录状态为 Processing 时拒绝操作，返回 `success = false`
- AC-5：成功时将记录状态设为 Returned，并更新 comments

## 范围外

- 不实现 mistake 的审核状态流转
- 不实现 portal 页面交互
- 不实现跨库分布式事务

## 文档索引

- [02-SPEC.md](./02-SPEC.md)
- [03-DESIGN.md](./03-DESIGN.md)
- [04-TASKS.md](./04-TASKS.md)
- [05-TESTS.md](./05-TESTS.md)
- [06-CONVENTIONS.md](./06-CONVENTIONS.md)
