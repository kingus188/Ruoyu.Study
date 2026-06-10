# AdminPortalStudentCrud — 设计说明

## 交互双方

- 调用方：`admin_portal`（StudentsController）
- 被调用方：`ruoyu.student`（StudentManagementGrpcService）
- 协议：gRPC
- 前置依赖：管理员已通过 Identity 认证

## 推荐实现边界

- `admin_portal` 负责管理员认证和权限控制
- `ruoyu.student` 只处理学生域数据，不处理管理员权限

## 数据流

1. 管理员在 admin_portal 登录
2. 管理员创建学生：portal 调用 `CreateStudent`
3. student 校验参数、创建档案和账户映射
4. 管理员查询学生列表：portal 调用 `ListStudents`
5. 管理员更新学生：portal 调用 `UpdateStudent`
6. 管理员删除学生：portal 调用 `DeleteStudent`

## 错误处理

- 参数校验失败：返回 `InvalidArgument`，包含具体字段错误
- 学生不存在：返回 `NotFound` 或 `success = false`

## 边界决策

- student 不验证管理员权限
- student 不持有 Identity 账户的完整信息
- 管理员页面展示用户名等需由 portal 从 Identity 获取
- 删除学生不级联删除 Identity 账户
