# AdminPortalManualAnalyze

## 功能名称和一句话概括

AdminPortalManualAnalyze — `admin_portal` 通过 `ruoyu.student` 对特定上传记录手动触发 VL 图片分析（调试用途）。

## 所属功能块

- 功能块：`Integration / Portals`
- 方向：`admin_portal -> student`

## 核心用户故事

1. **手动触发 VL 分析**：作为管理员，我需要对特定上传记录手动触发 VL 图片分析（调试用途）。

## 关键验收条件摘要

- AC-1：手动 VL 分析仅返回分析结果，不自动提交错题
- AC-2：参数校验失败时返回明确的错误信息

## 范围外

- 不实现管理员登录和权限验证
- 不实现 VL 分析算法本身
- 不实现上传记录 CRUD（由 AdminPortalUploadRecordCrud 负责）
- 不实现 OSS 对象维护（由 AdminPortalOssMaintenance 负责）

## 文档索引

- [02-SPEC.md](./02-SPEC.md)
- [03-DESIGN.md](./03-DESIGN.md)
- [04-TASKS.md](./04-TASKS.md)
- [05-TESTS.md](./05-TESTS.md)
- [06-CONVENTIONS.md](./06-CONVENTIONS.md)
