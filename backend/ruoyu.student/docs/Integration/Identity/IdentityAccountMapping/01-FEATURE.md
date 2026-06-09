# IdentityAccountMapping

## 功能名称和一句话概括

IdentityAccountMapping — `ruoyu.student` 通过 `identity_account_id` 建立 Identity 账户与学生的映射关系，提供账户维度的学生查询、绑定、解绑和默认学生设置能力。

## 所属功能块

- 功能块：`Integration / Identity`
- 方向：`逻辑依赖（student 不主动调用 Identity API）`

## 核心用户故事

1. **登录后解析学生上下文**：作为 portal，用户登录后我需要通过 Identity 账户 ID 查询关联的学生列表，以确定用户可操作的学生上下文。
2. **绑定账户到学生**：作为管理员，我需要将 Identity 账户绑定到特定学生，建立账户与学生的操作关系。
3. **解绑账户**：作为管理员，我需要解除 Identity 账户与学生的绑定，但必须保证学生至少保留一个关联账户。
4. **设置默认学生**：作为 portal，我需要为多学生账户设置默认学生，简化用户操作。

## 关键验收条件摘要

- AC-1：通过 `GetStudentsByIdentityAccountId` 可查询账户关联的所有学生
- AC-2：通过 `GetIdentityAccountsByStudentId` 可查询学生关联的所有账户
- AC-3：通过 `LinkIdentityAccountToStudent` 可绑定新账户到学生
- AC-4：通过 `UnlinkIdentityAccountFromStudent` 可解绑账户，但最后一个账户不可解绑
- AC-5：通过 `SetDefaultStudent` 可设置默认学生
- AC-6：所有 identity_account_id 参数必须为合法 GUID 格式，否则返回 `InvalidArgument`
- AC-7：student 不验证 Identity 账户是否真实存在

## 范围外

- 不实现用户登录和认证
- 不实现 Identity 账户的创建和管理
- 不实现 Identity 服务的 gRPC 调用
- 不实现用户名、密码等认证数据的存储

## 文档索引

- [02-SPEC.md](./02-SPEC.md)
- [03-DESIGN.md](./03-DESIGN.md)
- [04-TASKS.md](./04-TASKS.md)
- [05-TESTS.md](./05-TESTS.md)
- [06-CONVENTIONS.md](./06-CONVENTIONS.md)
