# ruoyu.student docs

## 文档入口

当前 `ruoyu.student` 文档分成两层：

- 顶层总览：描述服务定位、系统关系、数据归属和关键跨服务流程
- 模块文档：按功能点拆分为 `FEATURE / SPEC / DESIGN / TASKS / TESTS / CONVENTIONS`

## 顶层总览文档

| 文档 | 用途 |
|------|------|
| [Requirements.md](./Requirements.md) | 服务内部需求总览 |
| [Design.md](./Design.md) | 服务内部设计总览 |
| [database.md](./database.md) | 数据库与表结构设计 |
| [SystemContext.md](./SystemContext.md) | `ruoyu.student` 在整套系统中的位置、上下游关系、外部依赖 |
| [Integration.md](./Integration.md) | 与 `user_portal` / `teacher_portal` / `admin_portal` / `ruoyu.mistake` / `ruoyu.homework` / `Identity` / OSS / VL 的集成边界 |
| [KeyFlows.md](./KeyFlows.md) | 关键跨服务时序与调用链 |
| [DataOwnership.md](./DataOwnership.md) | 跨服务数据归属、主责边界、双写禁区 |
| [Integration/README.md](./Integration/README.md) | 按“功能块 / 功能点”拆分的外部系统交互文档 |
| [DotNetCodingPolicy.md](./DotNetCodingPolicy.md) | .NET 代码规范 |

## 模块目录

- [ImageUpload](./ImageUpload/)
- [Integration](./Integration/)
- [OssManagement](./OssManagement/)
- [StudentOpenSubject](./StudentOpenSubject/)
- [StudentProfile](./StudentProfile/)
- [StudentUserMapping](./StudentUserMapping/)
- [VlImageAnalysis](./VlImageAnalysis/)

## 阅读建议

- 第一次理解本服务：先看 [SystemContext.md](./SystemContext.md)
- 要看上下游协议：再看 [Integration.md](./Integration.md)
- 要看完整业务链：看 [KeyFlows.md](./KeyFlows.md)
- 要判断字段和数据归属：看 [DataOwnership.md](./DataOwnership.md)
- 要下钻具体实现：进入对应模块目录
