# development — 开发执行支持

本目录存放跨模块的开发执行信息：本地启动、运行调试、验证方法等。

这些信息不归入单个 feature 的 6 件套（因为跨多个功能点），也不归入顶层总览（因为不是架构或需求摘要）。

## 主题文件

| 文件 | 用途 |
|------|------|
| [LocalSetup.md](./LocalSetup.md) | 本地环境搭建、配置、数据库准备 |
| [RunAndDebug.md](./RunAndDebug.md) | 启动服务、调试方式、常见问题 |
| [Verification.md](./Verification.md) | 验证服务是否正常运行、测试命令 |

## 与其他目录的关系

- 服务架构 → [Design.md](../overview/Design.md)
- 数据库结构 → [database/](../database/README.md)
- 功能点实现细节 → [modules/](../modules/README.md)
- 外部集成 → [Integration/](../Integration/README.md)
