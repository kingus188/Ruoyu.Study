# Documentation Policy

## 1. Purpose

本文件只定义文档事实的权威位置、同步条件和阶段性过渡规则。通用任务执行方法由用户指令和可用 Skill 决定，不在仓库中复制。

## 2. Authority Map

| 内容 | 权威位置 |
|---|---|
| 项目清单、职责、依赖、端口、基础设施 | `PROJECT.md` |
| 领域上下文和上下文关系 | `CONTEXT-MAP.md` |
| 上下文术语 | 地图指向的 `<context>/CONTEXT.md` |
| 跨上下文架构决策 | `docs/adr/` |
| 上下文内部架构决策 | `<context>/docs/adr/` |
| 平台级跨服务事实 | `docs/` |
| 服务边界和关键流程 | `<project>/docs/overview/` |
| 内部能力和行为契约 | `<project>/docs/modules/` |
| 外部系统交互契约 | `<project>/docs/Integration/` |
| 数据结构、关系和迁移 | `<project>/docs/database/` |
| 运行、调试和验证入口 | `<project>/docs/development/` |
| 当前实现事实 | 代码、测试、配置和脚本 |

Ruoyu.Study 是多上下文仓库。不得创建仓库根单一 `CONTEXT.md`；Teaching Staff 跨两个 Portal，其术语文件位于 `docs/contexts/teaching-staff/CONTEXT.md`。

## 3. Read Order

1. 读 `PROJECT.md` 确认目标项目和依赖。
2. 涉及领域术语、业务边界或架构决策时，从 `CONTEXT-MAP.md` 定位上下文并读取目标 `CONTEXT.md`。
3. 从目标项目 `docs/README.md` 进入。
4. 按内容类型进入 overview、modules、Integration、database、development 或 ADR。
5. 读取代码、测试、配置和脚本核对当前实现。

入口缺失时应报告并按实际目录定位，不得假设文件存在。

## 4. When Documentation Must Change

用户可观察行为、公共契约、领域规则、数据结构、架构边界、部署方式或关键验证入口发生变化时，必须同步对应权威文档。

内部重构、格式整理、局部重命名、单纯测试补充、实现回归既有规格和不影响契约的局部优化，默认不要求制造文档变化。

如果实现与文档冲突，必须先分类：

- 实现未完成：保留已批准目标文档，修正实现。
- 文档过期：以已验证的当前事实修正文档。
- 需求变化：先确认新目标，再同步文档和实现。

## 5. Document Shape

- `docs/README.md` 和各级 README 只负责导航。
- 每类事实只保留一个权威位置，其他文档使用相对链接。
- 新能力默认使用一份能力文档；六件套是历史结构，不再作为新增功能的强制模板。
- 复杂能力可按实际需要拆分 spec 与 design。
- 长期任务状态不写入稳定事实文档。
- 具体测试用例由测试代码负责，文档只记录验证策略和命令。
- 通用约定提升到模块、项目或仓库级，不在每个功能点复制。
- `CONTEXT.md` 只定义领域术语，不写端口、协议、数据库、框架、API、任务或完成状态。

现有六件套按以下规则渐进迁移：

- 行为、契约、领域规则或架构边界变化导致六件套被实质修改时，在同一变更中完成收敛。
- 简单能力合并为 `<Capability>.md`；只有内容复杂度确有需要时才拆分 `spec.md` 与 `design.md`。
- 已移除能力删除六件套及当前导航引用，不保留重定向占位文件。
- 已完成任务不进入稳定文档；未完成实施工作迁入 Issue，未决设计迁入 `docs/pending-decisions.md`。
- 测试文档只保留验证策略、现有测试位置与可执行命令；通用约定提升到更高层级。
- 纯链接、术语、编码等机械调整不单独触发收敛，迁移时的链接更新也不连锁触发其他能力。

详细合并映射与首批样板见
[`2026-07-30-six-file-suite-consolidation.md`](../designs/2026-07-30-six-file-suite-consolidation.md)。

## 6. Context and ADR Routing

- `CONTEXT-MAP.md` 只记录上下文、代码位置、语义关系、有限 Shared Kernel 和适配层定位。
- 术语解决后立即写入目标 `CONTEXT.md`；每个术语使用一至两句定义，必要时用 `_Avoid_` 排除混淆词。
- 跨上下文边界、数据主责和集成模式决策写入 `docs/adr/NNNN-slug.md`。
- 上下文内部决策写入 `<context>/docs/adr/NNNN-slug.md`；Teaching Staff 使用 `docs/contexts/teaching-staff/adr/`。
- 每个 ADR 目录独立使用四位顺序号，新建前扫描该目录的最大编号。
- 只有难以逆转、缺少解释会令人意外、且存在真实方案取舍的决定才创建 ADR。
- 现有 `docs/overview/ADR-*.md` 保持原位；被实质修改时再迁入新路由并同步引用。

## 7. Pending Decisions

- 不得创建或恢复分散的 `HumanReview.md`。
- `docs/pending-decisions.md` 是唯一待决设计入口；没有未决事项时删除该文件。
- 只有当前证据充分、尚未做出选择、且会影响行为、边界、契约或长期技术方向的事项才能进入。
- 决定形成后迁入 ADR、CONTEXT、能力文档或实施 Issue，并在同一变更中从 pending 文件移除。
- 已完成、已拒绝、已批准执行、普通缺陷、代码卫生建议、测试结果和执行总结不得保留。
- 每项必须声明影响范围；未决事项不得冻结范围外工作。

## 8. Change Safety

- 文档修改必须基于仓库证据，不得把推断写成事实。
- 不得覆盖无关用户修改。
- 新增目录时提供清晰入口；阶段性执行计划放在 Agent 工作区或 Issue，不伪装成长期项目事实。
- 完成前检查相对链接、引用路径和被删除规则的残留引用。
- 文档变更完成前运行 `python3 tests/documentation/check_docs.py`；历史问题修复或六件套迁移时同步收紧基线。
