# Student Service 集成 (StudentService)

## 核心用户故事

> 作为 Teacher Portal，我需要与 Student Service 交互以获取学生列表、设置默认学生和管理上传记录。

## 集成点清单

| 接口 | 方向 | 类型 | 用途 |
|------|------|------|------|
| IStudentHttpClient.GetStudentsByIdentityAccountIdAsync | 出 | HTTP | 登录时获取当前账户关联的学生列表 |
| IStudentHttpClient.SetDefaultStudentAsync | 出 | HTTP | 设置默认学生 |
| IStudentHttpClient.MarkUploadRecordAsReturnedAsync | 出 | HTTP | 退回后标记上传记录为已退回 |
| IStudentHttpClient.RemoveImagesFromRecordAsync | 出 | HTTP | 确认审核后移除已处理图片 |
| IStudentHttpClient.DeleteUploadRecordAfterReviewAsync | 出 | HTTP | 审核完成后删除上传记录 |

## 失败语义

| 场景 | 失败处理 |
|------|----------|
| 登录时获取学生列表失败 | 降级：HasStudent=false，不阻塞登录 |
| 审核后清理上传记录失败 | 仅记录 Warning 日志，不阻塞审核主流程 |
| 标记上传记录为已退回失败 | 仅记录 Warning 日志，不阻塞主流程 |

## 配置

| 配置项 | 说明 |
|--------|------|
| StudentService:Url | HTTP 地址（默认 localhost:5005） |

## 文档索引

- [详细规格](./02-SPEC.md)
- [设计说明](./03-DESIGN.md)
