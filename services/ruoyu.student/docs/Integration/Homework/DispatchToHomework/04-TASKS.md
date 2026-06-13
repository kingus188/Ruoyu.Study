# DispatchToHomework — 任务拆解

## 开发任务

- [ ] 确认 `IUploadDispatcher.DispatchToHomeworkAsync` 的调用入口
- [ ] 确认 `GrpcUploadDispatcher` 是否按分组逐个分发
- [ ] 核对请求字段与 homework proto 的一致性
- [ ] 核对健康检查逻辑是否在分发前执行
- [ ] 核对调用失败后是否只记录日志不影响其他流程

## 文档任务

- [ ] 在顶层 `Integration.md` 中保留该功能点入口
- [ ] 在 `KeyFlows.md` 中维持与本功能点一致的时序描述

## 验证任务

- [ ] 验证单分组成功分发到 homework
- [ ] 验证 homework 服务不可用时跳过分发
- [ ] 验证 gRPC 异常时返回 false 不抛出
