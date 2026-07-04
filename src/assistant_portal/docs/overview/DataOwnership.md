# Data Ownership — 数据归属

## Assistant Portal 拥有的数据

| 数据 | 表 | 写入方 | 读取方 |
|------|-----|--------|--------|
| 助教账户 | `assistant_accounts` | Assistant Portal | Assistant Portal + Identity 回调读取 |

## Assistant Portal 不拥有但可读取的数据

| 数据 | 来源服务 | 访问方式 |
|------|---------|---------|
| 用户身份 | Identity | JWT claims |
| 错题 | Mistake 服务 | gRPC 调用 |
| 文档 | DocLibrary | HTTP 调用 |
| 题库 | QuestionBank | HTTP 调用 |
| 学生档案 | Student 服务 | gRPC 调用（如需） |

## 数据写入权限

- **仅 Assistant Portal 可写 `assistant_accounts`**：Identity / Teacher Portal / 其他服务均不可直接写
- **互斥校验**：登记助教前，需调用 Teacher Portal 检查是否教师（反之亦然）

## 数据保留策略

- 助教账户禁用（`is_active = FALSE`）：保留 `user_id`，不删除，便于审计追溯
- 助教账户删除（`DELETE`）：物理删除，关联数据归 Mistake / DocLibrary 等业务方各自管理
