# AdminPortalOssMaintenance

## 功能名称和一句话概括

AdminPortalOssMaintenance — `admin_portal` 通过 `ruoyu.student` 查看、删除和移动 OSS 中的对象，清理僵尸文件。

## 所属功能块

- 功能块：`Integration / Portals`
- 方向：`admin_portal -> student`

## 核心用户故事

1. **维护 OSS 对象**：作为管理员，我需要查看、删除和移动 OSS 中的对象，清理僵尸文件。

## 关键验收条件摘要

- AC-1：admin_portal 通过 gRPC 调用 student 的 OSS 管理接口
- AC-2：OSS 操作需遵守 bucket 限制（不能删除 uploads bucket 对象）
- AC-3：参数校验失败时返回明确的错误信息

## 范围外

- 不实现管理员登录和权限验证
- 不实现 OSS 基础设施管理
- 不实现批量操作
- 不实现上传记录管理（由 AdminPortalUploadRecordCrud 负责）
- 不实现 VL 分析触发（由 AdminPortalManualAnalyze 负责）

## 文档索引

- [02-SPEC.md](./02-SPEC.md)
- [03-DESIGN.md](./03-DESIGN.md)
- [04-TASKS.md](./04-TASKS.md)
- [05-TESTS.md](./05-TESTS.md)
- [06-CONVENTIONS.md](./06-CONVENTIONS.md)
