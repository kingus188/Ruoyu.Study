# 总览文档索引

本目录收拢 User Portal 的服务级总览文档，每篇只解决一类全局问题。

## 阅读建议

- **第一次接触**：先读 [SystemContext.md](./SystemContext.md) 了解服务定位，再读 [Design.md](./Design.md) 了解架构
- **查接口**：直接看 [Integration.md](./Integration.md) 的集成总表
- **查数据归属**：看 [DataOwnership.md](./DataOwnership.md)
- **查流程**：看 [KeyFlows.md](./KeyFlows.md) 的 ASCII 时序图
- **查需求**：看 [Requirements.md](./Requirements.md) 的摘要，详细需求下钻到 `modules/`
- **查规范**：看 [DotNetCodingPolicy.md](./DotNetCodingPolicy.md)

## 文档列表

| 文档 | 用途 |
|------|------|
| [SystemContext.md](./SystemContext.md) | 服务定位、上下游调用关系、服务边界 |
| [Integration.md](./Integration.md) | 集成矩阵、接口边界、失败语义 |
| [KeyFlows.md](./KeyFlows.md) | 关键跨服务时序与调用链 |
| [DataOwnership.md](./DataOwnership.md) | 数据主责、引用边界、双写禁区 |
| [Requirements.md](./Requirements.md) | 服务级需求摘要（详细需求见 modules/） |
| [Design.md](./Design.md) | 服务级架构概述（详细设计见 modules/） |
| [DotNetCodingPolicy.md](./DotNetCodingPolicy.md) | 代码规范 |
