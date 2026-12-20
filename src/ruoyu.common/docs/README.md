# ruoyu.common 文档

ruoyu.common 为所有微服务提供共享的常量定义、OSS 服务和数据库初始化工具。

项目路径：`src/ruoyu.common/backend/Ruoyu.Study.Common/`

## 文档入口

- [常量定义](./constants.md) — 学科、年级、分类、状态、角色等枚举常量
- [认证与授权共享组件](./authentication.md) — RoleConstants、ClaimsPrincipalExtensions、AddRuoyuJwtBearer 扩展
- [Consul 共享接入能力](./consul-shared.md) — 各服务共用的 Consul KV 读取、缓存回退、Discovery 注册边界与约定
- [Serilog + Loki 共享日志接入](./logging-shared.md) — 各服务共用的 Serilog 配置、Loki Sink 注入扩展
- [命名与字段规范](./conventions.md) — 数据库命名规范与通用字段规范
- [共享服务](./shared-services.md) — S3OssService、ThumbnailHelper、PathPrefixValidator、DatabaseInitializer
- [BFF 共享库](./bff-shared/README.md) — MistakeReviewBff.Shared / MistakeUploadBff.Shared / MistakeBff.HttpClients 的端点清单、设计、UT 策略（各 Portal 共用）

- [Agent questions](./bff-shared/AgentQuestions.md)
