---
status: accepted
date: 2026-09-25
---

# 将 QuestionBank 迁出为 Quaestura

## Context

QuestionBank（`src/services/ruoyu.questionBank`）主责 Question Catalog 一个 bounded context，独占 `ruoyu_study_questionbank` 数据库，自带 Vue 3 管理前端并以后端同进程单 docker 形态交付。它具备与已迁出的 SignaCore、StructaDoc、Lexarbor、Ruoyu.Admin 同构的迁出特征：

- **仓库内零消费方**：Assistant Portal 规划中的题库 BFF 模块从未实现，`appsettings` 中仅有 `QuestionBankService` URL 占位，没有任何 `.cs` 代码调用它；Mistake 的举一反三练习挂在 `mistake_item_id` 上，不消费题库；CONTEXT-MAP 明确 Question Catalog 与 Mistake Learning、Document Library 均无已实施集成。
- **零部署、零数据**：迁出前在测试环境 55.10 上没有容器、没有镜像，PostgreSQL 中 `ruoyu_study_questionbank` 库早已随旧数据目录清理而不存在。它从未进入任何运行栈。
- **前端不完整**：管理前端无登录流，后端却全局要求 JWT 认证，SPA 对 `/admin/*` 的调用实际全部 401；README 宣称的「组卷」能力也无对应端点。它是一个后端完备、前端断链、无人消费的半成品。

与 Lexarbor 迁出前不同，QuestionBank 仍编译依赖 `ruoyu.common` 的两个共享项目（`Ruoyu.Study.Common`、`Ruoyu.Study.Consul.Shared`），因此迁出需要先切断源码级依赖，做法沿用 Ruoyu.Admin（ADR-0010）的副本先例。

迁出动因是产品定位而非架构压力：QuestionBank 的价值全部系于「平台错题/作业闭环是否需要可复用题源」这一尚未拍板的产品问题。将其迁为独立开源产品（对标 Lexarbor），可以让 Ruoyu.Study 平台仓库聚焦学习闭环本体，题库的产品方向由独立仓库自行演化。

## Decision

- 使用保留 `src/services/ruoyu.questionBank` 子树提交历史的方式迁移到 [philfanzhou/Quaestura](https://github.com/philfanzhou/Quaestura)。历史抽取用 `git-filter-repo` 跨过了四次目录重命名（`backend/Ruoyu.Study.Grpc.QuestionBank/` → `backend/ruoyu.questionBank/` → `services/ruoyu.questionBank/` → `src/services/ruoyu.questionBank/`），保留 57 个提交（2026-04-26 起）。
- 断代前身不纳入历史：2023–2025 年间散落在 `Ruoyu.Study.Library` 单体中的 question 相关代码（如 `Ruoyu.Study.Library.Domain/QuestionService.cs`）与现有独立项目结构无继承关系，不计入迁出历史。
- Quaestura 采用 MIT License，独立维护源码、文档、Docker 构建、部署配置和 Question Catalog 的数据主责。
- 服务与命名空间由 `Ruoyu.Study.QuestionBank` 全量改名为 `Quaestura`（含 Loki `service` 标签、`Consul:ServiceName`、项目名、`QuaesturaDbContext`、Swagger 标题）；错误码前缀由 `QUESTIONBANK_*` 改为 `QUAESTURA_*`；前端包名与标题改为 `quaestura-admin-web` / `Quaestura Admin`。
- 共享代码以**副本**方式进入 Quaestura，不采用 NuGet 包、git submodule 或 subtree：
  - `Ruoyu.Study.Common` → `Quaestura.Common`（保留 Authentication/Constants/Database/Oss，剔除仅其它服务使用的 `Services/HomeworkJsonParser`）
  - `Ruoyu.Study.Consul.Shared` → `Quaestura.Consul`

  两个原项目仍留在本仓库，继续服务 Student、Mistake、Homework、DocLibrary 和其余 Portal。副本意味着 Shared Kernel 从此没有编译期同步：Subject、Grade、Classification 等常量，以及认证/JWT 与 OSS 组件，在两侧独立演化。
- 本仓库删除 `src/services/ruoyu.questionBank` 与 `script/build-script/06-questionbank.build.sh`，并移除集成测试解决方案、`pre-commit.sh`、`docker-check.sh`、`docs/deploy-test/scripts/rebuild-and-test.sh` 中对 QuestionBank 的构建、测试、数据库与容器目标。
- QuestionBank 没有跨服务端到端用例，也没有 pending-decisions 条目，因此无 e2e case 或 PD 需要迁移或保留。
- 权威文档同步：`PROJECT.md`（服务清单、依赖拓扑图、端口表、通信矩阵、数据库清单、SeaweedFS 消费方、已迁出产品表）、`CONTEXT-MAP.md`（Question Catalog 改为外部仓库维护并链接 Quaestura）、`docs/README.md`（文档索引改为已迁出条目）。
- Assistant Portal 规划中的题库模块保留其 `QuestionBankService` 配置占位与「待实现」状态；若将来实现，目标为外部仓库 Quaestura，属跨仓库 HTTP 消费方，不构成上下文关系。

## Consequences

- 本仓库的构建、部署与测试不再包含 QuestionBank；`pre-commit.sh`、`docker-check.sh`、`rebuild-and-test.sh` 与集成测试解决方案各少一个后端与前端目标；`ruoyu_study_questionbank` 不再由测试环境脚本供给。仓库内后端微服务由 5 个减为 4 个。
- `ruoyu_study_questionbank` 数据库、Question Catalog 的领域逻辑与题库数据主责转移到 Quaestura。
- **OSS 路径前缀归属**：`questions/` 前缀自此归外部仓库 Quaestura 主责。ADR-0010 已记录 Ruoyu.Admin 的 Storage Audit 扫描 `questions/` 却缺少引用来源、会把全部题目图片误判为孤儿的缺陷；该缺陷的引用来源补齐责任随迁出落到 Quaestura 与本仓库之外，在 Quaestura 提供引用聚合端点之前，不应对 `Bucket = 'questions'` 执行任何审计处置。
- Shared Kernel 副本失去编译期同步：Quaestura 的 `Quaestura.Common` / `Quaestura.Consul` 与本仓库的 `ruoyu.common` 从此独立演化，任一侧的常量、认证或 OSS 组件修复不会自动传播到另一侧。是否把 `ruoyu.common` 改为版本化 NuGet 包仍是独立的平台级决策（见 ADR-0010 Consequences），不由本次迁出触发。
- 测试环境 55.10 的 Consul KV `service-endpoints.json` 中 `QuestionBankService → ruoyu-questionbank:5007` 成为指向不存在容器的死配置；因 QuestionBank 从未部署，该条目迁出前后均不可达，清理属独立运维动作，不由本 ADR 触发。
- 历史实施计划、设计稿与各子项目文档中对 QuestionBank 的引用保留原描述，但必须标明项目已迁出，不能作为当前运行手册使用。
