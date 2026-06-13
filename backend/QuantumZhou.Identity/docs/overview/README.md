# 总览文档索引

> 本目录收拢了原先散落在 `docs/` 根目录的服务级总览类正式文档。
> 详细实现、验收标准、测试计划等下沉在 `modules/`、`Integration/`、`database/` 等专题目录中。

## 阅读建议

1. **第一次接触**：先读 [SystemContext.md](./SystemContext.md) 了解服务定位和上下游关系
2. **理解架构**：再读 [Design.md](./Design.md) 了解分层和技术栈
3. **看接口边界**：查 [Integration.md](./Integration.md) 了解集成矩阵和失败语义
4. **查数据归属**：查 [DataOwnership.md](./DataOwnership.md) 了解数据主责和双写禁区
5. **理解关键流程**：查 [KeyFlows.md](./KeyFlows.md) 了解核心时序
6. **看需求摘要**：查 [Requirements.md](./Requirements.md) 了解服务级需求（详细需求在 `modules/`）
7. **编码规范**：查 [共享 .NET 编码规范](../../../../.agent/rules/dotnet-coding-policy.md) 了解统一编码约束

## 文档清单

| 分类 | 文档 | 用途 |
|------|------|------|
| 系统上下文 | [SystemContext.md](./SystemContext.md) | 服务定位、上下游调用关系、服务边界 |
| 集成总览 | [Integration.md](./Integration.md) | 集成矩阵、接口边界、失败语义 |
| 关键流程 | [KeyFlows.md](./KeyFlows.md) | 关键跨服务时序与调用链 |
| 数据主责 | [DataOwnership.md](./DataOwnership.md) | 数据主责、引用边界、双写禁区 |
| 需求摘要 | [Requirements.md](./Requirements.md) | 服务级需求（精简，详细需求见 modules/） |
| 设计摘要 | [Design.md](./Design.md) | 服务级架构（精简，详细设计见 modules/） |
| 统一约束 | [共享 .NET 编码规范](../../../../.agent/rules/dotnet-coding-policy.md) | 仓库级共享 .NET 解决方案编码规范 |
