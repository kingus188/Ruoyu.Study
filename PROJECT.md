# 项目结构索引

> 本文件是仓库级项目事实索引，供 agent 快速建立全局认知。结构变化时必须同步更新本文件。

## 仓库概览

Ruoyu.Study 是一个英语学习平台，采用微服务架构，包含 7 个 gRPC 后端微服务、3 个 BFF 门户服务、1 个共享类库，以及配套的前端应用和基础设施。

## 子项目清单

### 核心微服务 (services/)

| 子项目 | 目录 | 职责 | 协议/端口 | 数据库 | 入口文件 |
|--------|------|------|-----------|--------|----------|
| Identity | `src/services/QuantumZhou.Identity` | 统一认证鉴权，JWT 签发，多种登录方式（账密/短信/微信），JWKS 发现，AppId/AppSecret 网关校验 | gRPC :5001 / HTTP :5002 / Admin :5010 | PostgreSQL `quantumzhou_identity` | `src/services/QuantumZhou.Identity/backend/Host/Program.cs` |
| Student | `src/services/ruoyu.student` | 学生档案、账户映射、开放学科、图片上传与指纹去重、VL 视觉语言分析（SiliconFlow Qwen3-VL）、分析结果分发至 Mistake/Homework | gRPC :5005 | PostgreSQL `ruoyu_study_student` | `src/services/ruoyu.student/src/Host/Program.cs` |
| Mistake | `src/services/ruoyu.mistake` | 错题提交与审核、错题条目 CRUD、练习追踪（举一反三）、审核工作流、处理日志 | gRPC :5006 | PostgreSQL `ruoyu_study_mistake` | `src/services/ruoyu.mistake/src/Host/Program.cs` |
| Homework | `src/services/ruoyu.homework` | 作业创建/查询/提交/审核评分、处理日志 | gRPC :5008 / HTTP :5009 | SQLite `ruoyu_study_homework.db` | `src/services/ruoyu.homework/src/Host/Program.cs` |
| QuestionBank | `src/services/ruoyu.questionBank` | 题目管理、知识点管理（层级结构）、题目-知识点关联 | gRPC | SQLite `ruoyu_study_questionbank.db` | `src/services/ruoyu.questionBank/src/Host/Program.cs` |
| Vocabulary | `src/services/ruoyu.vocabulary` | 词汇管理、词汇书管理、词义管理 | HTTP :20100 | SQLite `ruoyu_study_vocabulary.db` | `src/services/ruoyu.vocabulary/src/Host/Program.cs` |
| DocRetrieval | `src/services/ruoyu.docretrieval` | 文档上传、解析、管理与精确搜索 | gRPC :5011 / HTTP :5012 | PostgreSQL `ruoyu_study_docretrieval` | `src/services/ruoyu.docretrieval/src/Host/Program.cs` |

### BFF 门户服务

| 子项目 | 目录 | 职责 | 后端协议/端口 | 前端端口 | 数据库 | 后端入口 |
|--------|------|------|---------------|----------|--------|----------|
| Teacher Portal | `src/teacher_portal` | 教师侧门户：认证、错题审核、学生与教师管理 | HTTP :5004 | :5174 | PostgreSQL `ruoyu_teacher` | `src/teacher_portal/backend/Program.cs` |
| Admin Portal | `src/admin_portal` | 管理后台：学生管理、上传记录审核、错题管理、OSS 审计 | HTTP :5020 | :5175 | PostgreSQL `ruoyu_study_admin` | `src/admin_portal/backend/Program.cs` |
| User Portal | `src/user_portal` | 学生用户门户：聚合前端入口，代理 Identity/Student/Mistake，SSO 至教师门户 | HTTP | :5173 | 无（纯 BFF 代理） | `src/user_portal/backend/Program.cs` |

### 共享库

| 子项目 | 目录 | 职责 | 被依赖方 |
|--------|------|------|----------|
| ruoyu.common | `src/services/ruoyu.common` | 共享常量（学科/年级/分类/状态枚举）、S3 兼容对象存储服务、数据库初始化工具 | Student、Mistake、Homework、DocRetrieval、三个 Portal |

## 技术栈

- **后端**：.NET 8 + ASP.NET Core / gRPC
- **ORM**：EF Core 8.0 + Npgsql（PostgreSQL）/ Microsoft.Data.Sqlite（SQLite）
- **前端**：Vue 3.5 + TypeScript + Vite；Admin Portal 额外使用 Element Plus
- **对象存储**：SeaweedFS（S3 兼容）
- **全文检索**：OpenSearch
- **向量检索**：Qdrant
- **缓存**：Redis
- **可观测性**：OpenTelemetry（Identity 服务已集成）

## 服务间依赖

```
                    ┌──────────────────────────────────────────────┐
                    │              前端应用 (Vue 3)                 │
                    │  用户门户:5173  教师门户:5174  管理门户:5175   │
                    └──────┬──────────────┬──────────────┬─────────┘
                           │              │              │
                    ┌──────▼──────┐ ┌─────▼──────┐ ┌────▼─────┐
                    │ User Portal │ │Teacher Port│ │Admin Port│
                    │   (BFF)     │ │  (BFF)     │ │  (BFF)   │
                    └──┬──┬──┬───┘ └──┬──┬──┬───┘ └─┬──┬──┬──┘
                       │  │  │        │  │  │       │  │  │
          ┌────────────┘  │  └──┐  ┌──┘  │  └──┐   │  │  │
          ▼               ▼     ▼  ▼     ▼     ▼   ▼  ▼  ▼
   ┌─────────────┐ ┌──────────┐ ┌──────────┐ ┌──────────────┐
   │  Identity   │ │ Student  │ │  Mistake │ │  Homework    │
   │  :5001/5002 │ │  :5005   │ │  :5006   │ │  :5008/5009  │
   └─────────────┘ └──┬───┬──┘ └────┬─────┘ └──────────────┘
                       │   │        │
                 ┌─────┘   └────────┘
                 │  Student → Mistake（分发错题）
                 │  Student → Homework（分发作业）
                 │
          ┌──────┴──────┐    ┌──────────────┐
          │ Vocabulary  │    │ DocRetrieval │
          │  :20100     │    │ :5011/5012   │
          └─────────────┘    └──────────────┘
                                   │
                            ┌──────┴──────┐
                            │ OpenSearch  │
                            │   Qdrant    │
                            └─────────────┘
```

**关键调用链：**
- Student → Mistake gRPC：VL 分析结果分发错题
- Student → Homework gRPC：VL 分析结果分发作业
- Student → SeaweedFS (S3)：图片上传/读取
- 所有 Portal → Identity gRPC：认证校验
- Admin Portal → Identity HTTP / Teacher Portal HTTP：代理调用
- DocRetrieval → OpenSearch：全文检索；→ Qdrant：向量检索

## 基础设施

| 组件 | 端口 | 用途 |
|------|------|------|
| PostgreSQL 15 | :5432 | 主数据库 |
| Redis 8 | :6379 | 缓存 |
| SeaweedFS 4 | :8333(S3) / :9333(Master) / :8888(Filer) | 对象存储 |
| OpenSearch | :9200 | 全文检索 |
| Qdrant | :6333 | 向量检索 |

## 端口分配总表

| 端口 | 服务 | 协议 | 对外/内部 |
|------|------|------|-----------|
| 5001 | Identity | gRPC | 内部 |
| 5002 | Identity | HTTP | 对外 |
| 5004 | Teacher Portal API | HTTP | 对外 |
| 5005 | Student | gRPC | 内部 |
| 5006 | Mistake | gRPC | 内部 |
| 5008 | Homework | gRPC | 内部 |
| 5009 | Homework | HTTP | 内部 |
| 5010 | Identity Admin API | HTTP | 内部 |
| 5011 | DocRetrieval | gRPC | 内部 |
| 5012 | DocRetrieval Web Admin | HTTP | 内部 |
| 5020 | Admin Portal API | HTTP | 对外 |
| 5173 | 用户门户前端 | HTTP | 对外 |
| 5174 | 教师门户前端 | HTTP | 对外 |
| 5175 | 管理门户前端 | HTTP | 对外 |
| 5432 | PostgreSQL | TCP | 内部 |
| 6379 | Redis | TCP | 内部 |
| 8333 | SeaweedFS | HTTP/S3 | 内部 |
| 9333 | SeaweedFS Master | HTTP | 内部 |
| 20100 | Vocabulary | HTTP | 内部 |

## 服务间通信矩阵

| 调用方 | 被调用方 | 协议 | 端口 |
|--------|----------|------|------|
| User Portal API | Identity | gRPC | 5001 |
| User Portal API | Student | gRPC | 5005 |
| User Portal API | Mistake | gRPC | 5006 |
| User Portal API | Teacher Portal | HTTP | 5004 |
| Teacher Portal API | Identity | gRPC | 5001 |
| Teacher Portal API | Identity | HTTP | 5002 |
| Teacher Portal API | Student | gRPC | 5005 |
| Teacher Portal API | Mistake | gRPC | 5006 |
| Admin Portal API | Identity | HTTP | 5002 |
| Admin Portal API | Student | gRPC | 5005 |
| Admin Portal API | Mistake | gRPC | 5006 |
| Admin Portal API | Teacher Portal | HTTP | 5004 |
| Student | Mistake | gRPC | 5006 |
| Student | Homework | gRPC | 5008 |
| Student | SeaweedFS | S3 API | 8333 |
| Mistake | SeaweedFS | S3 API | 8333 |
| QuestionBank | SeaweedFS | S3 API | 8333 |
| DocRetrieval | SeaweedFS | S3 API | 8333 |
| DocRetrieval | OpenSearch | HTTP | 9200 |
| DocRetrieval | Qdrant | HTTP | 6333 |

## 数据库清单

| 数据库名称 | 类型 | 用途 | 所属服务 |
|-----------|------|------|---------|
| `quantumzhou_identity` | PostgreSQL | 用户认证数据 | Identity |
| `ruoyu_study_student` | PostgreSQL | 学生档案与上传记录 | Student |
| `ruoyu_study_mistake` | PostgreSQL | 错题数据 | Mistake |
| `ruoyu_study_homework` | SQLite | 作业数据 | Homework |
| `ruoyu_study_questionbank` | SQLite | 题库数据 | QuestionBank |
| `ruoyu_study_vocabulary` | SQLite | 词汇数据 | Vocabulary |
| `ruoyu_study_docretrieval` | PostgreSQL | 文档检索数据 | DocRetrieval |
| `ruoyu_teacher` | PostgreSQL | 教师账户数据 | Teacher Portal |
| `ruoyu_study_admin` | PostgreSQL | 审计日志 | Admin Portal |

## 部署概览

所有服务通过 Docker 容器部署在 `ruoyu-net` 桥接网络中，服务间通过容器名解析通信。

部署脚本按功能模块组织在 `scripts/` 目录下：
- `scripts/1.env/` — 基础设施（PostgreSQL、Redis、SeaweedFS）
- `scripts/2.identity/` ~ `scripts/7.vocabulary/` — 各微服务（每个含 build/ 和 deploy/ 子目录）
- `scripts/8.teacher-portal/` ~ `scripts/10.user-portal/` — 各门户（含 build.api/、build.web/、deploy.api/、deploy.web/）

部署顺序：基础设施 → 微服务 → Portal。

各服务配置详见对应项目的 `docs/development/` 目录。

## 辅助目录

| 目录 | 用途 |
|------|------|
| `.script/` | 脚本集合：Docker 构建脚本（build-script/）、基础设施启动脚本（env-script/）、仓库克隆与同步脚本 |
| `.testcode/` | E2E 测试、Mock 服务、测试脚本与 fixtures |
| `.agent/` | Agent 共享规则、提示词模板（项目无关） |
