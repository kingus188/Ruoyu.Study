# AdminPortalStudentManagement

## 功能名称和一句话概括

AdminPortalStudentManagement — `admin_portal` 通过 `ruoyu.student` 管理学生档案、Identity 账户绑定和开放学科配置。

## 所属功能块

- 功能块：`Integration / Portals`
- 方向：`admin_portal -> student`

## 核心用户故事

1. **管理学生档案**：作为管理员，我需要在后台创建、更新、删除和查询学生档案。
2. **管理账户绑定**：作为管理员，我需要将 Identity 账户与学生进行绑定或解绑。
3. **配置开放学科**：作为管理员，我需要为学生设置开放学科和有效期。

## 关键验收条件摘要

- AC-1：admin_portal 通过 gRPC 调用 student 的学生 CRUD 接口
- AC-2：创建学生时必须提供姓名、年级和至少一个 Identity 账户 ID
- AC-3：账户绑定和解绑操作必须指定 student_id 和 identity_account_id
- AC-4：开放学科设置支持批量操作和日期范围
- AC-5：参数校验失败时返回明确的 `InvalidArgument` 错误

## 范围外

- 不实现管理员登录和权限验证
- 不实现 Identity 账户的创建和管理
- 不实现 portal 页面展示逻辑
- 不实现学生数据的导入导出

## 文档索引

- [02-SPEC.md](./02-SPEC.md)
- [03-DESIGN.md](./03-DESIGN.md)
- [04-TASKS.md](./04-TASKS.md)
- [05-TESTS.md](./05-TESTS.md)
- [06-CONVENTIONS.md](./06-CONVENTIONS.md)
