# Assistant Portal 总览

## 服务定位

`assistant_portal` 是 Ruoyu.Study 平台的**助教门户服务**，面向系统对外助教用户提供：

- [助教身份认证](../modules/Auth/Authentication.md)（账号密码/短信登录 + Identity 回调）
- 错题上传与审核（复用 Mistake 服务）
- 文档上传（复用 Doctheca 服务）
- 题库管理（复用 Quaestura 服务）

## 关键约束

- **身份互斥**：一个 Identity 账户不能同时是教师和助教
- **独立 BFF**：与 Teacher Portal 平级，拥有独立的 AppId/AppSecret/CallbackUrl
- **独立数据库**：`ruoyu_assistant`（PostgreSQL，Consul 共享配置），维护 `assistant_accounts` 表
- **复用下游服务**：不重新实现业务能力，通过 HTTP/gRPC 调用现有微服务

## 子文档

| 文档 | 内容 |
|------|------|
| [SystemContext.md](./SystemContext.md) | 系统上下文与上下游关系 |
| [Design.md](./Design.md) | 架构设计与关键决策 |
| [Integration.md](./Integration.md) | 集成矩阵 |
| [DataOwnership.md](./DataOwnership.md) | 数据归属 |
| [KeyFlows.md](./KeyFlows.md) | 关键流程 |
| [Requirements.md](./Requirements.md) | 需求清单 |
