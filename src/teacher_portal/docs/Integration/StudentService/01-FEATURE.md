# Student Service 集成 (StudentService)

## 核心用户故事

> 作为 Teacher Portal，我需要与 Student Service 交互以获取学生列表、设置默认学生和管理上传记录。

## 集成点清单

| 接口 | 方向 | 类型 | 用途 |
|------|------|------|------|
| StudentManagementGrpcService.GetStudentsByIdentityAccountId | 出 | gRPC | 获取教师关联的学生列表 |
| StudentManagementGrpcService.SetDefaultStudent | 出 | gRPC | 设置默认学生 |
| StudentLearningGrpcService.MarkUploadRecordAsReturned | 出 | gRPC | 驳回后标记上传记录为已退回 |
| StudentLearningGrpcService.RemoveImagesFromRecord | 出 | gRPC | 确认审核后移除已处理图片 |
| StudentLearningGrpcService.DeleteUploadRecordAfterReview | 出 | gRPC | 审核完成后删除上传记录 |

## 失败语义

| 场景 | 失败处理 |
|------|----------|
| 登录时获取学生列表失败 | 降级：HasStudent=false，不阻塞登录 |
| 审核后清理上传记录失败 | 仅记录 Warning 日志，不阻塞审核主流程 |
| 标记上传记录为已退回失败 | 仅记录 Warning 日志，不阻塞主流程 |

## 配置

| 配置项 | 说明 |
|--------|------|
| StudentService:GrpcUrl | gRPC 地址（默认 localhost:5005） |

## 文档索引

- [详细规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
