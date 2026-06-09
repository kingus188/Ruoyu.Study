# IdentityAccountMapping — 设计说明

## 目录位置

```text
backend/ruoyu.student/docs/Integration/Identity/IdentityAccountMapping/
├── 01-FEATURE.md
├── 02-SPEC.md
├── 03-DESIGN.md
├── 04-TASKS.md
├── 05-TESTS.md
└── 06-CONVENTIONS.md
```

## 交互双方

- 本方：`ruoyu.student`
- 对方：`QuantumZhou.Identity`
- 关系类型：逻辑依赖（非 API 调用）
- 数据载体：`identity_account_id`（GUID 字符串）

## 推荐实现边界

- `StudentUserMappingDomainService` 负责映射关系的业务逻辑
- `StudentManagementGrpcServiceImpl` 负责暴露 gRPC 接口
- student 不调用 Identity 的任何 API
- Identity 账户的真实性由上游 portal 保证

## 数据流

1. **查询学生列表**：portal 携带 account_id -> `GetStudentsByIdentityAccountId` -> 查询 `student_user_mapping` -> 返回 `StudentListResponse`
2. **查询账户列表**：portal 携带 student_id -> `GetIdentityAccountsByStudentId` -> 查询 `student_user_mapping` -> 返回 `AccountListResponse`
3. **绑定账户**：portal 携带 student_id + account_id -> `LinkIdentityAccountToStudent` -> 创建映射记录 -> 返回结果
4. **解绑账户**：portal 携带 student_id + account_id -> `UnlinkIdentityAccountFromStudent` -> 检查剩余映射数 -> 删除映射或拒绝 -> 返回结果
5. **设置默认学生**：portal 携带 student_id + account_id -> `SetDefaultStudent` -> 更新默认标记 -> 返回结果

## 错误处理

- 无效 GUID 格式：返回 `InvalidArgument`
- 映射不存在：返回 `success = false`
- 解绑最后一个账户：返回 `success = false`，附带错误信息
- student_id 不存在：返回 `success = false`

## 边界决策

- student 不调用 Identity 的 gRPC 服务
- student 不持有用户名、密码等认证数据
- 账户真实性由上游保证，student 只做格式校验
- 映射关系是 student 的核心数据，归 student 主责
- 详见 [DataOwnership.md](../../DataOwnership.md) 的 IdentityAccountId 引用规则
