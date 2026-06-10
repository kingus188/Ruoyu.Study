# AdminPortalOpenSubjectConfig — 测试说明

## 重点测试场景

- 设置开放学科及日期校验
- 科目编号越界返回错误
- 清空科目（传入空列表）

## 建议测试层级

- 单元测试：验证 DomainService 的业务逻辑
- 集成测试：验证 gRPC 入参到领域服务的映射

## 关键断言

- 开放学科日期校验正确
- 科目越界返回 InvalidArgument
