# MarkUploadRecordAsReturned — 设计说明

## 目录位置

```text
src/services/ruoyu.student/docs/Integration/Mistake/MarkUploadRecordAsReturned/
├── 01-FEATURE.md
├── 02-SPEC.md
├── 03-DESIGN.md
├── 04-TASKS.md
├── 05-TESTS.md
└── 06-CONVENTIONS.md
```

## 交互双方

- 调用方：`ruoyu.mistake`
- 被调用方：`ruoyu.student`
- 典型触发者：审核退回
- 协议：gRPC

## 推荐实现边界

- `ruoyu.mistake` 持有 `recordId`、`studentId`、`comments`，可选 `returnReason`
- `ruoyu.student` 负责定位上传记录并执行状态变更
- `StudentLearningGrpcServiceImpl.MarkUploadRecordAsReturned` 负责参数校验和调用
- `ImageUploadDomainService.MarkUploadRecordAsReturnedAsync` 负责业务逻辑

## 数据流

1. mistake 在审核退回后发起 `MarkUploadRecordAsReturned`
2. student 校验 `recordId` 格式和 `studentId` 非空
3. student 通过 `GetByIdAndStudentIdAsync(id, studentId)` 校验归属
4. student 检查记录状态，若为 Processing 则拒绝
5. student 将状态设为 Returned，更新 comments、return_reason（若提供）和 UpdatedAt
6. student 返回 `success = true/false`

## 错误处理

- 无效 recordId 格式：返回 `StatusCode.InvalidArgument`
- studentId 为空：返回 `StatusCode.InvalidArgument`
- 记录不存在或 studentId 不匹配：返回 `success = false`
- 记录状态为 Processing：返回 `success = false`

## 边界决策

- mistake 不直接写 student 数据库
- student 不接管 mistake 的审核状态
- 该交互只处理"状态标记"，不处理图片清理
