# AdminPortalOpenSubjectConfig — 设计说明

## 交互双方

- 调用方：`admin_portal`（StudentsController 的 open-subjects 相关方法）
- 被调用方：`ruoyu.student`（StudentManagementGrpcService）
- 协议：gRPC
- 前置依赖：管理员已通过 Identity 认证

## 推荐实现边界

- `admin_portal` 负责管理员认证和权限控制
- `ruoyu.student` 只处理学生域数据，不处理管理员权限

## 数据流

1. 管理员在 admin_portal 登录
2. 管理员设置开放学科：portal 调用 `SetStudentOpenSubjects`
3. student 校验参数、执行 UPSERT

## 错误处理

- 参数校验失败：返回 `InvalidArgument`，包含具体字段错误
- 开放学科日期无效：返回 `InvalidArgument`

## 边界决策

- student 不验证管理员权限
- 清空科目等价于设置空列表，不单独提供 RPC
