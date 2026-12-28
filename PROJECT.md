# 项目结构索引

> 本文件是仓库级项目事实索引，供 agent 快速建立全局认知。结构变化时必须同步更新本文件。

## Paper-based mistake re-practice

[Implementation and service configuration](docs/integrations/mistake-repractice/design.md) connect both portal BFFs to Exercita. The Homework service reads Emenda and Quaestura, sends changed print widths and answer spaces to Quaestura after publication, stores returned pages through Studia and coordinates private AI Tutor assessment. No new standalone service or public port is required.

## 仓库概览

仓库内包含 0 个后端微服务和 2 个 BFF 门户服务。

Ruoyu.Study owns the Teacher and User Portals, their shared libraries and platform integration. Studia owns the learner service, its database and its releases. See the external service catalog below.

[Student tutoring](src/user_portal/docs/Integration/ManagedTutoring.md) uses Studia for conversations, execution history and ordered references to shared originals in SeaweedFS. The Portal calls the existing AI Tutor listener for stateless answers and asynchronous first-turn titles. No new port or deployment setting is required.

Both portals present the [exam archive](src/user_portal/docs/modules/ExamArchive.md) alongside the mistake book. The [teacher view](src/ruoyu.common/docs/bff-shared/MistakeReviewBff.md#teacher-exam-archive) supports a shared, editable annotation layer for linked students and assigned subjects. Emenda owns exam annotations, exam and worksheet records, original pages, display variants and optional analysis. Saving either kind of record completes the family upload.

For manually graded papers, follow the [image reference checks](docs/release-and-deployment.md#manually-reviewed-exam-images) before importing results. Verify the review links through Emenda after the import.

The User Portal hosts the [Ruoyu MCP server](src/user_portal/docs/Integration/Mcp.md) at `/mcp` on its existing listener. It combines Emenda's confirmed mistake tools with individually approved learner queries across portal modules. The Portal owns the `portal_mcp` PostgreSQL schema for redeemed device grants. Configure `USER_MCP_DATABASE_CONNECTION_STRING` for migration and database-only recovery.

## 子项目清单

### BFF 门户服务

| 子项目 | 目录 | 职责 | 后端协议/端口 | 前端端口 | 数据库 | 后端入口 |
|--------|------|------|---------------|----------|--------|----------|
| Teacher Portal | `src/teacher_portal` | 教师侧门户：认证、错题审核、学生与教师管理、作业编排、独立日常背单词设置与学生听课文日历；SignaCore 管理员管理端 `/teacher/console/`（ADR-0030：教师、错题与登录页激励语管理） | HTTP :5004 | :5174 | PostgreSQL `ruoyu_teacher` | `src/teacher_portal/backend/TeacherWebApi/Program.cs` |
| User Portal | `src/user_portal` | 学生用户门户：聚合前端入口，代理 Identity/Student/Emenda、教材录音学生授权、只读转发、匿名能力型字节转发、听课记录上报与日历展示、可选 AI Tutor recognize/明文 solve JSON 与学生端详细增量 chat，SSO 至教师门户；SignaCore 管理员管理端 `/console/`（独立会话，[ADR-0030](docs/adr/0030-portal-hosted-administration.md)：学生档案、关联账户、开放学科、上传记录与登录页激励语） | HTTP | :5173 | PostgreSQL `ruoyu_user_mcp` (device grants only, legacy file mode without an MCP connection) | `src/user_portal/backend/WebApi/Program.cs` |

### 共享库

> 后端共享库位于 `src/ruoyu.common/`（与各 Portal 同层级，独立于 `src/services/` 微服务目录）。前端共享组件位于 `src/ruoyu.common/frontend/shared/`，由 ruoyu.common 仓库统一承载，避免散落顶层 `src/frontend/`。

| 子项目 | 目录 | 职责 | 被依赖方 |
|--------|------|------|----------|
| ruoyu.common | `src/ruoyu.common` | 共享常量（学科/年级/分类/状态枚举）、S3 兼容对象存储服务、数据库初始化工具；同时承载前端共享组件（`frontend/shared/`） | Both Portals (Studia vendors its own copy) |
| Ruoyu.Study.Consul.Shared | `src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared` | Consul KV 读取、本地缓存回退、配置优先级合并 | Both Portals (Studia vendors its own copy) |
| Ruoyu.Study.MistakeBff.HttpClients | `src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients` | Mistake / Student HTTP Client（集中定义 DTO + HttpClient，避免重复）；Mistake 端点现由外部仓库 Emenda 提供且 门户保留错题识别、查看及审核接口（ADR-0031），本库只服务 Portal 面，机器合同以库内 vendored 副本为消费方快照 | PortalAuthBff.Shared、MistakeReviewBff.Shared、MistakeUploadBff.Shared |
| Ruoyu.Study.MistakeReviewBff.Shared | `src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared` | 教师端错题审核/查看 BFF Controller + ISubjectResolver + DTO | teacher_portal |
| Ruoyu.Study.MistakeUploadBff.Shared | `src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared` | 学生端错题上传 BFF Controller + DTO + Mappings（8 端点）；在教职 Portal 上只对登记的教职人员开放 | user_portal、teacher_portal |
| Ruoyu.Study.PortalAuthBff.Shared | `src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared` | Portal 认证 / 学生 / 枚举 / SSO 公共 BFF 端点共享库 | user_portal、teacher_portal |
| Ruoyu.Study.AdminConsole.Shared | `src/ruoyu.common/backend/Ruoyu.Study.AdminConsole.Shared` | Portal administration through ASP.NET Core OpenID Connect with SignaCore, authorization code + PKCE, server-side sessions, CSRF, RP-initiated logout, the `role=admin` sign-in gate, and the `AdminConsole` policy（[ADR-0030](docs/adr/0030-portal-hosted-administration.md)） | user_portal、teacher_portal |
| Ruoyu.Study.LoginQuotes.Shared | `src/ruoyu.common/backend/Ruoyu.Study.LoginQuotes.Shared` | 登录页激励语轮换池：规则、可选 AI 候选生成、EF 存储与路由（ADR-0030） | teacher_portal; Studia maintains its own copy |
| Ruoyu.Study.Ai.Shared | `src/ruoyu.common/backend/Ruoyu.Study.Ai.Shared` | OpenAI 兼容 API 客户端、SSE 流式读取器、SensitiveDataMasker | LoginQuotes.Shared (Teacher Portal; Studia owns its copy)（原 doclibrary 已迁出为 Doctheca 并携带 vendored 副本 `Doctheca.Ai`，ADR-0012；原 mistake 已迁出为外部仓库 Emenda，ADR-0031；SSE 流式读取器现无仓内消费方） |
| 前端共享组件 | `src/ruoyu.common/frontend/shared/` | 跨 Portal 重复 Vue 3 组件抽取（common/、data/、composables/、utils/），两端通过 `@shared` alias 引用 | user_portal、teacher_portal |

### 外部依赖服务

| 子项目 | 仓库 | 职责 | 协议/端口 | 数据库 |
|--------|------|------|-----------|--------|
| Studia (Student) | [Studia](https://github.com/philfanzhou/Studia) | Learner profiles, account mappings, open subjects, learning images, shared originals, listening records, vocabulary gateway, login quotes and the [learning analysis archive](docs/adr/0043-learning-analysis-archive.md). Both Portals use `StudentService:Url`. [ADR-0037](docs/adr/0037-extract-studia.md) | Internal HTTP :5005 | Owns the existing `ruoyu_study_student` PostgreSQL database. |
| Quaestura | [Quaestura](https://github.com/philfanzhou/Quaestura) | Teacher Portal reads questions and tags for homework worksheets via `WorksheetCatalog:Url`. | Internal HTTP | Owns reusable question catalog data. |
| Exercita | [Exercita](https://github.com/philfanzhou/Exercita) | Homework assignments, submissions, grading and periodic check-ins. Both Portals call its internal API through `HomeworkService:Url`. | HTTP :5009 | Owns the existing Homework PostgreSQL database. |
| Identity | [SignaCore](https://github.com/philfanzhou/SignaCore) | 统一认证鉴权，JWT 签发，多种登录方式（账密/短信/微信），JWKS 发现，AppId/AppSecret 网关校验 | HTTP :5002 | PostgreSQL `ruoyu_identity` |
| StructaDoc | [StructaDoc](https://github.com/philfanzhou/StructaDoc) | 文档摄取与结构化解析：持久化 Parse Run、MinerU Cloud/Local Provider 适配、内置 LibreOffice Office→PDF 转换、规范化 Blocks/Assets/Artifacts；由外部仓库 Doctheca（原 DocLibrary，ADR-0012）经版本化 API + scoped API key 调用，原件与解析产物由其主责存储（ADR-0009）。Emenda（原 Mistake，ADR-0031）另以可选能力直接消费其专用非归档版面检测端点（`POST /api/v1/layout/detect`，scoped key + `Mistake:Layout:Enabled` 默认关闭，ADR-0023；配置键与 scoped key 不变，消费方随服务迁至 Emenda），该路由 StructaDoc 不归档任何内容；版面作业的受管 start/status 操作发布于 Emenda 的版本化机器合同 | HTTP :8080 | 自持（SQLite/PostgreSQL + 本地/S3 存储） |
| AI Tutor (optional) | [kingus188/ai-tutor](https://github.com/kingus188/ai-tutor) | Recognition, solve and [stateless student answer generation](src/user_portal/docs/Integration/ManagedTutoring.md) | Existing private or source-restricted HTTP(S) listener | Studia owns student tutoring records. Historical AI Tutor data remains separate. |
| Lexarbor | [Lexarbor](https://github.com/philfanzhou/Lexarbor) | 词库、出题与单词发音内容主责：business APIs on the internal network and SignaCore-hosted administration。教材录音已在 Lexarbor#323 删除，现由 Doctheca 提供（ADR-0021） | HTTP :5008 | PostgreSQL; `/app/data` retains configuration and Data Protection root keys |
| Doctheca | [Doctheca](https://github.com/philfanzhou/Doctheca) | 文档库、结构标注与教材录音主责（ADR-0012）；Studia 消费其始终开启的匿名内部只读 API（`/internal/v1`，公网入口必须屏蔽，仅限内网）读取有录音的文档（含无正文、仅有结构的书籍）、结构树、节点录音与限时代理播放链接（ADR-0021）；需 Doctheca ≥ v0.1.2 且内部 S3 配置完整，见[Student 教材录音](https://github.com/philfanzhou/Studia/blob/main/docs/modules/TextbookAudio.md) | HTTP :5012 | 自持（PostgreSQL `doctheca`、OpenSearch、S3） |
| Emenda | [Emenda](https://github.com/philfanzhou/Emenda) | 错题服务（原 Mistake，ADR-0031）：错题轮询采集、OpenAI 兼容 VL 分析、错题提交与审核、条目 CRUD、原始作答与错因分析；Standalone 产品模式 + per-caller API key（`X-Emenda-Api-Key`），最低版本 v0.1.1-rc.19（列表/详情按 mistake-http-v15 校验，见 [MistakeBff.HttpClients](src/ruoyu.common/docs/bff-shared/MistakeBff.HttpClients.md#lifecycle-consumer-contract-mistake-http-v15)）；门户保留错题识别、查看及审核接口，两个 Portal 经 `MistakeService:Url` + `MistakeService:ApiKey` 调用；shared originals use the ADR-0014 service identity。Optional source-backed worksheet extraction uses independent `EmendaService:*` configuration, ordered cross-photo groups/crops and generated mistake analysis and review; it does not replace the existing client or Student uploads ([contract and rollout](src/ruoyu.common/docs/bff-shared/EmendaExtraction.md)). | HTTP :5007; extraction origin is operator-configured | 自持（PostgreSQL，接管既有 `ruoyu_study_mistake` 数据库，迁移链一致）；optional extraction uses a dedicated Emenda-owned database/private bucket |

> 原基础服务 doc-converter（LibreOffice 文档转 PDF）已随 ADR-0009 废弃删除，其能力由 StructaDoc 内置转换回退覆盖。
>
> 外部仓库 `Ruoyu.Admin` 曾作为管理后台调用本仓库服务，已按 [ADR-0030](docs/adr/0030-portal-hosted-administration.md) 停用：管理功能由两个 Portal 自带的管理端提供，本仓库不再部署它、不再为它注册 SignaCore 应用，也不再保留只供它调用的 Teacher Portal `/api/admin/*` 端点。

### 已迁出的独立产品

| 项目 | 仓库 | 说明 |
|------|------|------|
| Exercita | [philfanzhou/Exercita](https://github.com/philfanzhou/Exercita) | Owns Homework source, tests, database and release images ([ADR-0035](docs/adr/0035-extract-exercita.md)). |
| Lexarbor | [philfanzhou/Lexarbor](https://github.com/philfanzhou/Lexarbor) | 原 Vocabulary 服务；已迁为通用开源产品并作为外部依赖重新部署（见「外部依赖服务」）。本仓库不再构建或拥有其数据；测试环境部署其 GHCR 官方镜像并由本仓库脚本注册 SignaCore 应用 |
| Ruoyu.Admin | [philfanzhou/Ruoyu.Admin](https://github.com/philfanzhou/Ruoyu.Admin) | 原 Admin Portal（`src/admin_portal`，ADR-0010 迁出）；已按 ADR-0030 停用，Storage Audit 上下文随之退役。本仓库不再构建、部署或为它保留专用端点 |
| Quaestura | [philfanzhou/Quaestura](https://github.com/philfanzhou/Quaestura) | 原 QuestionBank 服务（`src/services/ruoyu.questionBank`）；MIT 开源，主责 Question Catalog 上下文与题库数据。迁出前未在任何环境部署、无本仓库消费方；本仓库不再构建或部署它（ADR-0011） |
| Doctheca | [philfanzhou/Doctheca](https://github.com/philfanzhou/Doctheca) | 原 DocLibrary 服务（`src/services/ruoyu.doclibrary`，更早名 `ruoyu.docretrieval`）；MIT 开源，主责 Document Library 上下文、文档检索数据与 OpenSearch 索引；解析委托外部 StructaDoc。迁出前无本仓库入站消费方，但已在测试环境部署运行——本仓库不再构建或部署它，其数据主责、StructaDoc/OpenSearch 消费与 SignaCore 管理员 OIDC 应用随之转移（ADR-0012）；此后 Student 作为教材录音消费方接入其内部 API（ADR-0021，见「外部依赖服务」） |
| Emenda | [philfanzhou/Emenda](https://github.com/philfanzhou/Emenda) | 原 Mistake 服务（`src/services/ruoyu.mistake`）；MIT 开源（.NET 10），主责 Mistake Learning 上下文、`ruoyu_study_mistake` 数据与 `mistakes/` 对象前缀；平台以外部依赖形式重新部署（见「外部依赖服务」），本仓库不再构建或测试它；机器合同工件在 `src/ruoyu.common` 保留 vendored 消费方副本（ADR-0031） |

## 技术栈

- **后端**：.NET 10 + ASP.NET Core / gRPC
- **ORM**：EF Core 10.0 + Npgsql
- **前端**：Vue 3.5 + TypeScript + Vite
- **对象存储**：SeaweedFS（S3 兼容）
- **全文检索**：OpenSearch
- **缓存**：Redis
- **可观测性**：OpenTelemetry（Identity 服务已集成）

## 服务间依赖

```
                    Student web (:5173)       Teacher web (:5174)
                            |                         |
                      User Portal API          Teacher Portal API
                            |                         |
                            +--- downstream services -+
   ┌─────────────┐ ┌──────────┐ ┌─────────────┐ ┌──────────────┐
   │  Identity   │ │ Student  │ │   Emenda    │ │  Exercita    │
   │  (外部仓库) │ │  :5005   │ │  (外部仓库) │ │  ext :5009   │
   │  :5002      │ └────┬─────┘ │    :5007    │ └──────────────┘
   └─────────────┘      │       └───┬─────┬───┘
                        │           │     │
                        │           │     │  Emenda → Studia (shared originals)
                        │           │     │  Emenda → SeaweedFS（图片迁移/读取）
                        │           │     │  Emenda → VL Provider（视觉语言分析）
                        │           │     │  Emenda → StructaDoc（可选版面检测，ADR-0023）
                        │           │     │
                        │           │     └──► OpenAI-compatible VL Provider
                        │           │
                        │           ▼
                        │    ┌──────────────┐
                        └───►│  SeaweedFS   │
                             │  (S3 :8333)  │
                             └──────────────┘
```

**关键调用链：**
- Emenda → Student HTTP：为抽取任务持有、读取、释放学生共享原图（`emenda-jobs/{jobId}/originals`，ADR-0014 服务身份 `originals.hold`）；Emenda #23 起不再轮询采集，Student 的扫描、移除、退回回执、来源快照与交接接口已删除
- Emenda → SeaweedFS (S3)：图片迁移（uploads/ → mistakes/）、图片读取
- Emenda → VL Provider (HTTP)：视觉语言图片分析
- Emenda → StructaDoc (HTTP)：可选版面检测，专用非归档 `POST /api/v1/layout/detect`（`Mistake:Layout:Enabled` 默认关闭，ADR-0023）
- Student → SeaweedFS (S3)：图片上传/读取
- Student → Lexarbor (HTTP). All learners use the caller-scoped learning API for plans, questions, scheduling, notebooks and reporting. See [ADR-0033](docs/adr/0033-lexarbor-learner-handoff.md). Lexarbor also owns notebook photo recognition.
- Student、Teacher Portal → OpenAI 兼容 AI 服务（可选，`LoginQuoteAi`）：为各自登录页激励语生成候选
- 所有 Portal → Identity：认证校验（User Portal、Teacher Portal 已在 Phase 1 迁移到 HTTP `POST /api/auth/token`）
- User Portal → Student HTTP：图片暂存上传（StageImage）、获取预签名 URL（GetPresignedUrl）、上传记录管理；管理端调用学生档案、Account Mapping 与 Open Subjects 接口；匿名读取登录页激励语，管理端管理激励语轮换池
- User Portal 管理端 → Identity gateway：`GET /api/gateway/users/search` 与 `POST /api/gateway/users/batch`（`X-Admin-AppId` / `X-Admin-AppSecret`，PD-004）
- User Portal → Emenda HTTP（经 `MistakeService:Url` + `MistakeService:ApiKey`，ADR-0031）：获取预签名 URL（GetPresignedUrl）、错题列表
- Teacher Portal → Student HTTP: presigned image URLs and teacher assignment image promotion.
- Exercita → Student HTTP: durable cleanup of removed teacher assignment images, thumbnails and retained staging copies via `StudentService:Url`; student submission images remain separate.
- Teacher Portal → Emenda HTTP（经 `MistakeService:Url` + `MistakeService:ApiKey`）：获取预签名 URL（GetPresignedUrl）、错题列表与详情

## 基础设施

| 组件 | 端口 | 用途 |
|------|------|------|
| PostgreSQL 15 | :5432 | 主数据库 |
| Redis 8 | :6379 | 缓存 |
| SeaweedFS 4 | :8333(S3，宿主机发布) / :9333(Master) / :8888(Filer) | 对象存储；后端地址由 Consul `Oss:InternalEndpoint` 配置 |
| OpenSearch | :9200 | 全文检索（消费方为外部仓库 Doctheca，ADR-0012；本仓库仓内服务不再使用） |
| Loki 3.7 | :3100 | 日志聚合（Identity 服务经 Serilog GrafanaLoki Sink 推送；单实例部署，详见 `script/env-script/04-loki/Configuration.md`） |
| Grafana | :3000 | 日志可视化（admin/admin，自动配置 Loki 数据源） |

## 端口分配总表

| 端口 | 服务 | 协议 | 对外/内部 |
|------|------|------|-----------|
| 5002 | Identity | HTTP | 对外 |
| 8080 | StructaDoc | HTTP | 内部（外部仓库 Doctheca 专用；管理端经反向代理暴露时可对外） |
| 5004 | Teacher Portal API | HTTP | 对外 |
| 5005 | Student | HTTP | 内部（host 映射，地址由 Consul 配置） |
| 5007 | Emenda（外部仓库，原 Mistake，ADR-0031） | HTTP | 内部（host 映射，地址由 Consul `MistakeService:Url` 下发） |
| 5008 | Lexarbor（外部仓库） | HTTP | Internal business API and administration |
| 5009 | Exercita | HTTP | 内部 |
| 5012 | Doctheca API / Admin（外部仓库） | HTTP | 内部 |
| 5173 | 用户门户前端 | HTTP | 对外 |
| 5174 | 教师门户前端 | HTTP | 对外 |
| 5432 | PostgreSQL | TCP | 内部 |
| 6379 | Redis | TCP | 内部 |
| 8333 | SeaweedFS | HTTP/S3 | 宿主机发布；访问范围由防火墙/安全组控制 |
| 9200 | OpenSearch | HTTP | 内部（消费方为外部仓库 Doctheca） |
| 3100 | Loki | HTTP | 内部（防火墙对外屏蔽） |
| 3000 | Grafana | HTTP | 对外（admin/admin） |
| 9333 | SeaweedFS Master | HTTP | 内部 |
| 15443 | 独立测试Identity TLS入口（可选） | HTTPS | 固定反代5002；[配置与边界](docs/deploy-test/OIDC-TLS.md) |

## 服务间通信矩阵

| 调用方 | 被调用方 | 协议 | 端口 | 主要方法/用途 |
|--------|----------|------|------|--------------|
| User Portal API | Studia | HTTP | 5005 | Tutoring admissions, checkpoints, saved conversations and execution control. |
| User Portal API | AI Tutor (optional) | HTTP(S) | Operator configured private/restricted API | Recognition, solve and stateless SSE generation with completed context. |
| User Portal API | Identity | HTTP | 5002 | 认证（POST /api/auth/token，Phase 1 已从 gRPC 迁移）、自助改密（POST /api/profile/password） |
| User Portal API | Student (Learning) | HTTP | 5005 | StageImage, GetPresignedUrl, 上传记录管理；学生词汇计划与词库 /api/vocabulary/*（必选新词范围/持续日常设置、每日学习/复习/判分/题目发音）；教材录音目录/播放链接/字节转发 `/api/textbook-audio/*`（无计划要求；字节路由匿名，以 Doctheca token 为能力）；逐遍收听上报与日历/每日明细（[ADR-0025](docs/adr/0025-server-learning-calendar.md)）；旧 `PUT /api/textbook-audio/listening/{sessionId}` 保留；学生生词本 `/api/vocabulary/notebook*` 与 `.../students/{id}/notebook*`（actor=student，[ADR-0027](docs/adr/0027-vocabulary-notebook-and-lexarbor-submissions.md)） |
| User Portal API | Emenda（外部仓库） | HTTP | 5007 | GetPresignedUrl, GetMistakeItemList, GetMistakeItem, DeleteMistakeItem; authorized read-only AI Tutor mistake tools ([contract](src/user_portal/docs/modules/AiTutor/LearningTools.md)); caller API key `MistakeService:ApiKey`（ADR-0031） |
| AI Tutor (optional) | User Portal API | HTTP(S) | Operator configured private callback | Operation-bound, student-authorized mistake list/detail/image reads; AI Tutor configures `RUOYU_LEARNING_URL`; no business writes |
| User Portal API | Teacher Portal | HTTP | 5004 | 教师身份检查 |
| Teacher Portal API | Identity | HTTP | 5002 | 认证（POST /api/auth/token，Phase 1 已从 gRPC 迁移）、用户搜索、自助改密（POST /api/profile/password） |
| Teacher Portal API | Student (Learning) | HTTP | 5005 | GetPresignedUrl；词汇学习计划 /api/vocabulary/*（教师指派/修改/结束/释放、计划查询、词库转发；adopt 端点保留但 Teacher Portal 不再调用）；学生词汇量/记忆阶段/全部到期概览 GET /api/vocabulary/students/{id}/overview；易错词义分页与真实历史覆盖 GET .../error-prone；已掌握词与待复习词列表 GET .../words；计划进度/打卡 POST /api/vocabulary/plans/stats（先batch-get归属校验）；学生打卡日历 GET .../check-ins；学生听课文日历与逐遍明细（ADR-0025）；optional vocabulary class summary via `POST /api/vocabulary/roster/summary` (100 managed students per batch), with individual reads by default and on batch failure；学生生词本查看/加词/移除（actor=teacher，ADR-0027） |
| Teacher Portal API | Student (Management) | HTTP | 5005 | GetStudentsByIdentityAccountId, SetDefaultStudent |
| Teacher Portal API | Emenda（外部仓库） | HTTP | 5007 | GetPresignedUrl, GetMistakeItemList, GetMistakeItem, signed exam list, detail, pages and per-page annotations |
| User Portal API / Teacher Portal API | Exercita | HTTP | 5009 | 作业 BFF 透传（通用作业/打卡任务）；历史背单词引用保留但排除查询，创建端点已退役（ADR-0024） |
| Student | Lexarbor | HTTP | 5008 | Forwards learner-bound vocabulary requests with the learning key. Book and unit browsing use the catalog key. Notebook search uses the integration key. |
| Student | Doctheca（外部仓库） | HTTP | 5012 | 教材录音（ADR-0021）：`/internal/v1/documents?hasAudio=true`、`/documents/{id}/structure`、`/structure-nodes/{nodeId}/audio` 及其限时代理字节 `/content?token=`；内网匿名调用，`Doctheca:BaseUrl` |
| Student | SeaweedFS | S3 API | 8333 | 图片上传/读取 |
| Emenda（外部仓库） | Student (Learning) | HTTP | 5005 | 共享原图持有/读取/释放（`emenda-jobs/{jobId}/originals`），调用以 ADR-0014 RS256 服务身份（`originals.hold`）认证 |
| Emenda（外部仓库） | SeaweedFS | S3 API | 8333 | 图片迁移（uploads/→mistakes/）、图片读取（缩略图生成） |
| Emenda（外部仓库） | VL Provider | HTTP | — | OpenAI 兼容视觉语言图片分析（`VlAnalyzer:*` 配置注入 Emenda 容器） |
| Emenda（外部仓库） | StructaDoc（外部仓库） | HTTP | 8080 | 可选非归档版面检测：`POST /api/v1/layout/detect`（`Mistake:Layout:Enabled` 默认关闭，scoped `ruoyu-study-layout` key，ADR-0023；配置键不变，注入 Emenda 容器） |

> DocLibrary 已迁出为外部仓库 Doctheca（ADR-0012），其对 Identity / SeaweedFS / OpenSearch / StructaDoc 的调用不再属于本仓库的服务间通信，详见 Doctheca 仓库文档。

SeaweedFS 可以位于 `ruoyu-net`，也可以部署在独立服务器。Student 通过 Consul `Oss:InternalEndpoint/InternalSecure` 直连实际 S3 地址；外部仓库 Doctheca 与 Emenda（原 Mistake，ADR-0031）的 `Oss:*` 配置以注入方式提供并直连同一存储。浏览器使用 `Oss:PublicBaseUrl` 返回的公共预签名 URL。仓库内只有 User Web Nginx 代理 `/oss/`，其 SeaweedFS 上游由部署目录的 `conf/nginx.conf` 显式配置。

## 数据库清单

| 数据库名称 | 类型 | 用途 | 所属服务 |
|-----------|------|------|---------|
| `ruoyu_identity` | PostgreSQL | 用户认证数据 | Identity |
| `ruoyu_study_student` | PostgreSQL | 学生档案与上传记录 | Student |
| `ruoyu_study_mistake` | PostgreSQL | 错题数据 | Emenda（外部仓库；ADR-0031 迁出，接管原 Mistake 数据库，迁移链一致） |
| `ruoyu_study_homework` | PostgreSQL | 作业数据 | Exercita |
| `doctheca`（原 `ruoyu_study_doclibrary`） | PostgreSQL | 文档检索数据 | Doctheca（外部仓库；ADR-0012 迁出，数据库随产品更名 `doctheca`，数据主责归该仓库） |
| `ruoyu_teacher` | PostgreSQL | 教师账户数据 | Teacher Portal |
| `ruoyu_user_mcp` (recommended name) | PostgreSQL | MCP device grants | User Portal |

## 部署概览

服务均通过 Docker 容器部署。Student、Identity、Exercita、Teacher Portal API、Teacher Web、User Portal API 与基础设施可位于局域网独立宿主机，调用方通过 Consul KV、外挂 Nginx 中的局域网地址和 host 映射端口访问；仍在同一宿主机的服务可以继续通过 `ruoyu-net` 和容器名通信。User Web 可保留在公网入口侧作为统一边缘代理，将 `/teacher/` 转发到对应的局域网 Web 服务，公网 Nginx 只需访问 User Web 的 8001 端口。

部署脚本组织在 `script/` 目录下：
- `script/env-script/` — 基础设施启动（PostgreSQL、Redis、SeaweedFS、OpenSearch、Loki、Grafana、Consul），Loki 部署说明见 `script/env-script/04-loki/Configuration.md`
- `script/build-script/` — 各服务 Docker 构建scripts for the two Portals

StructaDoc 作为外部依赖以单容器部署（镜像 `ghcr.io/philfanzhou/structadoc`，`/data` 卷自持数据库与文件），部署后在其 `/admin` 配置 MinerU Provider 并为外部仓库 Doctheca（原 DocLibrary，ADR-0012）签发 scoped API key；Doctheca 通过 Consul KV 或环境变量获得 `StructaDoc:BaseUrl/ApiKey`。Emenda（原 Mistake，ADR-0031）的可选版面检测能力直接消费同一部署的专用非归档 layout 端点（ADR-0023）：`Mistake:Layout:Enabled` 默认关闭，启用需配置 `Mistake:Layout:BaseUrl` 与部署密钥中的 scoped `Mistake:Layout:ApiKey`（专用 `ruoyu-study-layout` 客户端，仅 `layout:detect`；配置键不变，注入 Emenda 容器）；关闭时零请求、既有处理不变。

Deployments upgrading from before ADR-0030 or ADR-0031 must stop the retired containers before running the current deployment script. See the [upgrade instructions](docs/deploy-test/README.md#upgrading-from-the-retired-services).

Lexarbor runs as an external container (`ghcr.io/philfanzhou/lexarbor`, port 5008) backed by its own PostgreSQL database. The deployment script requires `LEXARBOR_DATABASE_CONNECTION_STRING` from deployment secrets before stopping containers and forwards it as `ConnectionStrings__Default`. The owner-only `data/lexarbor` mount at `/app/data` retains configuration and Data Protection root keys, not the business database. SQLite installations must first complete the v0.2.0-rc.2 migration; preserve the same PostgreSQL database and root key afterward. Pin `LEXARBOR_IMAGE` to the accepted release; the default remains `:latest`, and unavailable images or failed readiness still warn without blocking other services. `register-apps.sh` registers the SignaCore `LEXARBOR` application and its exact OIDC callbacks. See [deployment and backup](docs/deploy-test/README.md#lexarbor-部署外部依赖ikkt4r).

Emenda（原 Mistake，ADR-0031）是外部产品，单容器运行（镜像 `ghcr.io/philfanzhou/emenda`，容器端口 5007），最低版本 v0.1.1-rc.19 (deployed minimum; the Portal lifecycle client now validates mistake-http-v15)。它由 Emenda 仓库的 `start.sh` 部署、升级和备份，数据库、对象存储、识别、版面检测和 Portal 学生断言等配置都在那里（[Emenda 部署](https://github.com/philfanzhou/Emenda/blob/main/docs/development/Deployment.md)）；本仓库不构建、不启动、不升级它，部署脚本只检查它是否就绪。两个 Portal 经 Consul `MistakeService:Url` 指向该容器，并以 `MISTAKE_API_KEY`（部署 secret，即 Emenda 为 Portal 配置的调用方 key）配置 `MistakeService:ApiKey`。`docs/deploy-test/scripts/register-apps.sh` 负责在 Identity 注册其 `EMENDA` 管理端应用（Confidential Code 客户端、PerApplication 受众、redirect `<origin>/admin/auth/oidc/callback`，方式与 Lexarbor 相同；测试环境可用内网 HTTP 回调，生产必须 HTTPS）。

部署顺序：基础设施 → 外部依赖服务（SignaCore、StructaDoc、Lexarbor；Emenda 由其仓库的 start.sh 先行部署）→ Studia（外部服务）→ Portal → 共部署（Doctheca）。Doctheca 不可用只影响教材录音（Student 返回 503），不阻断其他服务启动。

各服务配置详见对应项目的 `docs/development/` 目录。

## 辅助目录

| 目录 | 用途 |
|------|------|
| `script/` | 脚本集合：Docker 构建脚本（build-script/）、基础设施启动脚本（env-script/）、仓库克隆与同步脚本 |
| `tests/integration/` | .NET 集成测试基础设施、Mock 服务与 fixtures |
| `tests/e2e/` | 面向已部署生产同构测试环境的跨服务 E2E case |
| `.agent/` | Agent 共享 policy、治理设计与阶段性计划 |
