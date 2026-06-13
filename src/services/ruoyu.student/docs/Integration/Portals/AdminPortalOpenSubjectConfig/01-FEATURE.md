# AdminPortalOpenSubjectConfig

## 功能名称和一句话概括

AdminPortalOpenSubjectConfig — `admin_portal` 通过 `ruoyu.student` 为学生配置开放学科和有效期。

## 所属功能块

- 功能块：`Integration / Portals`
- 方向：`admin_portal -> student`

## 核心用户故事

1. **配置开放学科**：作为管理员，我需要为学生设置开放学科和有效期。

## 关键验收条件摘要

- AC-1：admin_portal 通过 gRPC 调用 student 的 `SetStudentOpenSubjects`
- AC-2：开放学科设置支持批量操作和日期范围
- AC-3：开放学科日期校验：结束日期不能早于开始日期
- AC-4：参数校验失败时返回明确的 `InvalidArgument` 错误

## 范围外

- 不实现管理员登录和权限验证
- 不实现 portal 页面展示逻辑
- 不处理学生档案 CRUD（由 AdminPortalStudentCrud 负责）
- 不处理账户绑定/解绑（由 AdminPortalAccountBinding 负责）

## 文档索引

- [02-SPEC.md](./02-SPEC.md)
- [03-DESIGN.md](./03-DESIGN.md)
- [04-TASKS.md](./04-TASKS.md)
- [05-TESTS.md](./05-TESTS.md)
- [06-CONVENTIONS.md](./06-CONVENTIONS.md)
