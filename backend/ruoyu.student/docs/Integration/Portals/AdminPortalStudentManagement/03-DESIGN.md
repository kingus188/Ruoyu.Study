# AdminPortalStudentManagement — 设计说明

## 目录位置

```text
backend/ruoyu.student/docs/Integration/Portals/AdminPortalStudentManagement/
├── 01-FEATURE.md
├── 02-SPEC.md
├── 03-DESIGN.md
├── 04-TASKS.md
├── 05-TESTS.md
└── 06-CONVENTIONS.md
```

## 交互双方

- 调用方：`admin_portal`
- 被调用方：`ruoyu.student`
- 协议：gRPC（StudentManagementGrpcService）
- 前置依赖：管理员已通过 Identity 认证

## 推荐实现边界

- `admin_portal` 负责管理员认证和权限控制
- `admin_portal` 可能需要调用 Identity 获取账户信息用于展示
- `ruoyu.student` 只处理学生域数据，不处理管理员权限

## 数据流

1. 管理员在 admin_portal 登录
2. 管理员创建学生：portal 调用 `CreateStudent`
3. student 校验参数、创建档案和账户映射
4. 管理员绑定/解绑账户：portal 调用 `LinkIdentityAccountToStudent` / `UnlinkIdentityAccountFromStudent`
5. 管理员设置开放学科：portal 调用 `SetStudentOpenSubjects`
6. 管理员查询学生列表：portal 调用 `ListStudents`

## 错误处理

- 参数校验失败：返回 `InvalidArgument`，包含具体字段错误
- 学生不存在：返回 `NotFound` 或 `success = false`
- 解绑最后一个账户：返回 `success = false`，附带错误信息
- 开放学科日期无效：返回 `InvalidArgument`

## 边界决策

- student 不验证管理员权限
- student 不持有 Identity 账户的完整信息
- 管理员页面展示用户名等需由 portal 从 Identity 获取
- 删除学生不级联删除 Identity 账户
