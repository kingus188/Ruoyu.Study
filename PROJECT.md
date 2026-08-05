# 项目结构索引

> 本文件是仓库级项目事实索引，供 agent 快速建立全局认知。结构变化时必须同步更新本文件。

## 仓库概览

Ruoyu.Study 是一个英语学习平台，采用微服务架构，仓库内包含 6 个后端微服务（各服务协议详见子项目清单）、1 个共享类库、4 个 BFF 门户服务，以及配套的前端应用和基础设施。认证由独立仓库 `QuantumZhou.Identity` 提供。

## 子项目清单

### 核心微服务 (services/)

| 子项目 | 目录 | 职责 | 协议/端口 | 数据库 | 入口文件 |
|--------|------|------|-----------|--------|----------|
| Student | `src/services/ruoyu.student` | 学生档案、账户映射、开放学科、图片上传与指纹去重、图片分类（错题/作业）、上传记录生命周期管理 | HTTP :5005 | PostgreSQL `ruoyu_study_student` | `src/services/ruoyu.student/src/Host/Program.cs` |
| Mistake | `src/services/ruoyu.mistake` | 错题轮询采集、OpenAI 兼容 VL 视觉语言分析、错题提交与审核、错题条目 CRUD、练习追踪（举一反三）、审核工作流、处理日志 | HTTP :5007 | PostgreSQL `ruoyu_study_mistake` | `src/services/ruoyu.mistake/src/Host/Program.cs` |
| Homework | `src/services/ruoyu.homework` | 作业创建/查询/提交/审核评分、处理日志、周期性打卡（纯 HTTP 服务，gRPC 已移除） | HTTP :5009 | PostgreSQL `ruoyu_study_homework` | `src/services/ruoyu.homework/src/Host/Program.cs` |
| QuestionBank | `src/services/ruoyu.questionBank` | 题目管理、知识点管理（层级结构）、题目-知识点关联；含 Vue 3 管理前端（`src/services/ruoyu.questionBank/frontend/`，与后端同目录，部署时单 docker 集成） | HTTP :5007（API + WebUI） | PostgreSQL `ruoyu_study_questionbank` | `src/services/ruoyu.questionBank/src/Host/Program.cs` |
| Vocabulary | `src/services/ruoyu.vocabulary` | 词汇管理、词汇书管理、词义管理；含 300 词启动词书、自托管 Vue 管理端和 Identity 管理员认证 | HTTP :5008（API + WebUI） | SQLite `data/vocabulary.db` | `src/services/ruoyu.vocabulary/src/Host/Program.cs` |
| DocLibrary | `src/services/ruoyu.doclibrary` | 文档上传、解析、管理与精确搜索；自托管 Vue 管理端使用 Identity `role=admin` 认证（纯 HTTP，gRPC 已移除） | HTTP :5012 | PostgreSQL `ruoyu_study_doclibrary` | `src/services/ruoyu.doclibrary/src/Host/Program.cs` |

### BFF 门户服务

| 子项目 | 目录 | 职责 | 后端协议/端口 | 前端端口 | 数据库 | 后端入口 |
|--------|------|------|---------------|----------|--------|----------|
| Teacher Portal | `src/teacher_portal` | 教师侧门户：认证、错题审核、学生与教师管理 | HTTP :5004 | :5174 | PostgreSQL `ruoyu_teacher` | `src/teacher_portal/backend/Program.cs` |
| Assistant Portal | `src/assistant_portal` | 助教侧门户：助教认证、错题上传/审核/查看（复用 BFF 共享库）、文档与题库上传（规划中） | HTTP :5021 | :5176 | PostgreSQL `ruoyu_assistant` | `src/assistant_portal/backend/AssistantWebApi/Program.cs` |
| Admin Portal | `src/admin_portal` | 管理后台：学生管理、上传记录审核、错题管理、OSS 审计 | HTTP :5020 | :5175 | PostgreSQL `ruoyu_study_admin` | `src/admin_portal/backend/Program.cs` |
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

### 基础服务 (foundation/)

无业务逻辑的独立工具服务，不带 ruoyu 前缀，独立构建/部署，不进入 `script/build-script/` 流程。

| 子项目 | 目录 | 职责 | 协议/端口 | 技术栈 | 入口文件 |
|--------|------|------|-----------|--------|----------|
| doc-converter | `src/foundation/doc-converter` | 文档转 PDF（Word/Excel/PPT → PDF），LibreOffice headless 封装 | HTTP :5050 | Python 3.11 + FastAPI + Uvicorn | `src/foundation/doc-converter/app/main.py` |

### 外部依赖服务

| 子项目 | 仓库 | 职责 | 协议/端口 | 数据库 |
|--------|------|------|-----------|--------|
| Identity | [QuantumZhou.Identity](https://github.com/philfanzhou/QuantumZhou.Identity) | 统一认证鉴权，JWT 签发，多种登录方式（账密/短信/微信），JWKS 发现，AppId/AppSecret 网关校验 | HTTP :5002 | PostgreSQL `ruoyu_identity` |

## 技术栈

- **后端**：.NET 8 + ASP.NET Core / gRPC
- **ORM**：EF Core 8.0 + Npgsql（多数服务）；Vocabulary 使用 EF Core SQLite
- **前端**：Vue 3.5 + TypeScript + Vite；Admin Portal 额外使用 Element Plus
- **对象存储**：SeaweedFS（S3 兼容）
- **全文检索**：OpenSearch
- **缓存**：Redis
- **可观测性**：OpenTelemetry（Identity 服务已集成）

## 服务间依赖

```
                    ┌──────────────────────────────────────────────────────────────┐
                    │                    前端应用 (Vue 3)                            │
                    │  用户门户:5173  教师门户:5174  管理门户:5175  助教门户:5176    │
                    └──────┬──────────────┬──────────────┬────────────┬───────────┘
                           │              │              │            │
                    ┌──────▼──────┐ ┌─────▼──────┐ ┌────▼──────┐ ┌────▼─────────┐
                    │ User Portal │ │Teacher Port│ │Admin Port │ │Assistant Port│
                    │   (BFF)     │ │  (BFF)     │ │  (BFF)    │ │   (BFF)      │
                    └──┬──┬──┬───┘ └──┬──┬──┬───┘ └─┬──┬──┬─┬─┘ └──┬──┬──┬──┬──┘
                       │  │  │        │  │  │       │  │  │  │      │  │  │  │
          ┌────────────┘  │  └──┐  ┌──┘  │  └──┐   │  │  │  │      │  │  │  │
          ▼               ▼     ▼  ▼     ▼     ▼   ▼  ▼  ▼  ▼      ▼  ▼  ▼  ▼
   ┌─────────────┐ ┌──────────┐ ┌──────────┐ ┌──────────────┐
   │  Identity   │ │ Student  │ │  Mistake │ │  Homework    │
   │  :5002      │ │  :5005   │ │  :5006   │ │  :5009       │
   └─────────────┘ └────┬─────┘ └──┬───┬───┘ └──────────────┘
                        │          │   │
                        │          │   │  Mistake → Student（轮询采集/移除图片/创建退回记录）
                        │          │   │  Mistake → SeaweedFS（图片迁移/读取）
                        │          │   │  Mistake → VL Provider（视觉语言分析）
                        │          │   │
                        │          │   └──► OpenAI-compatible VL Provider
                        │          │
                        │          ▼
                        │   ┌──────────────┐
                        └──►│  SeaweedFS   │◄─── Admin Portal (IOssService: 审计浏览+僵尸清理+迁移辅助)
                            │  (S3 :8333)  │
                            └──────────────┘
                                   ▲
          ┌────────────────────────┼────────────────┐
          │                        │                │
   ┌──────┴──────┐ ┌──────────────┴──┐ ┌───────────┴───┐
   │ Vocabulary  │ │  DocLibrary   │ │ QuestionBank  │
   │  :5008      │ │  :5012        │ │  HTTP :5007   │
   └─────────────┘ └────┬─────────┘ └───────────────┘
                          │
                   ┌──────┴──────┐
                   │ OpenSearch  │
                   └────┬──────┘
                          │
                   ┌──────┴──────┐
                   │  SeaweedFS  │
                   │  (S3 :8333) │
                   └─────────────┘
```

**关键调用链：**
- Mistake → Student HTTP（轮询）：获取已分类上传记录（GetProcessingUploadRecords）、移除已处理图片（RemoveProcessedImages）、创建退回记录（CreateReturnedUploadRecord）
- Mistake → SeaweedFS (S3)：图片迁移（uploads/ → mistakes/）、图片读取
- Mistake → VL Provider (HTTP)：视觉语言图片分析
- Student → SeaweedFS (S3)：图片上传/读取
- 所有 Portal → Identity：认证校验（User Portal、Teacher Portal 已在 Phase 1 迁移到 HTTP `POST /api/auth/token`；Admin Portal 用 HTTP :5002 代理）
- User Portal → Student HTTP：图片暂存上传（StageImage）、获取预签名 URL（GetPresignedUrl）、上传记录管理
- User Portal → Mistake HTTP：获取预签名 URL（GetPresignedUrl）、错题列表
- Teacher Portal → Student HTTP：获取预签名 URL（GetPresignedUrl）
- Teacher Portal → Mistake HTTP：获取预签名 URL（GetPresignedUrl）、错题审核（ReviewMistakeItem）
- Admin Portal → Student HTTP：学生管理、上传记录管理、图片预签名 URL（GetPresignedUrl）
- Admin Portal → Mistake HTTP：错题管理、VL 分析手动触发、图片预签名 URL（GetPresignedUrl）
- Admin Portal → IOssService：审计浏览（ListObjects）、僵尸清理（Delete）、迁移辅助（CopyObject），权限降级为只读+有限写
- Admin Portal → Identity HTTP / Teacher Portal HTTP：代理调用
- Assistant Portal → Identity HTTP：认证 + Identity 回调（POST /api/auth/callback 返回 `roles: ["assistant"]`）
- Assistant Portal → Teacher Portal HTTP：助教-教师身份互斥校验（GET /api/auth/check-teacher）
- Assistant Portal → Mistake HTTP / DocLibrary HTTP / QuestionBank HTTP：业务 BFF 代理（规划）
- Vocabulary → Identity HTTP/OIDC：管理员登录代理（默认 QuantumZhou provider，POST /api/auth/token；provider 可插拔，见 Vocabulary ADR-001）和 JWT discovery/JWKS 校验
- DocLibrary → Identity HTTP/OIDC：管理员密码登录、Token刷新/撤销、OIDC discovery/JWKS 校验
- DocLibrary → OpenSearch：全文检索（精确搜索 + 块索引）
- DocLibrary → MinerU Precision API (HTTP)：文档解析（PDF/Word/PPT → Markdown + 图片）
- DocLibrary → SeaweedFS (S3)：源文件存储、解析产物（ZIP/图片）存储

## 基础设施

| 组件 | 端口 | 用途 |
|------|------|------|
| PostgreSQL 15 | :5432 | 主数据库 |
| Redis 8 | :6379 | 缓存 |
| SeaweedFS 4 | :8333(S3，宿主机发布) / :9333(Master) / :8888(Filer) | 对象存储；后端地址由 Consul `Oss:InternalEndpoint` 配置 |
| OpenSearch | :9200 | 全文检索 |
| Loki 3.7 | :3100 | 日志聚合（Identity 服务经 Serilog GrafanaLoki Sink 推送；单实例部署，详见 `script/env-script/04-loki/Configuration.md`） |
| Grafana | :3000 | 日志可视化（admin/admin，自动配置 Loki 数据源） |
| Jenkins 2.568.1 LTS | :8080 / :50000 | CI/CD（Web UI :8080，JNLP agents :50000；容器化部署 `script/env-script/07-jenkins/`，含 `Dockerfile`/`start.sh`/`jenkins.yaml`/`plugins.txt`。自定义镜像 `ruoyu-jenkins:custom` 基于 `jenkins/jenkins:2.568.1-lts`，内置 docker-ce-cli + .NET 8 SDK + Pipeline 插件 + JCasC。仓库只读挂载至 `/srv/repo`，所有 Jenkinsfile 通过 `REPO_DIR` 环境变量引用（默认 `/srv/repo`，宿主路径由 `start.sh` 的 `REPO_PATH` 决定，不硬编码）。JCasC 自动创建 4 个 pipeline Job（ruoyu-all/admin-portal/assistant-portal-api/assistant-portal-web）。搭建详见 `docs/development/jenkins-setup.md`） |

## 端口分配总表

| 端口 | 服务 | 协议 | 对外/内部 |
|------|------|------|-----------|
| 5002 | Identity | HTTP | 对外 |
| 5004 | Teacher Portal API | HTTP | 对外 |
| 5007 | QuestionBank | HTTP | 内部 |
| 5005 | Student | HTTP | 内部（host 映射，地址由 Consul 配置） |
| 5007 | Mistake | HTTP | 内部（host 映射，地址由 Consul 配置） |
| 5009 | Homework | HTTP | 内部 |
| 5012 | DocLibrary API / Admin | HTTP | 内部 |
| 5020 | Admin Portal API | HTTP | 对外 |
| 5021 | Assistant Portal API | HTTP | 对外 |
| 5173 | 用户门户前端 | HTTP | 对外 |
| 5174 | 教师门户前端 | HTTP | 对外 |
| 5175 | 管理门户前端 | HTTP | 对外 |
| 5176 | 助教门户前端 | HTTP | 对外 |
| 5432 | PostgreSQL | TCP | 内部 |
| 6379 | Redis | TCP | 内部 |
| 8333 | SeaweedFS | HTTP/S3 | 宿主机发布；访问范围由防火墙/安全组控制 |
| 9200 | OpenSearch | HTTP | 内部 |
| 3100 | Loki | HTTP | 内部（防火墙对外屏蔽） |
| 3000 | Grafana | HTTP | 对外（admin/admin） |
| 8080 | Jenkins Web UI | HTTP | 对外 |
| 50000 | Jenkins JNLP agents | TCP | 内部 |
| 9333 | SeaweedFS Master | HTTP | 内部 |
| 5008 | Vocabulary API / Admin WebUI | HTTP | 内部 |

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
| Admin Portal API | Identity | HTTP | 5002 | 认证代理、批量查询账户 |
| Admin Portal API | Student (Learning) | HTTP | 5005 | GetPresignedUrl, GetAllUploadRecords, GetUploadRecord, RotateUploadImage, RemoveImageFromRecord, DeleteUploadRecordAfterReview, ResetUploadRecordStatus |
| Admin Portal API | Student (Learning) | HTTP | 5005 | 学生管理: ListStudents, GetStudent, CreateStudent, UpdateStudent, DeleteStudent, GetIdentityAccountsByStudentId, LinkIdentityAccountToStudent, UnlinkIdentityAccountFromStudent, GetStudentOpenSubjects, SetStudentOpenSubjects, GetAvailableSubjects |
| Admin Portal API | Mistake | HTTP | 5007 | GetPresignedUrl, GetMistakeItemList, GetMistakeItem, GetMistakeItemsByUpload, UpdateMistakeItem, SubmitMistakeUpload, AnalyzeUploadRecord |
| Admin Portal API | Teacher Portal | HTTP | 5004 | 教师端代理 |
| Admin Portal API | SeaweedFS | S3 API (IOssService) | 8333 | 审计浏览(ListObjects)、僵尸清理(Delete)、迁移辅助(CopyObject)，权限只读+有限写 |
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
| Vocabulary | Identity | HTTP/OIDC | 5002 | 管理员登录代理、OIDC discovery/JWKS、Identity JWT 校验 |
| DocLibrary | Identity | HTTP/OIDC | 5002 | 管理员登录、Token刷新/撤销、OIDC discovery/JWKS |
| DocLibrary | SeaweedFS | S3 API | 8333 | 源文件存储、解析产物（ZIP/图片）存储 |
| DocLibrary | OpenSearch | HTTP | 9200 | 精确搜索 + 块索引 |
| DocLibrary | MinerU Precision API | HTTP | — | 文档解析（PDF/Word/PPT → Markdown + 图片） |

SeaweedFS 可以位于 `ruoyu-net`，也可以部署在独立服务器。Student、Mistake、QuestionBank、DocLibrary 和 Admin Portal 通过 Consul `Oss:InternalEndpoint/InternalSecure` 直连实际 S3 地址；浏览器使用 `Oss:PublicBaseUrl` 返回的公共预签名 URL。仓库内只有 User Web Nginx 代理 `/oss/`，其 SeaweedFS 上游由部署目录的 `conf/nginx.conf` 显式配置。

## 数据库清单

| 数据库名称 | 类型 | 用途 | 所属服务 |
|-----------|------|------|---------|
| `ruoyu_identity` | PostgreSQL | 用户认证数据 | Identity |
| `ruoyu_study_student` | PostgreSQL | 学生档案与上传记录 | Student |
| `ruoyu_study_mistake` | PostgreSQL | 错题数据 | Mistake |
| `ruoyu_study_homework` | PostgreSQL | 作业数据 | Homework |
| `ruoyu_study_questionbank` | PostgreSQL | 题库数据 | QuestionBank |
| `data/vocabulary.db` | SQLite 文件 | 词汇数据；Vocabulary 单实例持久卷主责 | Vocabulary |
| `ruoyu_study_doclibrary` | PostgreSQL | 文档检索数据 | DocLibrary |
| `ruoyu_teacher` | PostgreSQL | 教师账户数据 | Teacher Portal |
| `ruoyu_assistant` | PostgreSQL | 助教账户数据 | Assistant Portal |
| `ruoyu_study_admin` | PostgreSQL | 审计日志 | Admin Portal |

## 部署概览

服务均通过 Docker 容器部署。Student、Mistake、Identity、Homework、DocLibrary、Teacher Portal API 与基础设施可位于局域网独立宿主机，调用方通过 Consul KV 中的局域网地址和 host 映射端口访问；仍在同一宿主机的服务可以继续通过 `ruoyu-net` 和容器名通信。

部署脚本组织在 `script/` 目录下：
- `script/env-script/` — 基础设施启动（PostgreSQL、Redis、SeaweedFS、OpenSearch、Loki、Grafana、Consul、Jenkins），Loki 部署说明见 `script/env-script/04-loki/Configuration.md`
- `script/build-script/` — 各服务 Docker 构建脚本（Dockerfile 已移至各项目 `deploy/` 目录）

部署顺序：基础设施 → 微服务 → Portal。

各服务配置详见对应项目的 `docs/development/` 目录。

## 辅助目录

| 目录 | 用途 |
|------|------|
| `script/` | 脚本集合：Docker 构建脚本（build-script/）、基础设施启动脚本（env-script/）、仓库克隆与同步脚本 |
| `tests/integration/` | E2E 测试、Mock 服务、测试脚本与 fixtures |
| `.agent/` | Agent 共享 policy、治理设计与阶段性计划 |
