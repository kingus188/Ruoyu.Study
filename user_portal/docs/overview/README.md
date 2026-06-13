# 总览文档索引

本目录收拢 User Portal 的服务级总览文档，每篇只解决一类全局问题。

**本目录只负责全局认知、边界和导航，不替代 `modules/`、`Integration/`、`database/`、`development/` 的细节文档。** 读完本目录后，根据任务目标进入对应专题目录：

- 开发/调试/验证 → [../development/](../development/README.md)
- 某个功能的实现/需求/测试 → [../modules/](../modules/README.md)
- 外部系统交互 → [../Integration/](../Integration/README.md)
- 数据归属 → [../database/](../database/README.md)

## 阅读建议

- **第一次接触**：先读 [SystemContext.md](./SystemContext.md) 了解服务定位，再读 [Design.md](./Design.md) 了解架构
- **查接口**：直接看 [Integration.md](./Integration.md) 的集成总表
- **查数据归属**：看 [DataOwnership.md](./DataOwnership.md)
- **查流程**：看 [KeyFlows.md](./KeyFlows.md) 的 ASCII 时序图
- **查需求**：看 [Requirements.md](./Requirements.md) 的摘要，详细需求下钻到 `../modules/`
- **查规范**：看 [共享 .NET 编码规范](../../../.agent/rules/dotnet-coding-policy.md)

## 文档列表

| 文档 | 用途 | 读完后的下钻目标 |
|------|------|-----------------|
| [SystemContext.md](./SystemContext.md) | 服务定位、上下游调用关系、服务边界 | [Integration.md](./Integration.md) 查接口细节 |
| [Integration.md](./Integration.md) | 集成矩阵、接口边界、失败语义 | [../modules/](../modules/README.md) 各功能 03-DESIGN.md |
| [KeyFlows.md](./KeyFlows.md) | 关键跨服务时序与调用链 | [../modules/](../modules/README.md) 各功能 03-DESIGN.md |
| [DataOwnership.md](./DataOwnership.md) | 数据主责、引用边界、双写禁区 | [../database/](../database/README.md) |
| [Requirements.md](./Requirements.md) | 服务级需求摘要 | [../modules/](../modules/README.md) 各功能 01-FEATURE.md / 02-SPEC.md |
| [Design.md](./Design.md) | 服务级架构概述 | [../modules/](../modules/README.md) 各功能 03-DESIGN.md |
| [共享 .NET 编码规范](../../../.agent/rules/dotnet-coding-policy.md) | 仓库级共享 .NET 编码规范 | — |
