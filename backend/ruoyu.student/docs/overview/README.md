# overview — 服务级总览文档

本目录存放 `ruoyu.student` 的服务级总览、边界、导航和统一约束文档。

这些文档只负责帮助读者快速建立全局认知和找到下钻入口，不承载模块级实现细节。

## 文档索引

| 文档 | 用途 |
|------|------|
| [SystemContext.md](./SystemContext.md) | 服务定位、上下游关系、参与者 |
| [Requirements.md](./Requirements.md) | 服务范围级需求（精简，详细需求见 modules/） |
| [Design.md](./Design.md) | 服务级架构与设计（精简，详细设计见 modules/） |
| [Integration.md](./Integration.md) | 集成矩阵、接口边界、失败语义摘要 |
| [KeyFlows.md](./KeyFlows.md) | 关键跨服务时序与调用链 |
| [DataOwnership.md](./DataOwnership.md) | 数据主责、引用边界、双写禁区 |
| [DotNetCodingPolicy.md](./DotNetCodingPolicy.md) | .NET 代码规范 |

## 阅读建议

- 第一次理解本服务：先看 [SystemContext.md](./SystemContext.md)
- 要看服务范围和需求：看 [Requirements.md](./Requirements.md)
- 要看架构和分层：看 [Design.md](./Design.md)
- 要看上下游协议：看 [Integration.md](./Integration.md)
- 要看完整业务链：看 [KeyFlows.md](./KeyFlows.md)
- 要判断字段和数据归属：看 [DataOwnership.md](./DataOwnership.md)
- 要查代码规范：看 [DotNetCodingPolicy.md](./DotNetCodingPolicy.md)

## 与其他目录的关系

- 功能点实现细节 → [../modules/](../modules/README.md)
- 外部系统交互 → [../Integration/](../Integration/README.md)
- 数据库事实源 → [../database/](../database/README.md)
- 开发执行支持 → [../development/](../development/README.md)
