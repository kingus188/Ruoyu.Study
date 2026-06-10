# ruoyu.student docs

本目录是 `ruoyu.student` 服务的文档根入口。`ruoyu.student` 是学生域微服务，负责学生档案、账户映射、开放学科、图片上传与 VL 分析。

## 目录职责

| 目录 | 负责什么 | 不负责什么 |
|------|----------|------------|
| [overview/](./overview/README.md) | 服务级总览（定位、需求、架构、集成、流程、数据归属、代码规范） | 模块实现细节、完整接口明细、运行手册 |
| [modules/](./modules/README.md) | 内部业务能力（按域→功能点组织，每个功能点 6 件套） | 外部系统交互、数据库原始定义 |
| [Integration/](./Integration/README.md) | 外部系统交互（按外部系统→交互点组织，每个交互点 6 件套） | 内部业务逻辑、数据库原始定义 |
| [database/](./database/README.md) | 数据库唯一事实源（表结构、索引、约束、迁移） | 业务逻辑、接口定义 |
| [development/](./development/README.md) | 跨模块开发执行支持（本地搭建、启动调试、验证方法） | 架构设计、需求定义 |
| [temp/](./temp/README.md) | 一次性工作产物（已完成的优化计划、迁移草稿） | 长期维护的参考文档 |

## 根目录文件

| 文件 | 用途 |
|------|------|
| [AgentReviewNotes.md](./AgentReviewNotes.md) | 文档审阅记录：遗留问题、证据缺口、待人工确认项 |

## 阅读路径

- **第一次了解本服务**：从 [overview/](./overview/README.md) 开始，先看 SystemContext.md
- **要查具体功能实现**：进入 [modules/](./modules/README.md)，按域→功能点下钻
- **要查外部系统交互**：进入 [Integration/](./Integration/README.md)，按外部系统→交互点下钻
- **要查数据库结构**：进入 [database/](./database/README.md)，按表名查详细文档
- **要搭建本地环境**：进入 [development/](./development/README.md)
- **要查看文档遗留问题**：看 [AgentReviewNotes.md](./AgentReviewNotes.md)

## 信息查找规则

- 数据库字段/索引/约束 → 只在 `database/` 查，模块文档只引用不重复
- 功能需求/验收/设计/任务/测试/约定 → 在 `modules/` 或 `Integration/` 的对应功能点 6 件套
- 跨服务调用链和时序 → 在 `overview/KeyFlows.md`
- 数据归属和双写禁区 → 在 `overview/DataOwnership.md`
