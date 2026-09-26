---
status: accepted
date: 2026-09-26
---

# 将 DocLibrary 迁出为 Doctheca

## Context

DocLibrary（`src/services/ruoyu.doclibrary`，更早名 `ruoyu.docretrieval`）主责 Document Library 一个 bounded context，独占 `ruoyu_study_doclibrary` 数据库，自带 Vue 3 管理前端并以后端同进程单 docker 形态交付（HTTP :5012）。它与已迁出的 SignaCore、StructaDoc、Lexarbor、Ruoyu.Admin、Quaestura 同构：

- **仓库内零入站消费方**：Assistant Portal 规划中的 Document BFF 模块从未实现，`appsettings` 中仅有 `DocLibraryService` URL 占位，没有任何 `.cs` 代码调用它；CONTEXT-MAP 明确 Document Library 与 Question Catalog、Mistake Learning 均无已实施集成。
- **OpenSearch 的唯一消费方**：仓库内没有其它服务读写 OpenSearch。
- **与 StructaDoc 构成产品族**：StructaDoc（通用文档摄取/解析，ADR-0009）已迁出，DocLibrary 是其唯一消费方；二者合体是完整的「文档处理」产品线。
- **自托管管理端**：使用 SignaCore `role=admin` 的 HttpOnly Cookie/JWT 会话，前端不引用 `ruoyu.common/frontend/shared`。

与 Quaestura 迁出前不同，DocLibrary **已在测试环境 55.10 部署运行**（`ruoyu-doclibrary` :5012，含存量数据、OpenSearch 索引、StructaDoc scoped API key 与 SignaCore 管理员 OIDC 应用注册），因此迁出附带运行时移交，而非纯粹的代码搬迁。

时机上，DocLibrary 是本仓库近半年最活跃的服务（约 115 次提交），且 ADR-0009「migrate parse pipeline to StructaDoc」于 2026-09-21 才落地、距本次迁出仅 5 天，admin refresh `role=admin` 修复计划（根级 `DOCLIBRARY-ADMIN-REFRESH-ROLE-FIX-REQUIREMENTS.md`）仍在途。经产品决策，仍按「与 StructaDoc 团聚为文档产品族、平台仓库聚焦学习闭环本体」的方向立即迁出，接受在 ADR-0009 沉降期内连续手术的代价。

迁出前 DocLibrary 编译依赖 `ruoyu.common` 的三个共享项目（`Ruoyu.Study.Common`、`Ruoyu.Study.Ai.Shared`、`Ruoyu.Study.Consul.Shared`），因此需要先切断源码级依赖，做法沿用 Ruoyu.Admin（ADR-0010）与 Quaestura（ADR-0011）的副本先例。

## Decision

- 使用保留 `src/services/ruoyu.doclibrary` 子树提交历史的方式迁移到 [philfanzhou/Doctheca](https://github.com/philfanzhou/Doctheca)。历史抽取用 `git-filter-repo` 跨过了四次目录变迁（`backend/ruoyu.docretrieval/` → `services/ruoyu.docretrieval/` → `src/services/ruoyu.docretrieval/` → `src/services/ruoyu.doclibrary/`）以及 `docretrieval` → `doclibrary` 改名，保留 285 个提交（2026-06-02 起）。服务自 2026-06-02 作为独立项目出生，无更早的断代前身需要排除。
- Doctheca 采用 MIT License，独立维护源码、文档、Docker 构建、部署配置和 Document Library 的数据主责。
- 服务与命名空间由 `Ruoyu.Study.DocLibrary` 全量改名为 `Doctheca`（含 Loki `service` 标签、`Consul:ServiceName`、项目名、`DocthecaDbContext`、Swagger 标题）；错误码前缀由 `DOCLIBRARY_*` 改为 `DOCTHECA_*`；运行时标识（admin 会话 Cookie 名 `docthecaAccessToken`/`docthecaRefreshToken`、OpenSearch 默认索引 `doctheca-segments`、默认库名 `doctheca`、镜像/容器名）一并改名；前端改为 `doctheca-admin` / `Doctheca Admin` / `.doctheca-admin`。
- 共享代码以**副本**方式进入 Doctheca，不采用 NuGet 包、git submodule 或 subtree：
  - `Ruoyu.Study.Common` → `Doctheca.Common`（保留 Authentication/Constants/Database/Oss，剔除仅其它服务使用的 `Services/HomeworkJsonParser`）
  - `Ruoyu.Study.Ai.Shared` → `Doctheca.Ai`（OpenAI 兼容客户端、SSE 流式读取器、SensitiveDataMasker；依赖 `Doctheca.Common`）
  - `Ruoyu.Study.Consul.Shared` → `Doctheca.Consul`

  三个原项目仍留在本仓库。副本意味着 Shared Kernel 从此没有编译期同步：常量、认证/JWT、OSS、AI 客户端与 Consul 组件在两侧独立演化。
- 本仓库删除 `src/services/ruoyu.doclibrary` 与 `script/build-script/02-doclibrary.build.sh`，并移除 `pre-commit.sh`、`docker-check.sh`（无该条目）、`docs/deploy-test/scripts/rebuild-and-test.sh` 中对 DocLibrary 的构建、测试、数据库、容器与部署目标；`register-apps.sh` 仍保留其 SignaCore 应用注册（按 Ruoyu.Admin 先例，供测试环境中的外部 Doctheca 管理员登录），凭据变量键 `IDENTITY_APP_ID_DOCLIBRARY`/`_SECRET_DOCLIBRARY` 不改名，应用改名与凭据轮换列为独立运维迁移任务。
- DocLibrary 没有跨服务端到端用例，也没有 pending-decisions 条目，因此无 e2e case 或 PD 需要迁移或保留。
- 权威文档同步：`PROJECT.md`（后端微服务 4→3、依赖拓扑图移除 DocLibrary/OpenSearch/StructaDoc 分支、端口表、通信矩阵、数据库清单、共享库消费方、StructaDoc/OpenSearch 归属注记、已迁出产品表）、`CONTEXT-MAP.md`（Document Library 改为外部仓库维护并链接 Doctheca，StructaDoc 适配关系转为外部-外部）、`docs/README.md`（文档索引改为已迁出条目）。子项目文档（mistake/homework/student/assistant_portal/ruoyu.common）与 `.claude`/`.trae` repo-explorer、`.agent/rules/coding-policy.md` 中的 DocLibrary 引用一并更新或标注迁出。
- 历史文档按既定约定保留原文：`docs/superpowers/*`、`.agent/designs/2026-07-30-*`、`.superpowers/*`、根级 `DOCLIBRARY-ADMIN-REFRESH-ROLE-FIX-REQUIREMENTS.md`、以及 DocLibrary 自带的日期审计快照（其后随子树进入 Doctheca 仓库）。
- Assistant Portal 规划中的 Document 模块保留其 `DocLibraryService` 配置占位与「待实现」状态；若将来实现，目标为外部仓库 Doctheca，属跨仓库 HTTP 消费方，不构成上下文关系。

## Consequences

- 本仓库的构建、部署与测试不再包含 DocLibrary；后端微服务由 4 个减为 3 个（Student、Mistake、Homework）。`pre-commit.sh`、`rebuild-and-test.sh` 与集成测试解决方案各少一个后端、前端与数据库目标；`ruoyu_study_doclibrary` 不再由测试环境脚本供给（Doctheca 自带库更名为 `doctheca`）。
- **OpenSearch 退役为「仅外部 Doctheca 消费」**：本仓库仓内服务不再读写 OpenSearch，但测试环境仍为外部 Doctheca 保留该基础设施。是否在本仓库基础设施清单中最终移除 OpenSearch，取决于测试环境是否继续同机部署 Doctheca。
- **StructaDoc 不再是本仓库的依赖**：其唯一消费方 DocLibrary 已迁出，StructaDoc↔Doctheca 的解析适配关系现完全存在于两个外部仓库之间。测试环境仍部署 StructaDoc 供 Doctheca 使用。
- **Ai.Shared 失去一个消费方**：迁出后仓库内仅 Mistake 使用 `Ruoyu.Study.Ai.Shared`，且只用非流式 VL 分析；`OpenAiSseReader` 等 SSE 流式能力在仓库内不再有任何消费方（仅存在于 Doctheca 的 `Doctheca.Ai` 副本）。是否据此收缩 Ai.Shared，是独立的平台级清理决策。
- **OSS 路径前缀归属**：`documents/` 前缀自此归外部仓库 Doctheca 主责（新原件/产物已由 StructaDoc 主责，DocLibrary/Doctheca 仅存量只读兼容与删除清理）。与 ADR-0010 记录的 `questions/` 情况类似，Ruoyu.Admin 的 Storage Audit 若扫描 `documents/`，其引用来源现跨 Doctheca 仓库，在该来源落地前不应对 `Bucket = 'documents'` 执行审计处置。
- **运行时移交是运维任务，不由本 ADR 完成**：测试环境 55.10 上仍在运行的 `ruoyu-doclibrary` 容器、`ruoyu_study_doclibrary` 数据库、OpenSearch `doclibrary-segments` 索引与 SignaCore `DocLibrary` 应用注册保持现状，直到运维按 Doctheca 仓库的镜像与部署脚本（库名 `doctheca`、索引 `doctheca-segments`、Cookie `doctheca*`）完成切换。代码迁出不改动任何在线服务。
- Shared Kernel 副本失去编译期同步：Doctheca 的 `Doctheca.Common`/`Doctheca.Ai`/`Doctheca.Consul` 与本仓库 `ruoyu.common` 从此独立演化。继 Ruoyu.Admin、Quaestura 之后，这是第三个因迁出而产生的共享库副本分化点，进一步抬高把 `ruoyu.common` 改为版本化 NuGet 包（ADR-0010/0011 一直挂起的平台级决策）的收益。
- 历史实施计划、设计稿与各子项目文档中对 DocLibrary 的引用保留原描述，但必须标明项目已迁出，不能作为当前运行手册使用。
