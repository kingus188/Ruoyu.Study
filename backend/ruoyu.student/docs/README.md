# ruoyu.student docs

## 文档地图

本目录是 `ruoyu.student` 服务的唯一文档入口。

### 顶层总览文档

| 文档 | 用途 |
|------|------|
| [SystemContext.md](./SystemContext.md) | 服务定位、上下游关系、参与者 |
| [Integration.md](./Integration.md) | 集成矩阵、接口边界、失败语义摘要 |
| [KeyFlows.md](./KeyFlows.md) | 关键跨服务时序与调用链 |
| [DataOwnership.md](./DataOwnership.md) | 数据主责、引用边界、双写禁区 |
| [DotNetCodingPolicy.md](./DotNetCodingPolicy.md) | .NET 代码规范 |

### 统一事实源

| 目录 | 用途 |
|------|------|
| [database/](./database/README.md) | 数据库表结构、索引、约束、实体关系的唯一事实源 |

### 内部业务能力

| 目录 | 说明 |
|------|------|
| [modules/](./modules/README.md) | 内部业务能力文档总入口 |

### 外部系统交互

| 目录 | 说明 |
|------|------|
| [Integration/](./Integration/README.md) | 所有外部系统交互文档入口 |

### 历史文档（过渡期保留）

| 文档 | 说明 |
|------|------|
| [Requirements.md](./Requirements.md) | 服务范围级需求（已精简，详细需求见 modules/） |
| [Design.md](./Design.md) | 服务级架构与设计（已精简，详细设计见 modules/） |
| [database.md](./database.md) | 旧版数据库文档（已由 database/ 目录替代） |

## 阅读建议

- 第一次理解本服务：先看 [SystemContext.md](./SystemContext.md)
- 要看上下游协议：再看 [Integration.md](./Integration.md)
- 要看完整业务链：看 [KeyFlows.md](./KeyFlows.md)
- 要判断字段和数据归属：看 [DataOwnership.md](./DataOwnership.md)
- 要查数据库表结构：看 [database/](./database/README.md)
- 要下钻具体实现：进入 [modules/](./modules/) 或 [Integration/](./Integration/README.md)
