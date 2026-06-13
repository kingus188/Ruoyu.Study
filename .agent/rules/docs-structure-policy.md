# docs 结构规则

## 适用范围

- 适用于仓库内所有项目的 `docs/README.md`、`overview/README.md`、`modules/README.md`、`Integration/README.md`、`database/README.md`、`development/README.md` 及相关目录重构任务。
- 当任务涉及文档目录分层、README 导航、文档迁移、docs 重构、历史文档收拢时，先遵循本文件。

## 目标

- 让项目 `docs/` 保持可导航、可维护、可下钻。
- 把共性的目录职责、阅读顺序、文档颗粒度约束收口到仓库级共享规则，不再在每个项目 README 中重复展开。
- 让项目 README 只保留项目特有信息、真实入口和必要索引。

## 命名原则

- 项目内承载系统事实、模块事实、集成事实、数据库事实、开发验证事实的目录，默认命名为 `docs/`。
- 不按主要读者命名目录；即使主要由 agent 消费，只要内容本质是项目文档，仍应放在 `docs/`。
- `docs/` 表示项目正式文档空间，不表示“仅供人看”，也不表示“仅供 agent 看”。
- agent 专属规则、任务路由、提示词模板、工具约束等内容，不放入项目 `docs/`，统一放在仓库级 `.agent/`、`AGENTS.md`、`.claude/rules/`、`.trae/rules/`。
- 除非存在强烈且稳定的行业共识，否则不要把项目 `docs/` 重命名为 `ai-docs/`、`agent-docs/`、`context/` 之类只体现消费方的名字。

## 目录职责

- `docs/README.md`：项目文档根入口，只保留项目简介、真实入口、项目特有补充文档导航。
- `docs/overview/`：服务级总览，只放系统上下文、集成总览、关键流程、数据主责、需求摘要、设计摘要等全局信息。
- `docs/modules/`：内部业务能力，按业务域和功能点下钻。
- `docs/Integration/`：外部系统交互，按外部系统和交互点下钻。
- `docs/database/`：数据库或数据主责的权威位置；表结构、关系、迁移等事实优先放这里。
- `docs/development/`：跨模块开发执行信息，如本地搭建、运行调试、验证方法。
- `docs/temp/`、审计/审阅类文档：过程产物，只保留仍需继续处理的内容。

## README 写法

- 根 README 保持薄，只回答“这个项目的文档从哪里进、有哪些入口、还有哪些项目特有补充文档”。
- `overview/README.md` 只列总览文档索引，不重复解释 modules/database/development 的通用边界。
- `modules/README.md` 只保留业务域和功能点入口，不重复大段解释 6 件套职责。
- `Integration/README.md` 只保留外部系统和交互点入口，不重复通用的结构说明。
- `development/README.md` 只保留主题文件入口，不重复说明哪些内容应该写在 feature 文档中。
- `database/README.md` 优先保留数据库本身的事实信息；若出现纯模板化的“唯一事实源”长段说明，可压缩为一句。

## 文档颗粒度

- 目录索引负责找路，正文文件负责解释事实。
- 共性规则不在每个项目重复抄写，项目 README 只保留项目特有导航。
- 单篇文档只解决一个层级的问题；需要长时间滚动才能定位内容时，应继续拆分。
- 新增目录时必须同时提供该目录的 `README.md` 作为入口。

## 6 件套约定

- `modules/` 和 `Integration/` 下的功能点默认沿用 6 件套：
  - `01-FEATURE.md`
  - `02-SPEC.md`
  - `03-DESIGN.md`
  - `04-TASKS.md`
  - `05-TESTS.md`
  - `06-CONVENTIONS.md`
- 各项目 README 不需要重复逐项解释这 6 个文件的通用含义，除非项目存在偏离默认约定的特殊情况。

## 阅读顺序

- 首次进入项目时，先读 `docs/README.md`，再按任务进入 `overview/`、`modules/`、`Integration/`、`database/`、`development/`。
- 查服务级边界与上下游时优先看 `overview/`。
- 查具体功能实现时优先看 `modules/` 或 `Integration/` 的功能点入口。
- 查数据结构、迁移、关系时优先看 `database/`。
- 查运行、验证、调试时优先看 `development/`。

## 审计文档

- 项目 `docs/` 下最终只保留一个人工审核文件：`docs/HumanReview.md`。
- 审计、审阅、整改记录最终只保留本轮结束后仍需人工介入的事项。
- 已解决项、已验证项、历史完成记录必须移除。
- 若无遗留问题，直接删除 `docs/HumanReview.md`。
- 审计文件属于过程产物，不应承载长期稳定的项目事实；稳定事实必须回写到正式文档或代码。
- 历史 `AgentReviewNotes.md`、`AgentExecutionAudit.md`、`AgentGeneralChangeAudit.md`、`AgentAnnotationResolutionAudit.md` 在被触及时，应收敛到 `docs/HumanReview.md`，并删除已空的旧文件。
