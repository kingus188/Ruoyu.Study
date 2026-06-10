# Teacher Portal 文档

> 本目录是 Teacher Portal 项目的文档根入口。`docs/` 根目录不散落正式总览正文，只保留入口导航和过程性文档。

## 目录职责

| 目录 | 负责什么 | 不负责什么 |
|------|----------|------------|
| [overview/](./overview/README.md) | 服务级全局认知：系统定位、集成边界、关键流程、需求摘要、架构概览、编码规范 | 不重复模块级细节、不承载完整接口清单 |
| [modules/](./modules/README.md) | 内部业务能力的完整文档：每个功能点有 6 件套（需求→规格→设计→任务→测试→约定） | 不包含外部系统交互细节（见 Integration/） |
| [Integration/](./Integration/README.md) | 外部系统交互的完整文档：每个外部系统有独立文档（接口规格、失败语义、配置） | 不包含内部业务逻辑（见 modules/） |
| [database/](./database/README.md) | 数据库唯一事实源：表结构、索引、约束、迁移历史 | 模块文档只引用不重复 |
| [development/](./development/README.md) | 跨模块开发执行支持：本地搭建、启动调试、验证服务 | 功能点级开发信息在 modules/ 各 6 件套中 |

## 功能点定位方式

本项目有 6 个业务域、18 个功能点，分布在 `modules/` 下：

```
modules/
├── Auth/                    # 认证与身份（5 个功能点）
├── Admin/                   # 管理员操作（3 个功能点）
├── MistakeReview/           # 错题审核（7 个功能点）
├── Student/                 # 学生管理（1 个功能点）
├── Image/                   # 图片服务（1 个功能点）
└── EnumOptions/             # 枚举选项（1 个功能点）
```

每个功能点目录下有 6 件套：
- `01-FEATURE.md` — 功能概述、用户故事、验收条件
- `02-SPEC.md` — 详细需求规格、验收标准
- `03-DESIGN.md` — 文件结构、接口签名、数据依赖
- `04-TASKS.md` — 任务清单
- `05-TESTS.md` — 测试计划
- `06-CONVENTIONS.md` — 命名约定、错误消息

**定位方法**：先在 [modules/README.md](./modules/README.md) 找到域和功能点名称，再进入对应目录。

## 阅读路径

| 场景 | 入口 |
|------|------|
| 第一次接触项目 | [overview/README.md](./overview/README.md) → SystemContext → KeyFlows |
| 开发某个功能 | [modules/README.md](./modules/README.md) → 找到功能点 → 6 件套 |
| 排查集成问题 | [Integration/README.md](./Integration/README.md) → 找到外部系统 |
| 查数据库结构 | [database/README.md](./database/README.md) → 找到表 |
| 本地搭建调试 | [development/README.md](./development/README.md) |
| 复核遗留问题 | [AgentReviewNotes.md](./AgentReviewNotes.md) |

## 过程性文档

| 文件 | 用途 |
|------|------|
| [AgentReviewNotes.md](./AgentReviewNotes.md) | Agent 审阅记录与待人工确认事项 |
| [temp/](./temp/README.md) | 旧版文档归档（已被新结构替代） |
