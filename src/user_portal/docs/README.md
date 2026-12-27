# User Portal 文档

[MCP device consent, PostgreSQL migration and lost-token recovery](Integration/Mcp.md)


User Portal 是面向学生用户的 BFF 服务，负责聚合前端访问入口并代理到 Identity、Student、Mistake 等下游服务。

## 入口

| 入口 | 用途 |
|------|------|
| [overview/](./overview/README.md) | 服务级总览 |
| [modules/](./modules/README.md) | 内部业务功能 |
| [Integration/](./Integration/README.md) | 外部系统交互 |
| [database/](./database/README.md) | 数据结构与数据主责 |
| [development/](./development/README.md) | 开发执行支持 |
| [api.md](./api.md) | 补充接口文档 |
| [development/Deployment.md](./development/Deployment.md) | 部署说明 |

- [Scoped agent questions](../../../docs/adr/0047-scoped-agent-questions.md)
