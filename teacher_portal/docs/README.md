# Teacher Portal 文档地图

> 本目录是 Teacher Portal 项目的唯一文档入口。

## 顶层总览

| 文档 | 用途 |
|------|------|
| [SystemContext.md](./SystemContext.md) | 服务定位、上下游调用关系、共享库依赖 |
| [Integration.md](./Integration.md) | 集成矩阵（18 个接口）、失败语义总结 |
| [KeyFlows.md](./KeyFlows.md) | 关键业务流程时序图（SMS 登录、确认审核、驳回审核） |
| [DataOwnership.md](./DataOwnership.md) | 数据主责、引用边界、双写禁区 |
| [Requirements.md](./Requirements.md) | 服务级需求摘要（指向 modules/ 详细文档） |
| [Design.md](./Design.md) | 服务级架构、技术栈、项目分层 |
| [DotNetCodingPolicy.md](./DotNetCodingPolicy.md) | .NET 编码规范 |

## 统一事实源

| 目录 | 用途 |
|------|------|
| [database/](./database/README.md) | 数据库唯一事实源：表结构、索引、约束、迁移历史 |
| [AgentReviewNotes.md](./AgentReviewNotes.md) | Agent 审阅记录与待人工确认事项 |

## 开发执行支持

| 目录 | 用途 |
|------|------|
| [development/](./development/README.md) | 本地搭建、启动调试、验证服务 |

## 内部业务能力

| 域 | 说明 | 功能点数 | 入口 |
|----|------|----------|------|
| Auth | 认证与身份 | 5 | [modules/Auth/](./modules/Auth/) |
| Admin | 管理员操作 | 3 | [modules/Admin/](./modules/Admin/) |
| MistakeReview | 错题审核 | 7 | [modules/MistakeReview/](./modules/MistakeReview/) |
| Student | 学生管理 | 1 | [modules/Student/](./modules/Student/) |
| Image | 图片服务 | 1 | [modules/Image/](./modules/Image/) |
| EnumOptions | 枚举选项 | 1 | [modules/EnumOptions/](./modules/EnumOptions/) |

详细功能域索引见 [modules/README.md](./modules/README.md)。

## 外部系统交互

| 目录 | 说明 |
|------|------|
| [Integration/](./Integration/README.md) | 外部系统交互索引 |

## 阅读建议

1. **第一次接触项目**：先读 [SystemContext.md](./SystemContext.md) 了解服务定位和上下游关系
2. **理解数据库**：读 [database/README.md](./database/README.md) 了解表结构和实体关系
3. **理解业务流程**：读 [KeyFlows.md](./KeyFlows.md) 了解关键流程时序
4. **开发某个功能**：从 [modules/README.md](./modules/README.md) 找到对应功能点的 6 件套文档
5. **排查集成问题**：读 [Integration.md](./Integration.md) 查看接口边界，或查看 [Integration/](./Integration/) 下各系统的详细集成文档
6. **本地搭建与调试**：读 [development/README.md](./development/README.md)
7. **复核遗留问题**：读 [AgentReviewNotes.md](./AgentReviewNotes.md) 查看待人工确认事项

## 旧文档

以下文档为旧版，内容已整合到新文档结构中，保留供参考：

- [api.md](./api.md) — REST API 文档（已由 modules/ 各功能点的 03-DESIGN.md 替代）
- [database.md](./database.md) — 数据库文档（已由 database/ 目录替代）
- [deployment.md](./deployment.md) — 部署文档（仍可参考）
