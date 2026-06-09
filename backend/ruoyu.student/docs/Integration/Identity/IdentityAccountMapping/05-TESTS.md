# IdentityAccountMapping — 测试说明

## 重点测试场景

- 查询账户关联的学生列表
- 查询学生关联的账户列表
- 绑定新账户到学生
- 解绑账户（非最后一个）
- 解绑最后一个账户被拒绝
- 设置默认学生
- 无效 GUID 格式返回 InvalidArgument
- 映射不存在时返回失败

## 建议测试层级

- 单元测试：验证 StudentUserMappingDomainService 的映射逻辑
- 集成测试：验证 gRPC 入参到领域服务的映射
- 回归测试：验证登录后学生上下文解析流程

## 关键断言

- 关联学生列表与映射表一致
- `is_default` 标记正确
- 解绑最后一个账户返回失败
- 无效 GUID 格式被拒绝
