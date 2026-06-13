# AdminPortalAccountBinding — 测试说明

## 重点测试场景

- 绑定和解绑 Identity 账户
- 解绑最后一个账户被拒绝
- 重复绑定幂等返回成功
- 参数校验（非法 GUID 格式）

## 建议测试层级

- 单元测试：验证 DomainService 的业务逻辑
- 集成测试：验证 gRPC 入参到领域服务的映射

## 关键断言

- 解绑最后一个账户返回失败
- 参数校验返回 InvalidArgument
