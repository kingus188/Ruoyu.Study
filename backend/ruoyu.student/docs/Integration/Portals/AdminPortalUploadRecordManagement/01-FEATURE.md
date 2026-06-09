# AdminPortalUploadRecordManagement

## 功能名称和一句话概括

AdminPortalUploadRecordManagement — `admin_portal` 通过 `ruoyu.student` 管理上传记录、触发 VL 分析、执行 OSS 对象维护操作。

## 所属功能块

- 功能块：`Integration / Portals`
- 方向：`admin_portal -> student`

## 核心用户故事

1. **管理上传记录**：作为管理员，我需要查看所有学生的上传记录，并能删除或重置状态。
2. **手动触发 VL 分析**：作为管理员，我需要对特定上传记录手动触发 VL 图片分析（调试用途）。
3. **维护 OSS 对象**：作为管理员，我需要查看、删除和移动 OSS 中的对象，清理僵尸文件。

## 关键验收条件摘要

- AC-1：admin_portal 通过 gRPC 调用 student 的上传记录管理接口
- AC-2：管理员可查看所有学生的上传记录（不限定 student_id）
- AC-3：手动 VL 分析仅返回分析结果，不自动提交错题
- AC-4：OSS 操作需遵守 bucket 限制（不能删除 uploads bucket 对象）
- AC-5：参数校验失败时返回明确的错误信息

## 范围外

- 不实现管理员登录和权限验证
- 不实现 VL 分析算法本身
- 不实现 OSS 基础设施管理
- 不实现批量操作

## 文档索引

- [02-SPEC.md](./02-SPEC.md)
- [03-DESIGN.md](./03-DESIGN.md)
- [04-TASKS.md](./04-TASKS.md)
- [05-TESTS.md](./05-TESTS.md)
- [06-CONVENTIONS.md](./06-CONVENTIONS.md)
