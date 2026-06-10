# development — 开发执行支持

本目录存放跨模块的开发执行信息：本地启动、运行调试、验证方法等。

## 何时来这里 vs 去模块文档

- **来这里**：搭建环境、启动服务、调试问题、运行测试、验证部署
- **去 modules/**：了解某个功能的需求、设计、接口、验收标准
- **去 Integration/**：了解与外部系统的交互协议和调用方式
- **去 database/**：查表结构、索引、约束

## 主题文件

| 文件 | 用途 | 何时查阅 |
|------|------|----------|
| [LocalSetup.md](./LocalSetup.md) | 本地环境搭建、配置、数据库准备 | 第一次搭建开发环境时 |
| [RunAndDebug.md](./RunAndDebug.md) | 启动服务、调试方式、常见问题 | 启动或调试服务时 |
| [Verification.md](./Verification.md) | 验证服务是否正常运行、测试命令 | 验证功能或运行测试时 |

## 与其他目录的关系

- 服务架构 → [overview/Design.md](../overview/Design.md)
- 数据库结构 → [database/](../database/README.md)
- 功能点实现细节 → [modules/](../modules/README.md)
- 外部集成 → [Integration/](../Integration/README.md)
