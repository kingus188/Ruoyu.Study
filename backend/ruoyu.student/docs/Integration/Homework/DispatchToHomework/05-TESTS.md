# DispatchToHomework — 测试说明

## 重点测试场景

- 单分组成功分发到 homework
- homework 服务不可用时健康检查返回 false
- `comments` 为空时仍可正常分发
- gRPC 超时或服务不可达时，异常被捕获并返回 false
- homework 返回 success=false 时记录 warning

## 建议测试层级

- 单元测试：Mock `IUploadDispatcher`，验证调度逻辑
- 集成测试：验证 gRPC 请求字段映射正确
- 契约测试：校验 student 与 homework proto 一致

## 关键断言

- 请求字段完整
- `imagePaths` 顺序不乱
- 失败时不抛异常
- 成功响应可读出 `homework_id`
