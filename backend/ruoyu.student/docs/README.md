# ruoyu.student docs

## 文档地图

本目录是 `ruoyu.student` 服务的唯一文档入口。

### 顶层总览文档

| 文档 | 用途 |
|------|------|
| [SystemContext.md](./SystemContext.md) | 服务定位、上下游关系、参与者 |
| [Requirements.md](./Requirements.md) | 服务范围级需求（精简，详细需求见 modules/） |
| [Design.md](./Design.md) | 服务级架构与设计（精简，详细设计见 modules/） |
| [Integration.md](./Integration.md) | 集成矩阵、接口边界、失败语义摘要 |
| [KeyFlows.md](./KeyFlows.md) | 关键跨服务时序与调用链 |
| [DataOwnership.md](./DataOwnership.md) | 数据主责、引用边界、双写禁区 |
| [DotNetCodingPolicy.md](./DotNetCodingPolicy.md) | .NET 代码规范 |

### 统一事实源

| 目录 | 用途 |
|------|------|
| [database/](./database/README.md) | 数据库表结构、索引、约束、实体关系的唯一事实源 |

### 开发执行支持

| 目录 | 用途 |
|------|------|
| [development/](./development/README.md) | 本地搭建、启动调试、验证方法等跨模块执行信息 |

### 内部业务能力

| 目录 | 说明 |
|------|------|
| [modules/](./modules/README.md) | 内部业务能力文档总入口 |

### 外部系统交互

| 目录 | 说明 |
|------|------|
| [Integration/](./Integration/README.md) | 所有外部系统交互文档入口 |

### 审阅记录

| 文档 | 用途 |
|------|------|
| [AgentReviewNotes.md](./AgentReviewNotes.md) | 文档整理过程中的审阅记录与待确认事项 |

## 阅读建议

- 第一次理解本服务：先看 [SystemContext.md](./SystemContext.md)
- 要看服务范围和需求：看 [Requirements.md](./Requirements.md)
- 要看架构和分层：看 [Design.md](./Design.md)
- 要看上下游协议：再看 [Integration.md](./Integration.md)
- 要看完整业务链：看 [KeyFlows.md](./KeyFlows.md)
- 要判断字段和数据归属：看 [DataOwnership.md](./DataOwnership.md)
- 要查数据库表结构：看 [database/](./database/README.md)
- 要搭建本地环境或调试：看 [development/](./development/README.md)
- 要下钻具体实现：进入 [modules/](./modules/) 或 [Integration/](./Integration/README.md)
- 要查看文档整理遗留问题：看 [AgentReviewNotes.md](./AgentReviewNotes.md)
