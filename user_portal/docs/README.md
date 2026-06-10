# User Portal 文档

## 阅读建议

- **第一次接触**：从 [overview/](./overview/README.md) 开始，了解服务定位和架构
- **查功能**：从 [modules/](./modules/README.md) 找到对应功能点的 6 件套
- **查集成**：从 [Integration/](./Integration/README.md) 找外部系统交互
- **搭环境/调试**：看 [development/](./development/README.md)
- **查数据**：本服务不拥有数据库，见 [database/](./database/README.md)
- **复核遗留问题**：看 [AgentReviewNotes.md](./AgentReviewNotes.md)

## 目录结构

| 目录/文件 | 用途 |
|-----------|------|
| [overview/](./overview/README.md) | 服务级总览文档（系统上下文、集成、流程、需求、设计、规范） |
| [modules/](./modules/README.md) | 内部业务能力（8 个功能点 × 6 件套） |
| [Integration/](./Integration/README.md) | 外部系统交互索引 |
| [database/](./database/README.md) | 数据库唯一事实源（本服务无数据库） |
| [development/](./development/README.md) | 本地搭建、启动调试、验证冒烟 |
| [AgentReviewNotes.md](./AgentReviewNotes.md) | 审阅记录与遗留问题 |

## 旧文档

| 文档 | 说明 |
|------|------|
| [api.md](./api.md) | 旧版 REST API 文档（已被 modules/ 下的功能文档替代） |
| [deployment.md](./deployment.md) | 生产部署说明（仍有效） |
