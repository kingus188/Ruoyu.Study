# AdminPortalAccountBinding

## 功能名称和一句话概括

AdminPortalAccountBinding — `admin_portal` 通过 `ruoyu.student` 管理 Identity 账户与学生的绑定和解绑关系。

## 所属功能块

- 功能块：`Integration / Portals`
- 方向：`admin_portal -> student`

## 核心用户故事

1. **管理账户绑定**：作为管理员，我需要将 Identity 账户与学生进行绑定或解绑。

## 关键验收条件摘要

- AC-1：admin_portal 通过 gRPC 调用 student 的 `LinkIdentityAccountToStudent` 和 `UnlinkIdentityAccountFromStudent`
- AC-2：账户绑定和解绑操作必须指定 student_id 和 identity_account_id
- AC-3：解绑最后一个账户时返回失败，防止产生无归属的孤儿学生记录
- AC-4：参数校验失败时返回明确的 `InvalidArgument` 错误

## 范围外

- 不实现管理员登录和权限验证
- 不实现 Identity 账户的创建和管理
- 不实现 portal 页面展示逻辑
- 不处理学生档案 CRUD（由 AdminPortalStudentCrud 负责）
- 不处理开放学科配置（由 AdminPortalOpenSubjectConfig 负责）

## 文档索引

- [02-SPEC.md](./02-SPEC.md)
- [03-DESIGN.md](./03-DESIGN.md)
- [04-TASKS.md](./04-TASKS.md)
- [05-TESTS.md](./05-TESTS.md)
- [06-CONVENTIONS.md](./06-CONVENTIONS.md)
