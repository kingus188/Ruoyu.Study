# overview — 服务级总览文档

本目录存放 `ruoyu.student` 的服务级总览、边界、导航和统一约束文档。

## 本目录职责

- 帮助读者快速建立全局认知
- 提供下钻入口（指向 modules/、Integration/、database/、development/）
- 定义服务边界、数据归属、集成语义等跨模块约束

## 本目录不负责

- 模块级实现细节（→ [modules/](../modules/README.md)）
- 外部系统交互细节（→ [Integration/](../Integration/README.md)）
- 数据库完整定义（→ [database/](../database/README.md)）
- 开发执行步骤（→ [development/](../development/README.md)）

## 文档索引

| 文档 | 用途 | 何时查阅 |
|------|------|----------|
| [SystemContext.md](./SystemContext.md) | 服务定位、上下游关系、参与者 | 第一次了解本服务时 |
| [Requirements.md](./Requirements.md) | 服务范围级需求摘要 | 要了解本服务做什么时 |
| [Design.md](./Design.md) | 服务级架构与分层 | 要了解技术栈和项目结构时 |
| [Integration.md](./Integration.md) | 集成矩阵、接口边界、失败语义 | 要了解上下游协议时 |
| [KeyFlows.md](./KeyFlows.md) | 关键跨服务时序与调用链 | 要追踪完整业务链时 |
| [DataOwnership.md](./DataOwnership.md) | 数据主责、引用边界、双写禁区 | 要判断数据归属时 |
| [共享 .NET 编码规范](../../../../.agent/rules/dotnet-coding-policy.md) | 仓库级共享 .NET 编码规范 | 编码时 |

## 阅读建议

1. 先看 [SystemContext.md](./SystemContext.md) 建立全局认知
2. 再按需查看 Requirements / Design / Integration / KeyFlows / DataOwnership
3. 需要实现细节时，按文档中的链接下钻到 modules/ 或 Integration/
