---
status: accepted
date: 2026-09-24
---

# 将 Admin Portal 迁出为 Ruoyu.Admin

> Partially superseded by [ADR-0030](./0030-portal-hosted-administration.md): each Portal now hosts the administration of its own business, and Ruoyu.Admin and Storage Audit are being retired. The migration record below stays valid history.

## Context

Admin Portal 是平台的管理适配层：它代理 Identity、Teacher Portal 和 Assistant Portal，调用 Student、Mistake 和 Homework，并主责 Storage Audit 一个 bounded context。它独占 `ruoyu_admin` 数据库（只有 `OssAuditRuns` 和 `OssAuditRecords` 两张表），仓库内没有任何项目反向调用它，前端也不引用 `ruoyu.common/frontend/shared`。这些特征使它与已迁出的 SignaCore、StructaDoc、Lexarbor 同构。

与 Lexarbor 迁出前不同，Admin Portal 当时仍编译依赖 `ruoyu.common` 的三个共享项目（`Ruoyu.Study.Common`、`Ruoyu.Study.Consul.Shared`、`Ruoyu.Study.MistakeBff.HttpClients`），因此迁出需要先切断源码级依赖。

## Decision

- 使用保留 `src/admin_portal` 子树提交历史的方式迁移到 [philfanzhou/Ruoyu.Admin](https://github.com/philfanzhou/Ruoyu.Admin)。历史抽取跨过了 2026-06-14 的 `admin_portal/` → `src/admin_portal/` 目录重命名，共 232 个提交（2026-04-29 起）。
- 断代前身不纳入历史：`backend/admin_webapi`（2026-04-28 创建、次日删除的原型）与 `Client/Ruoyu.Client.Study.AdminTool`（2023–2025 的桌面工具）与现有代码无继承关系。
- Ruoyu.Admin 采用 MIT License，独立维护源码、文档、Docker 构建、部署配置和 Storage Audit 的数据主责。
- 共享代码以**副本**方式进入 Ruoyu.Admin，不采用 NuGet 包、git submodule 或 subtree：
  - `Ruoyu.Study.Common` → `Ruoyu.Admin.Common`（剔除仅 Teacher/User Portal 使用的 `Services/HomeworkJsonParser`）
  - `Ruoyu.Study.Consul.Shared` → `Ruoyu.Admin.Consul`
  - `Ruoyu.Study.MistakeBff.HttpClients` → `Ruoyu.Admin.ServiceClients`

  三个原项目仍留在本仓库，继续服务 Student、Mistake、Homework、DocLibrary 和其余 Portal。副本意味着 Shared Kernel 从此没有编译期同步：Subject、Grade、Classification、UploadStatus、ReviewStatus 常量，以及 Student/Mistake 的 HTTP DTO，在两侧独立演化。
- 服务标识由 `Ruoyu.Study.AdminPortal` 改为 `Ruoyu.Admin`（Loki `service` 标签与 `Consul:ServiceName`）。按 `service="Ruoyu.Study.AdminPortal"` 过滤的 Grafana 查询、面板和告警必须同步改名。
- 本仓库删除 `src/admin_portal`、`script/build-script/10-admin-portal.build.sh`，以及集成测试解决方案、pre-commit、docker-check、文档基线和部署脚本中对 Admin Portal 的构建与测试目标。
- 运行时契约不变：Student、Mistake、Homework、Teacher Portal、Assistant Portal 为 Admin 提供的 HTTP 端点继续由各自服务主责，其契约文档留在提供方仓库，消费方改为外部仓库。Consul KV 的 `config/ruoyu` 共享配置和 `service-endpoints.json` 继续下发，Ruoyu.Admin 以相同的键读取。
- 跨服务端到端用例 `tests/e2e/cases/04-admin-bind-student.py` **保留在本仓库**，通过 `E2E_ADMIN_URL`（默认端口 10901）访问已部署的 Ruoyu.Admin，与 Identity、StructaDoc 的处理方式一致。
- 原 PD-009、PD-010、PD-011、PD-013 随产品迁移为 Ruoyu.Admin 的 PD-001 至 PD-004，不再属于本仓库待决事项。PD-004、PD-007、PD-012 因主责契约仍在本仓库而保留，并标注 Admin Portal 已迁出。

## Consequences

- 本仓库的构建、部署与测试不再包含 Admin Portal；`pre-commit.sh` 与集成测试解决方案少一个后端与一个前端目标。
- `ruoyu_admin` 数据库、Storage Audit 的判定与处置逻辑、以及 OSS 审计记录的数据主责转移到 Ruoyu.Admin。
- Storage Audit 与本仓库的耦合从此只经 HTTP 与共享对象存储，没有编译期保护。两条契约因此成为跨仓库风险点：
  - **引用聚合端点**：Student 的上传记录分页查询、Homework 的 `GET /api/admin/storage/image-references`、Mistake 的错题条目分页查询。任一变更不会在 Ruoyu.Admin 产生编译错误，只会产生运行时反序列化偏差。
  - **OSS 路径前缀归属**：`uploads/` 归 Student，`mistakes/` 归 Mistake，`questions/` 归 QuestionBank，`documents/` 归 DocLibrary（原件与产物已交由 StructaDoc 主责）。Homework 服务**没有 OSS 集成**，其图片由 Student 存放在 `uploads/homework/` 之下；`OssPathPrefixConstants.Homework`（`homework/`）是保留但从未使用的前缀，不要误认为存在独立的 Homework 桶。审计判定「对象是否被引用」依赖这些前缀的产生方如实上报，本仓库变更存储路径布局时必须把 Ruoyu.Admin 视为受影响方。
- 迁出时发现并修复了一个继承缺陷：审计扫描 `questions/` 却没有任何来源聚合 QuestionBank 的引用路径，导致全部题目图片被判为孤儿，且删除前复核查的是同一批来源、无法拦截。同时把 Mistake 引用来源不可达时的「降级继续」改为与其他来源一致的「中止整轮审计」。修复与回归测试见 Ruoyu.Admin 的 `fix(audit): stop scanning buckets that have no reference source` 与 `test(audit): cover the pre-delete revalidation in OssAuditController`。**本仓库历史上用 `10-admin-portal.build.sh` 构建、且当前仍可能在线运行的 `ruoyu.admin` 镜像带有该缺陷**；切换到 Ruoyu.Admin 构建的镜像之前，不应对 `Bucket = 'questions'` 的审计记录执行 resolve 或 batch-resolve。
- `ruoyu.common` 的三个共享项目失去一个消费方，但仍被多个服务使用，不因此收缩。是否把它们改为版本化 NuGet 包，是独立的平台级决策，不由本次迁出触发。
- 历史实施计划和设计稿保留原路径描述，但必须标明项目已迁出，不能作为当前运行手册使用。
