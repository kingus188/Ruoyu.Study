# AdminPortalUploadRecordCrud

## 功能名称和一句话概括

AdminPortalUploadRecordCrud — `admin_portal` 通过 `ruoyu.student` 查看所有学生的上传记录，并执行删除或重置状态操作。

## 所属功能块

- 功能块：`Integration / Portals`
- 方向：`admin_portal -> student`

## 核心用户故事

1. **管理上传记录**：作为管理员，我需要查看所有学生的上传记录，并能删除或重置状态。

## 关键验收条件摘要

- AC-1：admin_portal 通过 gRPC 调用 student 的上传记录管理接口
- AC-2：管理员可查看所有学生的上传记录（不限定 student_id）
- AC-3：参数校验失败时返回明确的错误信息

## 范围外

- 不实现管理员登录和权限验证
- 不实现 VL 分析触发（由 AdminPortalManualAnalyze 负责）
- 不实现 OSS 对象维护（由 AdminPortalOssMaintenance 负责）

## 文档索引

- [02-SPEC.md](./02-SPEC.md)
- [03-DESIGN.md](./03-DESIGN.md)
- [04-TASKS.md](./04-TASKS.md)
- [05-TESTS.md](./05-TESTS.md)
- [06-CONVENTIONS.md](./06-CONVENTIONS.md)
