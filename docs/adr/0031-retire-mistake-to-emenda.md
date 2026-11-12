---
status: accepted
date: 2026-11-12
---

# 将 Mistake 迁出为 Emenda

## 背景

Mistake（`src/services/ruoyu.mistake`，HTTP :5007，PostgreSQL `ruoyu_study_mistake`）主责 Mistake Learning 一个 bounded context：错题轮询采集、OpenAI 兼容 VL 视觉语言分析、错题提交与审核、错题条目 CRUD、练习追踪与审核工作流。它是三个 Portal 的共同后端（MistakeBff.HttpClients 14 个方法、MistakeReviewBff.Shared 11 端点、MistakeUploadBff.Shared 12 端点），也是唯一仍在本仓库的错题域服务。

延续 SignaCore、StructaDoc、Lexarbor、Ruoyu.Admin、Quaestura、Doctheca 的产品化方向（ADR-0004/0010/0011/0012），错题管理同样迁出为独立产品：[philfanzhou/Emenda](https://github.com/philfanzhou/Emenda)（MIT，.NET 10）已按该方向以保留 `src/services/ruoyu.mistake` 子树提交历史的方式完成抽取，继承同一 14 条迁移的 EF 迁移链、`mistake-http-v1/v2/v3` OpenAPI 机器合同工件与既有测试（含 Provider 测试套件），镜像 `ghcr.io/philfanzhou/emenda`（容器端口 5007）。

与既往迁出不同，本次不是「代码搬走、消费方再议」：平台立即切换为部署外部 Emenda 产品作为错题服务，18 个业务端点的 wire 合同不变，三个 Portal 的 BFF 共享库、前端与 AI Tutor 外部合同零改动。维护者已于 2026-11-11/12 接受下述六项行为差异。

## 决策

- **部署 Emenda Standalone 产品模式（v0.1.1-rc.2）作为平台错题服务**，替代仓库内 Mistake 微服务；版本固定为 v0.1.1-rc.2。
- **调用方认证改为 per-caller API key**：Emenda Standalone 以 `X-Emenda-Api-Key` 识别调用方，本仓库共享客户端在配置 `MistakeService:ApiKey` 时发送该头（部署脚本经 `MISTAKE_API_KEY` 注入三个 Portal）。18 个业务端点 wire 合同不变，MistakeBff.HttpClients、MistakeReviewBff.Shared、MistakeUploadBff.Shared、前端与 AI Tutor 外部合同不变。
- **调用方 JWT 透传一并退役**：共享客户端的 `MistakeBearerPassThroughHandler`（IKJEIC）、User Portal AI Tutor 回调的短时 Bearer 租约（IKSU9H 过渡例外）与管理端 Console 客户端显式转发管理员 Bearer 全部移除；Portal 不再向错题提供方转发任何用户 Authorization 头，调用方授权职责收敛到 Portal BFF 边界（三个 Portal 的管理端会话门控不变）。
- **保留 Student 轮询采集与 ADR-0014 服务身份**：Emenda Standalone 维持 `Mistake:Student:Enabled=true`、`Mistake:Workers:UploadPollingWorker:Enabled=true`、`StudentService:Url` 与 `Mistake:Student:ServiceAuthentication`（RS256 服务身份），Student 侧代码零改动。
- **接管同一数据库与对象存储**：Emenda 接管既有 `ruoyu_study_mistake` 数据库（迁移链一致）与 `ruoyu-study` 存储桶；`VlAnalyzer:*`、`Oss:*` 与 `Mistake:Layout:*`（版面检测，ADR-0023，含 scoped key `ruoyu-study-layout`）配置键不变，改为注入 Emenda 容器。
- **机器合同工件在 `src/ruoyu.common` 保留 vendored 副本**（`mistake-http-v1/v2/v3.json` 与 `MistakeHttpContract.cs` 校验器），使 BFF 共享库与三个 Portal Dockerfile 继续可构建；机器合同所有权随服务移交 Emenda，本仓库副本只是消费方快照。
- **删除仓库内树与配套脚本、测试**：`src/services/ruoyu.mistake`（含 `docs/` 整树，该文档树存续于 Emenda 仓库）、`script/build-script/04-mistake.build.sh`、06/07 错题演练脚本与 tests/integration Provider.Tests。
- **注册 Emenda 的 SignaCore 应用**，方式与 Lexarbor 相同：Confidential code client、PerApplication 受众、redirect URI `<origin>/admin/auth/oidc/callback`（测试环境可用内网 HTTP 回调，生产必须 HTTPS）。Emenda 管理端以 SignaCore OIDC 登录、仅 `role=admin`，并提供动态 API-key 调用方管理。
- **Mistake Learning 上下文继续存在**，由外部 Emenda 仓库维护（与 Document Library → Doctheca 相同模式，ADR-0012）；`CONTEXT-MAP.md` 指向该仓库。ADR-0030 的 Portal 自带管理不受影响：Teacher Portal 管理端仍经本仓库 BFF 管理错题，后端提供方现为 Emenda。

**接受的行为差异（维护者 2026-11-11/12 确认）：**

1. **审核退回不再回写 Student**：退回决定由 Emenda Standalone 本地持久化，不再创建 Student Returned 记录，图片保留在 `mistakes/` 下；学生端退回图片回路消失。已接受，并向 Emenda 提出可选回传流程的 roadmap 请求。
2. **受管来源族在平台侧退役**：SourceIntake/SourceTargets/SourceReturns/SourceHandoffs/LegacyReturns 与对账（ADR-0016/0017/0018）依赖 Standalone 模式禁止的 JWT strict/resource 认证，无法启用。存量受管数据保持只读遗留，无迁出前封口；教师侧退回状态视图降级（相关端点禁用）。
3. **逐资源授权移至 BFF 边界**：ADR-0013 的 ItemOwnership/ReviewerBinding/LearnerOnly 上游门控不再存在于 Emenda；三个 Portal 的 BFF 边界检查自此是授权边界。
4. **版本固定 v0.1.1-rc.2**：平台不自动跟踪 Emenda 后续版本；升级属独立决策，须以上游合同工件比对机器合同快照。
5. **数据库共管 Shared → Own**：共存窗口内 Emenda 以 `Emenda:Database:SchemaOwnership=Shared`（零 DDL）运行，切换完成后改为 `Own`（独占迁移权）。
6. **管理端注册**：如上以 Lexarbor 同款 SignaCore 应用注册接入平台管理面，管理端承担 Emenda 自身的调用方与 API-key 管理。

## 后果

- 本仓库核心微服务由 3 个减为 2 个（Student、Homework）；构建、部署与测试不再包含 Mistake。
- `ruoyu_study_mistake` 数据库主责移交外部 Emenda 仓库；`mistakes/` OSS 路径前缀主责随之移交（Student 的 `uploads/` 归属不变）。
- `mistake-http-v1/v2/v3` 机器合同所有权移交 Emenda。`src/ruoyu.common` 的 vendored 副本没有编译期同步：上游变更只会产生运行时偏差，升级 Emenda 时必须以其仓库的合同工件为准比对。
- `Ai.Shared` 失去 mistake 消费方：仓库内仅剩 LoginQuotes.Shared（student、teacher_portal、assistant_portal 的登录页激励语候选生成）；SSE 流式能力仍无仓内消费方。
- 回滚：共存窗口内（两侧都处于迁移基线 14，Emenda 以 `Shared` 模式零 DDL 运行）可以停 Emenda 容器、换回旧 Mistake 容器，前提是旧容器以 strict=false（匿名兼容窗口）运行——新 Portal 镜像不再发送用户 Authorization 头，strict=true 的旧服务会拒绝其审核面调用；因此严格场景的安全回滚是整栈回退到上一个部署 tag（本仓库 `rebuild-and-test.sh` 的既有回滚模型）。一旦 Emenda 应用了新的迁移，回滚还需要配套的数据库降级。
- 运行时切换（停旧容器、启动 Emenda、翻转 `MistakeService:Url`）是运维任务，不属于本 ADR 的代码变更范围。
- 历史文档按既定约定保留原文：ADR-0013/0014/0016/0017/0018/0023 与各子项目文档中的 Mistake 引用保留原描述并标注迁出，不能作为当前运行手册使用。
