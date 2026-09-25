# 项目结构索引

> 本文件是仓库级项目事实索引，供 agent 快速建立全局认知。结构变化时必须同步更新本文件。

## 仓库概览

Ruoyu.Study 是一个英语学习平台，采用微服务架构，仓库内包含 5 个后端微服务（各服务协议详见子项目清单）、1 个共享类库、3 个 BFF 门户服务，以及配套的前端应用和基础设施。认证由独立仓库 `SignaCore` 提供，文档摄取与结构化解析由独立仓库 `StructaDoc` 提供（ADR-0009），管理后台由独立仓库 `Ruoyu.Admin` 提供（ADR-0010）。

## 子项目清单

### 核心微服务 (services/)

| 子项目 | 目录 | 职责 | 协议/端口 | 数据库 | 入口文件 |
|--------|------|------|-----------|--------|----------|
| Student | `src/services/ruoyu.student` | 学生档案、账户映射、开放学科、图片上传与指纹去重、图片分类（错题/作业）、上传记录生命周期管理 | HTTP :5005 | PostgreSQL `ruoyu_study_student` | `src/services/ruoyu.student/src/Host/Program.cs` |
| Mistake | `src/services/ruoyu.mistake` | 错题轮询采集、OpenAI 兼容 VL 视觉语言分析、错题提交与审核、错题条目 CRUD、练习追踪（举一反三）、审核工作流、处理日志 | HTTP :5007 | PostgreSQL `ruoyu_study_mistake` | `src/services/ruoyu.mistake/src/Host/Program.cs` |
| Homework | `src/services/ruoyu.homework` | 作业创建/查询/提交/审核评分、处理日志、周期性打卡（纯 HTTP 服务，gRPC 已移除） | HTTP :5009 | PostgreSQL `ruoyu_study_homework` | `src/services/ruoyu.homework/src/Host/Program.cs` |
| QuestionBank | `src/services/ruoyu.questionBank` | 题目管理、知识点管理（层级结构）、题目-知识点关联；含 Vue 3 管理前端（`src/services/ruoyu.questionBank/frontend/`，与后端同目录，部署时单 docker 集成） | HTTP :5007（API + WebUI） | PostgreSQL `ruoyu_study_questionbank` | `src/services/ruoyu.questionBank/src/Host/Program.cs` |
| DocLibrary | `src/services/ruoyu.doclibrary` | 文档上传、管理与精确搜索；解析委托外部 StructaDoc 服务并同步 Blocks/Markdown/Assets 到本地（ADR-0009）；自托管 Vue 管理端使用 Identity `role=admin` 认证（纯 HTTP，gRPC 已移除） | HTTP :5012 | PostgreSQL `ruoyu_study_doclibrary` | `src/services/ruoyu.doclibrary/src/Host/Program.cs` |

### BFF 门户服务

| 子项目 | 目录 | 职责 | 后端协议/端口 | 前端端口 | 数据库 | 后端入口 |
|--------|------|------|---------------|----------|--------|----------|
| Teacher Portal | `src/teacher_portal` | 教师侧门户：认证、错题审核、学生与教师管理 | HTTP :5004 | :5174 | PostgreSQL `ruoyu_teacher` | `src/teacher_portal/backend/Program.cs` |
| Assistant Portal | `src/assistant_portal` | 助教侧门户：助教认证、错题上传/审核/查看（复用 BFF 共享库）、文档与题库上传（规划中） | HTTP :5021 | :5176 | PostgreSQL `ruoyu_assistant` | `src/assistant_portal/backend/AssistantWebApi/Program.cs` |
| User Portal | `src/user_portal` | 学生用户门户：聚合前端入口，代理 Identity/Student/Mistake，SSO 至教师门户 | HTTP | :5173 | 无（纯 BFF 代理） | `src/user_portal/backend/Program.cs` |

### 共享库

> 后端共享库位于 `src/ruoyu.common/`（与各 Portal 同层级，独立于 `src/services/` 微服务目录）。前端共享组件位于 `src/ruoyu.common/frontend/shared/`，由 ruoyu.common 仓库统一承载，避免散落顶层 `src/frontend/`。

| 子项目 | 目录 | 职责 | 被依赖方 |
|--------|------|------|----------|
| ruoyu.common | `src/ruoyu.common` | 共享常量（学科/年级/分类/状态枚举）、S3 兼容对象存储服务、数据库初始化工具；同时承载前端共享组件（`frontend/shared/`） | Student、Mistake、Homework、DocLibrary、所有 Portal |
| Ruoyu.Study.Consul.Shared | `src/ruoyu.common/backend/Ruoyu.Study.Consul.Shared` | Consul KV 读取、本地缓存回退、配置优先级合并 | Student、Mistake、Homework、DocLibrary、所有 Portal |
| Ruoyu.Study.MistakeBff.HttpClients | `src/ruoyu.common/backend/Ruoyu.Study.MistakeBff.HttpClients` | Mistake / Student HTTP Client（集中定义 DTO + HttpClient，避免重复） | MistakeReviewBff.Shared、MistakeUploadBff.Shared |
| Ruoyu.Study.MistakeReviewBff.Shared | `src/ruoyu.common/backend/Ruoyu.Study.MistakeReviewBff.Shared` | 教师端错题审核/查看 BFF Controller + ISubjectResolver + DTO（11 端点） | teacher_portal、assistant_portal |
| Ruoyu.Study.MistakeUploadBff.Shared | `src/ruoyu.common/backend/Ruoyu.Study.MistakeUploadBff.Shared` | 学生端错题上传 BFF Controller + DTO + Mappings（12 端点） | user_portal、assistant_portal |
| Ruoyu.Study.PortalAuthBff.Shared | `src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared` | Portal 认证 / 学生 / 枚举 / SSO 公共 BFF 端点共享库 | user_portal、teacher_portal、assistant_portal |
| Ruoyu.Study.Ai.Shared | `src/ruoyu.common/backend/Ruoyu.Study.Ai.Shared` | OpenAI 兼容 API 客户端、SSE 流式读取器、SensitiveDataMasker | doclibrary、mistake |
| 前端共享组件 | `src/ruoyu.common/frontend/shared/` | 跨 Portal 重复 Vue 3 组件抽取（common/、data/、composables/、utils/），三端通过 `@shared` alias 引用 | user_portal、teacher_portal、assistant_portal |

### 外部依赖服务

| 子项目 | 仓库 | 职责 | 协议/端口 | 数据库 |
|--------|------|------|-----------|--------|
| Identity | [SignaCore](https://github.com/philfanzhou/SignaCore) | 统一认证鉴权，JWT 签发，多种登录方式（账密/短信/微信），JWKS 发现，AppId/AppSecret 网关校验 | HTTP :5002 | PostgreSQL `ruoyu_identity` |
| StructaDoc | [StructaDoc](https://github.com/philfanzhou/StructaDoc) | 文档摄取与结构化解析：持久化 Parse Run、MinerU Cloud/Local Provider 适配、内置 LibreOffice Office→PDF 转换、规范化 Blocks/Assets/Artifacts；DocLibrary 经版本化 API + scoped API key 调用，原件与解析产物由其主责存储（ADR-0009） | HTTP :8080 | 自持（SQLite/PostgreSQL + 本地/S3 存储） |

> 原基础服务 doc-converter（LibreOffice 文档转 PDF）已随 ADR-0009 废弃删除，其能力由 StructaDoc 内置转换回退覆盖。
>
> `Ruoyu.Admin` 不是本仓库的依赖，方向相反：它作为外部消费方调用本仓库的 Identity 代理、Student、Mistake、Homework、Teacher Portal、Assistant Portal 与 SeaweedFS。清单见「服务间依赖」中的外部仓库消费方表。

### 已迁出的独立产品

| 项目 | 仓库 | 说明 |
|------|------|------|
| Lexarbor | [philfanzhou/Lexarbor](https://github.com/philfanzhou/Lexarbor) | 原 Vocabulary 服务；已迁为通用开源产品，本仓库不再构建、部署或拥有其数据 |
| Ruoyu.Admin | [philfanzhou/Ruoyu.Admin](https://github.com/philfanzhou/Ruoyu.Admin) | 原 Admin Portal（`src/admin_portal`）；MIT 开源，主责 Storage Audit 上下文与 `ruoyu_admin` 数据。本仓库不再构建或部署它，但继续为它提供 Student / Mistake / Homework / Portal HTTP 契约（ADR-0010） |

## 技术栈

- **后端**：.NET 8 + ASP.NET Core / gRPC
- **ORM**：EF Core 8.0 + Npgsql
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
                        │          │   │
                        │          │   └──► OpenAI-compatible VL Provider
                        │          │
                        │          ▼
                        │   ┌──────────────┐
                        └──►│  SeaweedFS   │
                            │  (S3 :8333)  │
                            └──────────────┘
                                   ▲
          ┌────────────────────────┼────────────────┐
          │                                         │
    ┌──────┴─────────┐                       ┌──────┴───────┐
    │  DocLibrary    │                       │ QuestionBank │
    │  :5012         │                       │ HTTP :5007   │
    └──┬─────────┬───┘                       └───────┬──────┘
       │         │                                   │
       │   ┌─────┴───────┐                     ┌─────┴───────┐
       │   │ OpenSearch  │                     │  SeaweedFS  │
       │   └─────────────┘                     │  (S3 :8333) │
  ┌────┴───────────────┐                       └─────────────┘
  │ StructaDoc (外部)   │
  │ HTTP :8080         │
  └────────────────────┘
```

**外部仓库消费方（代码不在本仓库，但调用本仓库服务）：**

| 消费方 | 调用目标 | 用途 |
|--------|----------|------|
| Ruoyu.Admin HTTP :5020 | Identity :5002 | 认证代理、网关批量账户查询（`X-Admin-AppId` / `X-Admin-AppSecret`） |
| Ruoyu.Admin | Student :5005 | 学生管理、上传记录管理、图片预签名 URL |
| Ruoyu.Admin | Mistake :5007 | 错题管理、VL 分析手动触发、图片预签名 URL |
| Ruoyu.Admin | Homework :5009 | 图片引用聚合（Storage Audit 判定依据） |
| Ruoyu.Admin | Teacher Portal :5004 / Assistant Portal :5021 | 代理转发，透传调用方 Bearer，下游校验 `role=admin` |
| Ruoyu.Admin | SeaweedFS :8333 | 审计浏览（ListObjects）、僵尸清理（Delete）、迁移辅助（CopyObject），只读+有限写 |

**关键调用链：**
- Mistake → Student HTTP（轮询）：获取已分类上传记录（GetProcessingUploadRecords）、移除已处理图片（RemoveProcessedImages）、创建退回记录（CreateReturnedUploadRecord）
- Mistake → SeaweedFS (S3)：图片迁移（uploads/ → mistakes/）、图片读取
- Mistake → VL Provider (HTTP)：视觉语言图片分析
- Student → SeaweedFS (S3)：图片上传/读取
- 所有 Portal → Identity：认证校验（User Portal、Teacher Portal 已在 Phase 1 迁移到 HTTP `POST /api/auth/token`）
- User Portal → Student HTTP：图片暂存上传（StageImage）、获取预签名 URL（GetPresignedUrl）、上传记录管理
- User Portal → Mistake HTTP：获取预签名 URL（GetPresignedUrl）、错题列表
- Teacher Portal → Student HTTP：获取预签名 URL（GetPresignedUrl）
- Teacher Portal → Mistake HTTP：获取预签名 URL（GetPresignedUrl）、错题审核（ReviewMistakeItem）
- Ruoyu.Admin（外部仓库）→ Student / Mistake / Homework / Teacher Portal / Assistant Portal / Identity / SeaweedFS：见「服务间依赖」中的外部仓库消费方表。这些端点仍由本仓库各服务主责，变更时必须把 Ruoyu.Admin 视为受影响方——它持有手写镜像 DTO，没有编译期同步
- Assistant Portal → Identity HTTP：认证 + Identity 回调（POST /api/auth/callback 返回 `roles: ["assistant"]`）
- Assistant Portal → Teacher Portal HTTP：助教-教师身份互斥校验（GET /api/auth/check-teacher）
- Assistant Portal → Mistake HTTP / DocLibrary HTTP / QuestionBank HTTP：业务 BFF 代理（规划）
- DocLibrary → Identity HTTP/OIDC：管理员密码登录、Token刷新/撤销、OIDC discovery/JWKS 校验
- DocLibrary → OpenSearch：全文检索（精确搜索 + 块索引）
- DocLibrary → StructaDoc (HTTP)：文档上传、Parse Run 创建/轮询、Blocks/Markdown/Assets 同步、解析图片代理读取、删除（ADR-0009）
- DocLibrary → SeaweedFS (S3)：存量文档与解析产物的只读兼容和删除清理（新数据由 StructaDoc 主责存储）

## 基础设施

| 组件 | 端口 | 用途 |
|------|------|------|
| PostgreSQL 15 | :5432 | 主数据库 |
| Redis 8 | :6379 | 缓存 |
| SeaweedFS 4 | :8333(S3，宿主机发布) / :9333(Master) / :8888(Filer) | 对象存储；后端地址由 Consul `Oss:InternalEndpoint` 配置 |
| OpenSearch | :9200 | 全文检索 |
| Loki 3.7 | :3100 | 日志聚合（Identity 服务经 Serilog GrafanaLoki Sink 推送；单实例部署，详见 `script/env-script/04-loki/Configuration.md`） |
| Grafana | :3000 | 日志可视化（admin/admin，自动配置 Loki 数据源） |

## 端口分配总表

| 端口 | 服务 | 协议 | 对外/内部 |
|------|------|------|-----------|
| 5002 | Identity | HTTP | 对外 |
| 8080 | StructaDoc | HTTP | 内部（DocLibrary 专用；管理端经反向代理暴露时可对外） |
| 5004 | Teacher Portal API | HTTP | 对外 |
| 5007 | QuestionBank | HTTP | 内部 |
| 5005 | Student | HTTP | 内部（host 映射，地址由 Consul 配置） |
| 5007 | Mistake | HTTP | 内部（host 映射，地址由 Consul 配置） |
| 5009 | Homework | HTTP | 内部 |
| 5012 | DocLibrary API / Admin | HTTP | 内部 |
| 5020 | Ruoyu.Admin API（外部仓库） | HTTP | 对外 |
| 5021 | Assistant Portal API | HTTP | 对外 |
| 5173 | 用户门户前端 | HTTP | 对外 |
| 5174 | 教师门户前端 | HTTP | 对外 |
| 5176 | 助教门户前端 | HTTP | 对外 |
| 5432 | PostgreSQL | TCP | 内部 |
| 6379 | Redis | TCP | 内部 |
| 8333 | SeaweedFS | HTTP/S3 | 宿主机发布；访问范围由防火墙/安全组控制 |
| 9200 | OpenSearch | HTTP | 内部 |
| 3100 | Loki | HTTP | 内部（防火墙对外屏蔽） |
| 3000 | Grafana | HTTP | 对外（admin/admin） |
| 9333 | SeaweedFS Master | HTTP | 内部 |

## 服务间通信矩阵

| 调用方 | 被调用方 | 协议 | 端口 | 主要方法/用途 |
|--------|----------|------|------|--------------|
| User Portal API | Identity | HTTP | 5002 | 认证（POST /api/auth/token，Phase 1 已从 gRPC 迁移） |
| User Portal API | Student (Learning) | HTTP | 5005 | StageImage, GetPresignedUrl, 上传记录管理 |
| User Portal API | Mistake | HTTP | 5007 | GetPresignedUrl, GetMistakeItemList, DeleteMistakeItem |
| User Portal API | Teacher Portal | HTTP | 5004 | 教师身份检查 |
| Teacher Portal API | Identity | HTTP | 5002 | 认证（POST /api/auth/token，Phase 1 已从 gRPC 迁移）、用户搜索 |
| Teacher Portal API | Student (Learning) | HTTP | 5005 | GetPresignedUrl |
| Teacher Portal API | Student (Management) | HTTP | 5005 | GetStudentsByIdentityAccountId, SetDefaultStudent |
| Teacher Portal API | Mistake | HTTP | 5007 | GetPresignedUrl, ReviewMistakeItem, GetPendingReviewUploads, GetMistakeItemsByUpload, GetMistakeItemList, AddMistakeItem, CompleteUploadReview, DeleteMistakeItem |
| Ruoyu.Admin（外部） | Identity | HTTP | 5002 | 认证代理、批量查询账户 |
| Ruoyu.Admin（外部） | Student (Learning) | HTTP | 5005 | GetPresignedUrl, GetAllUploadRecords, GetUploadRecord, RotateUploadImage, RemoveImageFromRecord, DeleteUploadRecordAfterReview, ResetUploadRecordStatus |
| Ruoyu.Admin（外部） | Student (Learning) | HTTP | 5005 | 学生管理: ListStudents, GetStudent, CreateStudent, UpdateStudent, DeleteStudent, GetIdentityAccountsByStudentId, LinkIdentityAccountToStudent, UnlinkIdentityAccountFromStudent, GetStudentOpenSubjects, SetStudentOpenSubjects, GetAvailableSubjects |
| Ruoyu.Admin（外部） | Mistake | HTTP | 5007 | GetPresignedUrl, GetMistakeItemList, GetMistakeItem, GetMistakeItemsByUpload, UpdateMistakeItem, SubmitMistakeUpload, AnalyzeUploadRecord |
| Ruoyu.Admin（外部） | Homework | HTTP | 5009 | GET /api/admin/storage/image-references（分页聚合图片引用路径，Storage Audit 判定依据） |
| Ruoyu.Admin（外部） | Assistant Portal | HTTP | 5021 | 助教端代理 |
| Ruoyu.Admin（外部） | Teacher Portal | HTTP | 5004 | 教师端代理 |
| Ruoyu.Admin（外部） | SeaweedFS | S3 API (IOssService) | 8333 | 审计浏览(ListObjects)、僵尸清理(Delete)、迁移辅助(CopyObject)，权限只读+有限写 |
| Assistant Portal API | Identity | HTTP | 5002 | 认证（POST /api/auth/token）+ Identity 回调（POST /api/auth/callback） |
| Assistant Portal API | Mistake | HTTP | 5007 | 错题上传/审核/查询（规划） |
| Assistant Portal API | DocLibrary | HTTP | 5012 | 文档上传/解析（规划） |
| Assistant Portal API | QuestionBank | HTTP | 5007 | 题库管理（规划） |
| Assistant Portal API | Teacher Portal | HTTP | 5004 | 助教-教师身份互斥校验（GET /api/auth/check-teacher） |
| Student | SeaweedFS | S3 API | 8333 | 图片上传/读取 |
| Mistake | Student (Learning) | HTTP | 5005 | GetProcessingUploadRecords（轮询采集）, RemoveProcessedImages（移除已处理图片）, CreateReturnedUploadRecord（退回记录） |
| Mistake | SeaweedFS | S3 API | 8333 | 图片迁移（uploads/→mistakes/）、图片读取（缩略图生成） |
| Mistake | VL Provider | HTTP | — | OpenAI 兼容视觉语言图片分析 |
| QuestionBank | SeaweedFS | S3 API | 8333 | 题目图片存储 |
| DocLibrary | Identity | HTTP/OIDC | 5002 | 管理员登录、Token刷新/撤销、OIDC discovery/JWKS |
| DocLibrary | SeaweedFS | S3 API | 8333 | 存量对象只读兼容与删除清理（新原件/产物不再写入） |
| DocLibrary | OpenSearch | HTTP | 9200 | 精确搜索 + 块索引 |
| DocLibrary | StructaDoc | HTTP | 8080 | 文档上传（POST /api/v1/documents）、Parse Run 创建/轮询、Blocks/Markdown/Assets 同步与图片代理、文档/Run 删除；ApiKey 认证 |

SeaweedFS 可以位于 `ruoyu-net`，也可以部署在独立服务器。Student、Mistake、QuestionBank、DocLibrary 和 Ruoyu.Admin（外部仓库）通过 Consul `Oss:InternalEndpoint/InternalSecure` 直连实际 S3 地址；浏览器使用 `Oss:PublicBaseUrl` 返回的公共预签名 URL。仓库内只有 User Web Nginx 代理 `/oss/`，其 SeaweedFS 上游由部署目录的 `conf/nginx.conf` 显式配置。

## 数据库清单

| 数据库名称 | 类型 | 用途 | 所属服务 |
|-----------|------|------|---------|
| `ruoyu_identity` | PostgreSQL | 用户认证数据 | Identity |
| `ruoyu_study_student` | PostgreSQL | 学生档案与上传记录 | Student |
| `ruoyu_study_mistake` | PostgreSQL | 错题数据 | Mistake |
| `ruoyu_study_homework` | PostgreSQL | 作业数据 | Homework |
| `ruoyu_study_questionbank` | PostgreSQL | 题库数据 | QuestionBank |
| `ruoyu_study_doclibrary` | PostgreSQL | 文档检索数据 | DocLibrary |
| `ruoyu_teacher` | PostgreSQL | 教师账户数据 | Teacher Portal |
| `ruoyu_assistant` | PostgreSQL | 助教账户数据 | Assistant Portal |
| `ruoyu_admin` | PostgreSQL | 存储审计运行与审计记录（`OssAuditRuns` / `OssAuditRecords`） | Ruoyu.Admin（外部仓库；库由本仓库测试环境脚本供给，表结构由该服务自建） |

## 部署概览

服务均通过 Docker 容器部署。Student、Mistake、Identity、Homework、DocLibrary、Teacher Portal API、Teacher Web、Assistant Portal API、Assistant Web、User Portal API 与基础设施可位于局域网独立宿主机，调用方通过 Consul KV、外挂 Nginx 中的局域网地址和 host 映射端口访问；仍在同一宿主机的服务可以继续通过 `ruoyu-net` 和容器名通信。User Web 可保留在公网入口侧作为统一边缘代理，将 `/teacher/` 和 `/assistant/` 转发到对应的局域网 Web 服务，公网 Nginx 只需访问 User Web 的 8001 端口。

部署脚本组织在 `script/` 目录下：
- `script/env-script/` — 基础设施启动（PostgreSQL、Redis、SeaweedFS、OpenSearch、Loki、Grafana、Consul），Loki 部署说明见 `script/env-script/04-loki/Configuration.md`
- `script/build-script/` — 各服务 Docker 构建脚本（Dockerfile 已移至各项目 `deploy/` 目录）

StructaDoc 作为外部依赖以单容器部署（镜像 `ghcr.io/philfanzhou/structadoc`，`/data` 卷自持数据库与文件），部署后在其 `/admin` 配置 MinerU Provider 并为 DocLibrary 签发 scoped API key；DocLibrary 通过 Consul KV 或环境变量获得 `StructaDoc:BaseUrl/ApiKey`。

Ruoyu.Admin 作为外部消费方以单容器部署（镜像由该仓库 CI 发布到 GHCR：`ghcr.io/philfanzhou/ruoyu.admin`，tag `X.Y.Z-rc.N` 为测试版、`X.Y.Z` 为正式版并同时移动 `X.Y` 与 `latest`；容器名 `ruoyu-admin`，宿主机端口 5020 → 容器 5020）。本仓库不构建该镜像；`docs/deploy-test/scripts/rebuild-and-test.sh` 默认拉取 `:latest` 并启动它（`RUOYU_ADMIN_IMAGE` 可固定版本），镜像不可用时降级为警告并跳过；`docs/deploy-test/scripts/register-apps.sh` 仍负责在 Identity 注册其 `ADMIN` 应用并签发 `IDENTITY_APP_ID_ADMIN` / `IDENTITY_APP_SECRET_ADMIN`。

部署顺序：基础设施 → 外部依赖服务（SignaCore、StructaDoc）→ 微服务 → Portal → 外部消费方（Ruoyu.Admin）。

各服务配置详见对应项目的 `docs/development/` 目录。

## 辅助目录

| 目录 | 用途 |
|------|------|
| `script/` | 脚本集合：Docker 构建脚本（build-script/）、基础设施启动脚本（env-script/）、仓库克隆与同步脚本 |
| `tests/integration/` | .NET 集成测试基础设施、Mock 服务与 fixtures |
| `tests/e2e/` | 面向已部署生产同构测试环境的跨服务 E2E case |
| `.agent/` | Agent 共享 policy、治理设计与阶段性计划 |
