# AdminPortalAccountBinding — 设计说明

## 交互双方

- 调用方：`admin_portal`（IdentityAccountsController）
- 被调用方：`ruoyu.student`（StudentManagementGrpcService）
- 协议：gRPC
- 前置依赖：管理员已通过 Identity 认证

## 推荐实现边界

- `admin_portal` 负责管理员认证和权限控制
- `admin_portal` 可能需要调用 Identity 获取账户信息用于展示
- `ruoyu.student` 只处理学生域数据，不处理管理员权限

## 数据流

1. 管理员在 admin_portal 登录
2. 管理员绑定账户：portal 调用 `LinkIdentityAccountToStudent`
3. student 校验参数、创建映射记录
4. 管理员解绑账户：portal 调用 `UnlinkIdentityAccountFromStudent`
5. student 校验是否为最后一个关联，若是则拒绝

## 错误处理

- 参数校验失败：返回 `InvalidArgument`，包含具体字段错误
- 学生不存在：返回 `NotFound` 或 `success = false`
- 解绑最后一个账户：返回 `success = false`，附带错误信息

## 边界决策

- student 不验证管理员权限
- student 不验证 Identity 账户是否真实存在
- 绑定/解绑是正反操作，放在同一 feature 中
