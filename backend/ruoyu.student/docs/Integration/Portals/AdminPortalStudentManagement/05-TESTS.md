# AdminPortalStudentManagement — 测试说明

## 重点测试场景

- 创建学生成功返回完整 StudentDto
- 创建学生参数校验（name 为空、grade 未指定、account_ids 为空）
- 更新学生信息
- 删除不存在的学生返回失败
- 绑定和解绑 Identity 账户
- 解绑最后一个账户被拒绝
- 设置开放学科及日期校验
- 分页查询和筛选

## 建议测试层级

- 单元测试：验证 DomainService 的业务逻辑
- 集成测试：验证 gRPC 入参到领域服务的映射
- 回归测试：验证管理员操作不影响其他学生数据

## 关键断言

- 参数校验返回 InvalidArgument
- 创建返回完整 StudentDto
- 解绑最后一个账户返回失败
- 开放学科日期校验正确
