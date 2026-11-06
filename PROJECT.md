# 项目结构索引

> 本文件是仓库级项目事实索引，供 agent 快速建立全局认知。结构变化时必须同步更新本文件。

## 仓库概览

Ruoyu.Study 是一个英语学习平台，采用微服务架构，仓库内包含 3 个后端微服务（各服务协议详见子项目清单）、1 个共享类库、3 个 BFF 门户服务，以及配套的前端应用和基础设施。认证由独立仓库 `SignaCore` 提供，文档摄取与结构化解析由独立仓库 `StructaDoc` 提供（ADR-0009），管理后台由独立仓库 `Ruoyu.Admin` 提供（ADR-0010），题库与知识点管理由独立仓库 `Quaestura` 提供（ADR-0011），文档库与检索由独立仓库 `Doctheca` 提供（ADR-0012）。

## 子项目清单

### 核心微服务 (services/)

| 子项目 | 目录 | 职责 | 协议/端口 | 数据库 | 入口文件 |
|--------|------|------|-----------|--------|----------|
| Student | `src/services/ruoyu.student` | 学生档案、账户映射、开放学科、图片上传与指纹去重、图片分类（错题/作业）、上传记录生命周期管理、显式不可变来源快照、Doctheca 教材录音只读适配与字节转发（ADR-0021）、听课记录（保留历史实际时长；逐遍内容时长、日历打卡与明细，ADR-0025）、学生登录页激励语轮换池（可选 OpenAI 兼容 AI 生成候选） | HTTP :5005 | PostgreSQL `ruoyu_study_student` | `src/services/ruoyu.student/src/Host/Program.cs` |
| Mistake | `src/services/ruoyu.mistake` | 错题轮询采集、OpenAI 兼容 VL 视觉语言分析、错题提交与审核、错题条目 CRUD、练习追踪（举一反三）、审核工作流、处理日志 | HTTP :5007 | PostgreSQL `ruoyu_study_mistake` | `src/services/ruoyu.mistake/src/Host/Program.cs` |
| Homework | `src/services/ruoyu.homework` | 作业创建/查询/提交/审核评分、处理日志、周期性打卡（纯 HTTP 服务，gRPC 已移除） | HTTP :5009 | PostgreSQL `ruoyu_study_homework` | `src/services/ruoyu.homework/src/Host/Program.cs` |

### BFF 门户服务

| 子项目 | 目录 | 职责 | 后端协议/端口 | 前端端口 | 数据库 | 后端入口 |
|--------|------|------|---------------|----------|--------|----------|
| Teacher Portal | `src/teacher_portal` | 教师侧门户：认证、错题审核、学生与教师管理、作业编排、独立日常背单词设置与学生听课文日历；SignaCore 管理员管理端 `/teacher/console/`（ADR-0030：教师、错题与登录页激励语管理） | HTTP :5004 | :5174 | PostgreSQL `ruoyu_teacher` | `src/teacher_portal/backend/Program.cs` |
| Assistant Portal | `src/assistant_portal` | 助教侧门户：助教认证、错题上传/审核/查看（复用 BFF 共享库）、文档与题库上传（规划中）；SignaCore 管理员管理端 `/assistant/console/`（ADR-0030：助教与登录页激励语管理） | HTTP :5021 | :5176 | PostgreSQL `ruoyu_assistant` | `src/assistant_portal/backend/AssistantWebApi/Program.cs` |
| User Portal | `src/user_portal` | 学生用户门户：聚合前端入口，代理 Identity/Student/Mistake、教材录音学生授权、只读转发、匿名能力型字节转发、听课记录上报与日历展示、可选 AI Tutor recognize/明文 solve JSON 与学生端详细增量 chat，SSO 至教师门户；SignaCore 管理员管理端 `/console/`（独立会话，[ADR-0030](docs/adr/0030-portal-hosted-administration.md)：学生档案、关联账户、开放学科、上传记录与登录页激励语） | HTTP | :5173 | 无（纯 BFF 代理） | `src/user_portal/backend/Program.cs` |

### 共享库

> 后端共享库位于 `src/ruoyu.common/`（与各 Portal 同层级，独立于 `src/services/` 微服务目录）。前端共享组件位于 `src/ruoyu.common/frontend/shared/`，由 ruoyu.common 仓库统一承载，避免散落顶层 `src/frontend/`。

| 子项目 | 目录 | 职责 | 被依赖方 |
|--------|------|------|----------|
| ruoyu.common | `src/ruoyu.common` | 共享常量（学科/年级/分类/状态枚举）、S3 兼容对象存储服务、数据库初始化工具；同时承载前端共享组件（`frontend/shared/`） | Student、Mistake、Homework、所有 Portal |
| Ruoyu.Study.Consul.Shared | `src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared` | Consul KV 读取、本地缓存回退、配置优先级合并 | Student、Mistake、Homework、所有 Portal |
| Ruoyu.Study.MistakeBff.HttpClients | `src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients` | Mistake / Student HTTP Client（集中定义 DTO + HttpClient，避免重复）；Mistake 服务的 Student 出站调用已收拢为 Mistake 树内自有客户端（IKJFF5），本库只服务 Portal 面 | PortalAuthBff.Shared、MistakeReviewBff.Shared、MistakeUploadBff.Shared |
| Ruoyu.Study.MistakeReviewBff.Shared | `src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared` | 教师端错题审核/查看 BFF Controller + ISubjectResolver + DTO（11 端点） | teacher_portal、assistant_portal |
| Ruoyu.Study.MistakeUploadBff.Shared | `src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared` | 学生端错题上传 BFF Controller + DTO + Mappings（12 端点）；在教职 Portal 上只对登记的教职人员开放 | user_portal、teacher_portal、assistant_portal |
| Ruoyu.Study.PortalAuthBff.Shared | `src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared` | Portal 认证 / 学生 / 枚举 / SSO 公共 BFF 端点共享库 | user_portal、teacher_portal、assistant_portal |
| Ruoyu.Study.AdminConsole.Shared | `src/ruoyu.common/backend/Ruoyu.Study.AdminConsole.Shared` | Portal 管理端的 SignaCore 托管登录（`SignaCore.Client.AspNetCore`：授权码 + PKCE、服务端会话、CSRF、prepared logout）、`role=admin` 登录前校验与 `AdminConsole` 授权策略（[ADR-0030](docs/adr/0030-portal-hosted-administration.md)） | user_portal、teacher_portal、assistant_portal |
| Ruoyu.Study.LoginQuotes.Shared | `src/ruoyu.common/backend/Ruoyu.Study.LoginQuotes.Shared` | 登录页激励语轮换池：规则、可选 AI 候选生成、EF 存储与路由（ADR-0030） | student（规则与生成器）、teacher_portal、assistant_portal |
| Ruoyu.Study.Ai.Shared | `src/ruoyu.common/backend/Ruoyu.Study.Ai.Shared` | OpenAI 兼容 API 客户端、SSE 流式读取器、SensitiveDataMasker | mistake、LoginQuotes.Shared（登录页激励语候选：student、teacher_portal、assistant_portal）（原 doclibrary 已迁出为 Doctheca 并携带 vendored 副本 `Doctheca.Ai`，ADR-0012；SSE 流式读取器现无仓内消费方） |
| 前端共享组件 | `src/ruoyu.common/frontend/shared/` | 跨 Portal 重复 Vue 3 组件抽取（common/、data/、composables/、utils/），三端通过 `@shared` alias 引用 | user_portal、teacher_portal、assistant_portal |

### 外部依赖服务

| 子项目 | 仓库 | 职责 | 协议/端口 | 数据库 |
|--------|------|------|-----------|--------|
| Identity | [SignaCore](https://github.com/philfanzhou/SignaCore) | 统一认证鉴权，JWT 签发，多种登录方式（账密/短信/微信），JWKS 发现，AppId/AppSecret 网关校验 | HTTP :5002 | PostgreSQL `ruoyu_identity` |
| StructaDoc | [StructaDoc](https://github.com/philfanzhou/StructaDoc) | 文档摄取与结构化解析：持久化 Parse Run、MinerU Cloud/Local Provider 适配、内置 LibreOffice Office→PDF 转换、规范化 Blocks/Assets/Artifacts；由外部仓库 Doctheca（原 DocLibrary，ADR-0012）经版本化 API + scoped API key 调用，原件与解析产物由其主责存储（ADR-0009）。Mistake 另以可选能力直接消费其专用非归档版面检测端点（`POST /api/v1/layout/detect`，scoped key + `Mistake:Layout:Enabled` 默认关闭，ADR-0023），该路由 StructaDoc 不归档任何内容；版面作业的受管 start/status 操作以已认证 Admin 身份 additive 发布于 Mistake 版本化机器合同（[LayoutJobs](./src/services/ruoyu.mistake/docs/modules/LayoutJobs.md)） | HTTP :8080 | 自持（SQLite/PostgreSQL + 本地/S3 存储） |
| AI Tutor (optional) | [kingus188/ai-tutor](https://github.com/kingus188/ai-tutor) | 识题、解题与按学生归属的答疑会话、执行恢复和辅导记忆；[接入合同](src/user_portal/docs/Integration/AiTutorAgent.md#9-当前实现合同) | HTTP(S) 私有后端或来源受限入口；地址由部署配置 | AI Tutor 保存自身会话、原图、执行检查点及有来源的辅导记忆；Portal 无数据库；部署须两端配套 |
| Lexarbor | [Lexarbor](https://github.com/philfanzhou/Lexarbor) | 词库、出题与单词发音内容主责：公共只读 API（匿名，仅限内网开放）与 SignaCore 托管管理端。教材录音已在 Lexarbor#323 删除，现由 Doctheca 提供（ADR-0021） | HTTP :5008 | 自持（SQLite，`/app/data` 数据目录挂载） |
| Doctheca | [Doctheca](https://github.com/philfanzhou/Doctheca) | 文档库、结构标注与教材录音主责（ADR-0012）；本仓库 Student 消费其始终开启的匿名内部只读 API（`/internal/v1`，公网入口必须屏蔽，仅限内网）读取有录音的文档（含无正文、仅有结构的书籍）、结构树、节点录音与限时代理播放链接（ADR-0021）；需 Doctheca ≥ v0.1.2 且内部 S3 配置完整，见[Student 教材录音](src/services/ruoyu.student/docs/modules/TextbookAudio.md) | HTTP :5012 | 自持（PostgreSQL `doctheca`、OpenSearch、S3） |

> 原基础服务 doc-converter（LibreOffice 文档转 PDF）已随 ADR-0009 废弃删除，其能力由 StructaDoc 内置转换回退覆盖。
>
> `Ruoyu.Admin` 不是本仓库的依赖，方向相反：它作为外部消费方调用本仓库的 Identity 代理、Student、Mistake、Homework、Teacher Portal、Assistant Portal 与 SeaweedFS。清单见「服务间依赖」中的外部仓库消费方表。

### 已迁出的独立产品

| 项目 | 仓库 | 说明 |
|------|------|------|
| Lexarbor | [philfanzhou/Lexarbor](https://github.com/philfanzhou/Lexarbor) | 原 Vocabulary 服务；已迁为通用开源产品并作为外部依赖重新部署（见「外部依赖服务」）。本仓库不再构建或拥有其数据；测试环境部署其 GHCR 官方镜像并由本仓库脚本注册 SignaCore 应用 |
| Ruoyu.Admin | [philfanzhou/Ruoyu.Admin](https://github.com/philfanzhou/Ruoyu.Admin) | 原 Admin Portal（`src/admin_portal`）；MIT 开源，主责 Storage Audit 上下文与 `ruoyu_admin` 数据。本仓库不再构建或部署它，但继续为它提供 Student / Mistake / Homework / Portal HTTP 契约（ADR-0010） |
| Quaestura | [philfanzhou/Quaestura](https://github.com/philfanzhou/Quaestura) | 原 QuestionBank 服务（`src/services/ruoyu.questionBank`）；MIT 开源，主责 Question Catalog 上下文与题库数据。迁出前未在任何环境部署、无本仓库消费方；本仓库不再构建或部署它（ADR-0011） |
| Doctheca | [philfanzhou/Doctheca](https://github.com/philfanzhou/Doctheca) | 原 DocLibrary 服务（`src/services/ruoyu.doclibrary`，更早名 `ruoyu.docretrieval`）；MIT 开源，主责 Document Library 上下文、文档检索数据与 OpenSearch 索引；解析委托外部 StructaDoc。迁出前无本仓库入站消费方，但已在测试环境部署运行——本仓库不再构建或部署它，其数据主责、StructaDoc/OpenSearch 消费与 SignaCore 管理员 OIDC 应用随之转移（ADR-0012）；此后 Student 作为教材录音消费方接入其内部 API（ADR-0021，见「外部依赖服务」） |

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
                    ┌──────────────────────────────────────────────────────────────┐
                    │                    前端应用 (Vue 3)                            │
                    │      用户门户:5173   教师门户:5174   助教门户:5176             │
                    └──────┬────────────────────┬────────────────────┬─────────────┘
                           │                    │                    │
                    ┌──────▼──────┐   ┌─────────▼──────┐   ┌────────▼─────────┐
                    │ User Portal │   │ Teacher Portal │   │ Assistant Portal │
                    │    (BFF)    │   │     (BFF)      │   │      (BFF)       │
                    └──┬──┬──┬───┘   └──┬──┬──┬───────┘   └─┬──┬──┬──┬──────┘
                       │  │  │          │  │  │             │  │  │  │
          ┌────────────┘  │  └──┐    ┌──┘  │  └──┐       ┌──┘  │  │  │
          ▼               ▼     ▼    ▼     ▼     ▼       ▼     ▼  ▼  ▼
   ┌─────────────┐ ┌──────────┐ ┌──────────┐ ┌──────────────┐
   │  Identity   │ │ Student  │ │  Mistake │ │  Homework    │
   │  (外部仓库) │ │  :5005   │ │  :5007   │ │  :5009       │
   │  :5002      │ └────┬─────┘ └──┬───┬───┘ └──────────────┘
   └─────────────┘      │          │   │
                        │          │   │  Mistake → Student（轮询采集/移除图片/创建退回记录）
                        │          │   │  Mistake → SeaweedFS（图片迁移/读取）
                        │          │   │  Mistake → VL Provider（视觉语言分析）
                        │          │   │  Mistake → StructaDoc（可选版面检测，ADR-0023）
                        │          │   │
                        │          │   └──► OpenAI-compatible VL Provider
                        │          │
                        │          ▼
                        │   ┌──────────────┐
                        └──►│  SeaweedFS   │
                            │  (S3 :8333)  │
                            └──────────────┘
```

**外部仓库消费方（代码不在本仓库，但调用本仓库服务）：**

| 消费方 | 调用目标 | 用途 |
|--------|----------|------|
| Ruoyu.Admin HTTP :5020 | Identity :5002 | 认证代理、网关批量账户查询（`X-Admin-AppId` / `X-Admin-AppSecret`） |
| Ruoyu.Admin | Student :5005 | 学生管理、上传记录管理、图片预签名 URL |
| Ruoyu.Admin | Mistake :5007 | 错题管理、VL 分析手动触发、图片预签名 URL |
| Ruoyu.Admin | Homework :5009 | 完整持久引用快照（StorageReferences v1） |
| Ruoyu.Admin | Teacher Portal :5004 / Assistant Portal :5021 | 代理转发，透传调用方 Bearer，下游校验 `role=admin` |
| Ruoyu.Admin | SeaweedFS :8333 | 审计浏览（ListObjects）、僵尸清理（Delete）、迁移辅助（CopyObject），只读+有限写 |

**关键调用链：**
- Mistake → Student HTTP（轮询）：获取已分类上传记录（GetProcessingUploadRecords）、移除已处理图片（RemoveProcessedImages）、创建退回记录（CreateReturnedUploadRecord）
- Mistake → SeaweedFS (S3)：图片迁移（uploads/ → mistakes/）、图片读取
- Mistake → VL Provider (HTTP)：视觉语言图片分析
- Mistake → StructaDoc (HTTP)：可选版面检测，专用非归档 `POST /api/v1/layout/detect`（`Mistake:Layout:Enabled` 默认关闭，ADR-0023）
- Student → SeaweedFS (S3)：图片上传/读取
- Student、Teacher Portal、Assistant Portal → OpenAI 兼容 AI 服务（可选，`LoginQuoteAi`）：为各自登录页激励语生成候选
- 所有 Portal → Identity：认证校验（User Portal、Teacher Portal 已在 Phase 1 迁移到 HTTP `POST /api/auth/token`）
- User Portal → Student HTTP：图片暂存上传（StageImage）、获取预签名 URL（GetPresignedUrl）、上传记录管理；管理端调用学生档案、Account Mapping 与 Open Subjects 接口；匿名读取登录页激励语，管理端管理激励语轮换池
- User Portal 管理端 → Identity gateway：`GET /api/gateway/users/search` 与 `POST /api/gateway/users/batch`（`X-Admin-AppId` / `X-Admin-AppSecret`，PD-004）
- User Portal → Mistake HTTP：获取预签名 URL（GetPresignedUrl）、错题列表
- Teacher Portal → Student HTTP：获取预签名 URL（GetPresignedUrl）
- Teacher Portal → Mistake HTTP：获取预签名 URL（GetPresignedUrl）、错题审核（ReviewMistakeItem）
- Ruoyu.Admin（外部仓库）→ Student / Mistake / Homework / Teacher Portal / Assistant Portal / Identity / SeaweedFS：见「服务间依赖」中的外部仓库消费方表。这些端点仍由本仓库各服务主责，变更时必须把 Ruoyu.Admin 视为受影响方——它持有手写镜像 DTO，没有编译期同步
- Assistant Portal → Identity HTTP：认证 + Identity 回调（POST /api/auth/callback 返回 `roles: ["assistant"]`）
- Assistant Portal → Teacher Portal HTTP：助教-教师身份互斥校验（GET /api/auth/check-teacher）
- Assistant Portal → Mistake HTTP：业务 BFF 代理（规划）；文档上传/解析如需接入，目标为外部仓库 Doctheca（原 DocLibrary，ADR-0012）；题库管理如需接入，目标为外部仓库 Quaestura（原 QuestionBank，ADR-0011）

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
| 5007 | Mistake | HTTP | 内部（host 映射，地址由 Consul 配置） |
| 5008 | Lexarbor（外部仓库） | HTTP | 内部（/api 匿名，仅限内网开放） |
| 5009 | Homework | HTTP | 内部 |
| 5012 | Doctheca API / Admin（外部仓库） | HTTP | 内部 |
| 5020 | Ruoyu.Admin API（外部仓库） | HTTP | 对外 |
| 5021 | Assistant Portal API | HTTP | 对外 |
| 5173 | 用户门户前端 | HTTP | 对外 |
| 5174 | 教师门户前端 | HTTP | 对外 |
| 5176 | 助教门户前端 | HTTP | 对外 |
| 5432 | PostgreSQL | TCP | 内部 |
| 6379 | Redis | TCP | 内部 |
| 8333 | SeaweedFS | HTTP/S3 | 宿主机发布；访问范围由防火墙/安全组控制 |
| 9200 | OpenSearch | HTTP | 内部（消费方为外部仓库 Doctheca） |
| 3100 | Loki | HTTP | 内部（防火墙对外屏蔽） |
| 3000 | Grafana | HTTP | 对外（admin/admin） |
| 9333 | SeaweedFS Master | HTTP | 内部 |
| 15443 | 独立测试Identity TLS入口（可选） | HTTPS | 固定反代5002；[配置与边界](docs/deploy-test/OIDC-TLS.md) |
| 15444 | 独立测试Admin TLS入口（可选） | HTTPS | 固定反代5020；同上 |

## 服务间通信矩阵

| 调用方 | 被调用方 | 协议 | 端口 | 主要方法/用途 |
|--------|----------|------|------|--------------|
| User Portal API | AI Tutor (optional) | HTTP(S) | Operator configured private/restricted API | JSON 识题/解题、学生归属与可信背景、持久会话读取及续聊、SSE 答疑和执行查询/停止/恢复；不转发登录凭据 |
| User Portal API | Identity | HTTP | 5002 | 认证（POST /api/auth/token，Phase 1 已从 gRPC 迁移）、自助改密（POST /api/profile/password） |
| User Portal API | Student (Learning) | HTTP | 5005 | StageImage, GetPresignedUrl, 上传记录管理；学生词汇计划与词库 /api/vocabulary/*（必选新词范围/持续日常设置、每日学习/复习/判分/题目发音）；教材录音目录/播放链接/字节转发 `/api/textbook-audio/*`（无计划要求；字节路由匿名，以 Doctheca token 为能力）；逐遍收听上报与日历/每日明细（[ADR-0025](docs/adr/0025-server-learning-calendar.md)）；旧 `PUT /api/textbook-audio/listening/{sessionId}` 保留；学生生词本 `/api/vocabulary/notebook*` 与 `.../students/{id}/notebook*`（actor=student，[ADR-0027](docs/adr/0027-vocabulary-notebook-and-lexarbor-submissions.md)） |
| User Portal API | Mistake | HTTP | 5007 | GetPresignedUrl, GetMistakeItemList, GetMistakeItem, DeleteMistakeItem; authorized read-only AI Tutor mistake tools ([contract](src/user_portal/docs/modules/AiTutor/LearningTools.md)) |
| AI Tutor (optional) | User Portal API | HTTP(S) | Operator configured private callback | Operation-bound, student-authorized mistake list/detail/image reads; AI Tutor configures `RUOYU_LEARNING_URL`; no business writes |
| User Portal API | Teacher Portal | HTTP | 5004 | 教师身份检查 |
| Teacher Portal API | Identity | HTTP | 5002 | 认证（POST /api/auth/token，Phase 1 已从 gRPC 迁移）、用户搜索、自助改密（POST /api/profile/password） |
| Teacher Portal API | Student (Learning) | HTTP | 5005 | GetPresignedUrl；词汇学习计划 /api/vocabulary/*（教师指派/修改/结束/释放、计划查询、词库转发；adopt 端点保留但 Teacher Portal 不再调用）；学生词汇量/记忆阶段/全部到期概览 GET /api/vocabulary/students/{id}/overview；易错词义分页与真实历史覆盖 GET .../error-prone；计划进度/打卡 POST /api/vocabulary/plans/stats（先batch-get归属校验）；学生打卡日历 GET .../check-ins；学生听课文日历与逐遍明细（ADR-0025）；日常全班名单在 BFF 内逐人编排上述只读接口（最多 4 名学生并发）；学生生词本查看/加词/移除（actor=teacher，ADR-0027） |
| Teacher Portal API | Student (Management) | HTTP | 5005 | GetStudentsByIdentityAccountId, SetDefaultStudent |
| Teacher Portal API | Mistake | HTTP | 5007 | GetPresignedUrl, ReviewMistakeItem, GetPendingReviewUploads, GetMistakeItemsByUpload, GetMistakeItemList, AddMistakeItem, CompleteUploadReview, DeleteMistakeItem |
| Teacher Portal API | Homework | HTTP | 5009 | 作业 BFF 透传（通用作业/打卡任务）；历史背单词引用保留但排除查询，创建端点已退役（ADR-0024） |
| Ruoyu.Admin（外部） | Identity | HTTP | 5002 | 认证代理、批量查询账户 |
| Ruoyu.Admin（外部） | Student (Learning) | HTTP | 5005 | GetPresignedUrl, GetAllUploadRecords, GetUploadRecord, RotateUploadImage, RemoveImageFromRecord, DeleteUploadRecordAfterReview, ResetUploadRecordStatus |
| Ruoyu.Admin（外部） | Student (Learning) | HTTP | 5005 | 学生管理: ListStudents, GetStudent, CreateStudent, UpdateStudent, DeleteStudent, GetIdentityAccountsByStudentId, LinkIdentityAccountToStudent, UnlinkIdentityAccountFromStudent, GetStudentOpenSubjects, SetStudentOpenSubjects, GetAvailableSubjects |
| Ruoyu.Admin（外部） | Mistake | HTTP | 5007 | GetPresignedUrl, GetMistakeItemList, GetMistakeItem, GetMistakeItemsByUpload, UpdateMistakeItem, SubmitMistakeUpload, AnalyzeUploadRecord |
| Ruoyu.Admin（外部） | Homework | HTTP | 5009 | POST/GET /api/integrations/storage-audit/references/snapshots（完整不可变引用快照/页；旧detail offset不作全集） |
| Ruoyu.Admin（外部） | Student / Mistake | HTTP | 5005 / 5007 | StorageReferences v1完整持久引用快照与不可变页；[统一合同](./docs/integrations/StorageReferences.md) |
| Ruoyu.Admin（外部） | Assistant Portal | HTTP | 5021 | 助教端代理 |
| Ruoyu.Admin（外部） | Teacher Portal | HTTP | 5004 | 教师端代理 |
| Ruoyu.Admin（外部） | SeaweedFS | S3 API (IOssService) | 8333 | 引用观察列举(ListObjects)；StorageReferences v1的审计Delete/Copy恒拒绝 |
| Assistant Portal API | Identity | HTTP | 5002 | 认证（POST /api/auth/token）+ Identity 回调（POST /api/auth/callback）、自助改密（POST /api/profile/password） |
| Assistant Portal API | Mistake | HTTP | 5007 | 错题上传/审核/查询（规划） |
| Assistant Portal API | Teacher Portal | HTTP | 5004 | 助教-教师身份互斥校验（GET /api/auth/check-teacher） |
| Student | Lexarbor（外部仓库） | HTTP | 5008 | 词汇学习计划：词库浏览转发与范围读取（IKKT4U，`/api/vocabulary`）；题目发音 `GET /api/vocabulary/{wordId}/audio`（Lexarbor ≥ v0.1.3，需打开音频并配置 S3/上传 MP3）；内网匿名调用，ADR-0019。学生生词本 `/integration/vocabulary/search`、`/integration/meaning-submissions*`（搜索、投稿、查状态、投稿出题），Student 本地私钥签发的 RS256 服务令牌（`Lexarbor:Integration:*`，默认关闭，ADR-0027）。Learning questions use `POST /api/vocabulary/learning-question` and `POST /integration/meaning-submissions/{id}/learning-question`; Lexarbor chooses the type (requires Lexarbor `08610dd4` or later, first pre-release `v0.1.8-rc.1`; ADR-0028) |
| Student | Doctheca（外部仓库） | HTTP | 5012 | 教材录音（ADR-0021）：`/internal/v1/documents?hasAudio=true`、`/documents/{id}/structure`、`/structure-nodes/{nodeId}/audio` 及其限时代理字节 `/content?token=`；内网匿名调用，`Doctheca:BaseUrl` |
| Student | SeaweedFS | S3 API | 8333 | 图片上传/读取 |
| Mistake | Student (Learning) | HTTP | 5005 | GetProcessingUploadRecords（轮询采集）, RemoveProcessedImages（移除已处理图片）, CreateReturnedUploadRecord（退回记录） |
| Mistake | SeaweedFS | S3 API | 8333 | 图片迁移（uploads/→mistakes/）、图片读取（缩略图生成） |
| Mistake | VL Provider | HTTP | — | OpenAI 兼容视觉语言图片分析 |
| Mistake | StructaDoc（外部仓库） | HTTP | 8080 | 可选非归档版面检测：`POST /api/v1/layout/detect`（`Mistake:Layout:Enabled` 默认关闭，scoped `ruoyu-study-layout` key，ADR-0023） |

> DocLibrary 已迁出为外部仓库 Doctheca（ADR-0012），其对 Identity / SeaweedFS / OpenSearch / StructaDoc 的调用不再属于本仓库的服务间通信，详见 Doctheca 仓库文档。

SeaweedFS 可以位于 `ruoyu-net`，也可以部署在独立服务器。Student、Mistake 和 Ruoyu.Admin、Doctheca（外部仓库）通过 Consul `Oss:InternalEndpoint/InternalSecure` 直连实际 S3 地址；浏览器使用 `Oss:PublicBaseUrl` 返回的公共预签名 URL。仓库内只有 User Web Nginx 代理 `/oss/`，其 SeaweedFS 上游由部署目录的 `conf/nginx.conf` 显式配置。

## 数据库清单

| 数据库名称 | 类型 | 用途 | 所属服务 |
|-----------|------|------|---------|
| `ruoyu_identity` | PostgreSQL | 用户认证数据 | Identity |
| `ruoyu_study_student` | PostgreSQL | 学生档案与上传记录 | Student |
| `ruoyu_study_mistake` | PostgreSQL | 错题数据 | Mistake |
| `ruoyu_study_homework` | PostgreSQL | 作业数据 | Homework |
| `doctheca`（原 `ruoyu_study_doclibrary`） | PostgreSQL | 文档检索数据 | Doctheca（外部仓库；ADR-0012 迁出，数据库随产品更名 `doctheca`，数据主责归该仓库） |
| `ruoyu_teacher` | PostgreSQL | 教师账户数据 | Teacher Portal |
| `ruoyu_assistant` | PostgreSQL | 助教账户数据 | Assistant Portal |
| `ruoyu_admin` | PostgreSQL | 存储审计运行与审计记录（`OssAuditRuns` / `OssAuditRecords`） | Ruoyu.Admin（外部仓库；库由本仓库测试环境脚本供给，表结构由该服务自建） |

## 部署概览

服务均通过 Docker 容器部署。Student、Mistake、Identity、Homework、Teacher Portal API、Teacher Web、Assistant Portal API、Assistant Web、User Portal API 与基础设施可位于局域网独立宿主机，调用方通过 Consul KV、外挂 Nginx 中的局域网地址和 host 映射端口访问；仍在同一宿主机的服务可以继续通过 `ruoyu-net` 和容器名通信。User Web 可保留在公网入口侧作为统一边缘代理，将 `/teacher/` 和 `/assistant/` 转发到对应的局域网 Web 服务，公网 Nginx 只需访问 User Web 的 8001 端口。

部署脚本组织在 `script/` 目录下：
- `script/env-script/` — 基础设施启动（PostgreSQL、Redis、SeaweedFS、OpenSearch、Loki、Grafana、Consul），Loki 部署说明见 `script/env-script/04-loki/Configuration.md`
- `script/build-script/` — 各服务 Docker 构建脚本（Dockerfile 已移至各项目 `deploy/` 目录）

StructaDoc 作为外部依赖以单容器部署（镜像 `ghcr.io/philfanzhou/structadoc`，`/data` 卷自持数据库与文件），部署后在其 `/admin` 配置 MinerU Provider 并为外部仓库 Doctheca（原 DocLibrary，ADR-0012）签发 scoped API key；Doctheca 通过 Consul KV 或环境变量获得 `StructaDoc:BaseUrl/ApiKey`。Mistake 的可选版面检测能力直接消费同一部署的专用非归档 layout 端点（ADR-0023）：`Mistake:Layout:Enabled` 默认关闭，启用需配置 `Mistake:Layout:BaseUrl` 与部署密钥中的 scoped `Mistake:Layout:ApiKey`（专用 `ruoyu-study-layout` 客户端，仅 `layout:detect`）；关闭时零请求、既有处理不变。

Ruoyu.Admin 作为外部消费方以单容器部署（镜像由该仓库 CI 发布到 GHCR：`ghcr.io/philfanzhou/ruoyu.admin`，tag `X.Y.Z-rc.N` 为测试版、`X.Y.Z` 为正式版并同时移动 `X.Y` 与 `latest`；容器名 `ruoyu-admin`，宿主机端口 5020 → 容器 5020）。本仓库不构建该镜像；`docs/deploy-test/scripts/rebuild-and-test.sh` 默认拉取 `:latest` 并启动它（`RUOYU_ADMIN_IMAGE` 可固定版本），镜像不可用时降级为警告并跳过；`docs/deploy-test/scripts/register-apps.sh` 仍负责在 Identity 注册其 `ADMIN` 应用并签发 `IDENTITY_APP_ID_ADMIN` / `IDENTITY_APP_SECRET_ADMIN`。

Lexarbor 作为外部依赖以单容器部署（镜像 `ghcr.io/philfanzhou/lexarbor`；容器名 `lexarbor`，宿主机端口 5008 → 容器 5008，`/app/data` 绑定挂载自持 SQLite 与 Data Protection 根密钥）。本仓库不构建该镜像；`docs/deploy-test/scripts/rebuild-and-test.sh` 默认拉取 `:latest` 并启动它（`LEXARBOR_IMAGE` 可固定版本），镜像不可用或健康检查失败时降级为警告，不阻断其他服务；`docs/deploy-test/scripts/register-apps.sh` 负责在 Identity 注册其 `LEXARBOR` 应用（Confidential Code 客户端、PerApplication 受众）并签发 `IDENTITY_APP_ID_LEXARBOR` / `IDENTITY_APP_SECRET_LEXARBOR`。首次部署后由 SignaCore 引导管理员登录其管理端导入词书；生产部署必须使用 HTTPS 回调（见 `docs/deploy-test/README.md`）。

部署顺序：基础设施 → 外部依赖服务（SignaCore、StructaDoc、Lexarbor）→ 微服务 → Portal → 外部消费方/共部署（Ruoyu.Admin、Doctheca）。Doctheca 不可用只影响教材录音（Student 返回 503），不阻断其他服务启动。

各服务配置详见对应项目的 `docs/development/` 目录。

## 辅助目录

| 目录 | 用途 |
|------|------|
| `script/` | 脚本集合：Docker 构建脚本（build-script/）、基础设施启动脚本（env-script/）、仓库克隆与同步脚本 |
| `tests/integration/` | .NET 集成测试基础设施、Mock 服务与 fixtures |
| `tests/e2e/` | 面向已部署生产同构测试环境的跨服务 E2E case |
| `.agent/` | Agent 共享 policy、治理设计与阶段性计划 |
