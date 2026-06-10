# 总览文档索引

本目录收拢了原先散落在 `docs/` 根目录的服务级总览文档。

## 文档清单

| 文档 | 用途 |
|------|------|
| [SystemContext.md](./SystemContext.md) | 服务定位、上下游调用关系、共享库依赖 |
| [Integration.md](./Integration.md) | 集成矩阵（18 个接口）、失败语义总结 |
| [KeyFlows.md](./KeyFlows.md) | 关键业务流程时序图（SMS 登录、确认审核、驳回审核） |
| [DataOwnership.md](./DataOwnership.md) | 数据主责、引用边界、双写禁区 |
| [Requirements.md](./Requirements.md) | 服务级需求摘要（指向 modules/ 详细文档） |
| [Design.md](./Design.md) | 服务级架构、技术栈、项目分层 |
| [DotNetCodingPolicy.md](./DotNetCodingPolicy.md) | .NET 编码规范 |

## 阅读建议

1. **第一次接触项目**：先读 [SystemContext.md](./SystemContext.md) 了解服务定位和上下游关系
2. **理解业务流程**：读 [KeyFlows.md](./KeyFlows.md) 了解关键流程时序
3. **理解集成边界**：读 [Integration.md](./Integration.md) 查看接口边界和失败语义
4. **理解数据归属**：读 [DataOwnership.md](./DataOwnership.md) 了解数据主责
5. **了解需求范围**：读 [Requirements.md](./Requirements.md) 获取需求摘要
6. **了解技术架构**：读 [Design.md](./Design.md) 了解分层和技术栈
