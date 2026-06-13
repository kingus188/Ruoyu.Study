# 项目结构索引

> 本文件是仓库级项目事实索引，供 agent 快速建立全局认知。结构变化时必须同步更新本文件。

## 仓库概览

Ruoyu.Study 是一个英语学习平台，采用微服务架构，包含 7 个 gRPC 后端微服务、3 个 BFF 门户服务、1 个共享类库，以及配套的前端应用和基础设施。

## 子项目清单

### 核心微服务 (backend/)

| 子项目 | 目录 | 职责 | 协议/端口 | 数据库 | 入口文件 |
|--------|------|------|-----------|--------|----------|
| Identity | `backend/QuantumZhou.Identity` | 统一认证鉴权，JWT 签发，多种登录方式（账密/短信/微信），JWKS 发现，AppId/AppSecret 网关校验 | gRPC :5001 / HTTP :5002 / Admin :5010 | PostgreSQL `quantumzhou_identity` | `backend/QuantumZhou.Identity/backend/Host/Program.cs` |
| Student | `backend/ruoyu.student` | 学生档案、账户映射、开放学科、图片上传与指纹去重、VL 视觉语言分析（SiliconFlow Qwen3-VL）、分析结果分发至 Mistake/Homework | gRPC :5005 | PostgreSQL `ruoyu_study_student` | `backend/ruoyu.student/src/Host/Program.cs` |
| Mistake | `backend/ruoyu.mistake` | 错题提交与审核、错题条目 CRUD、练习追踪（举一反三）、审核工作流、处理日志 | gRPC :5006 | PostgreSQL `ruoyu_study_mistake` | `backend/ruoyu.mistake/src/Host/Program.cs` |
| Homework | `backend/ruoyu.homework` | 作业创建/查询/提交/审核评分、处理日志 | gRPC :5008 / HTTP :5009 | SQLite `ruoyu_study_homework.db` | `backend/ruoyu.homework/src/Host/Program.cs` |
| QuestionBank | `backend/ruoyu.questionBank` | 题目管理、知识点管理（层级结构）、题目-知识点关联 | gRPC | SQLite `ruoyu_study_questionbank.db` | `backend/ruoyu.questionBank/src/Host/Program.cs` |
| Vocabulary | `backend/ruoyu.vocabulary` | 词汇管理、词汇书管理、词义管理 | HTTP :20100 | SQLite `ruoyu_study_vocabulary.db` | `backend/ruoyu.vocabulary/src/Host/Program.cs` |
| DocRetrieval | `backend/ruoyu.docretrieval` | 文档上传、解析、管理与精确搜索 | gRPC :5011 / HTTP :5012 | PostgreSQL `ruoyu_study_docretrieval` | `backend/ruoyu.docretrieval/src/Host/Program.cs` |

### BFF 门户服务

| 子项目 | 目录 | 职责 | 后端协议/端口 | 前端端口 | 数据库 | 后端入口 |
|--------|------|------|---------------|----------|--------|----------|
| Teacher Portal | `teacher_portal` | 教师侧门户：认证、错题审核、学生与教师管理 | HTTP :5004 | :5174 | PostgreSQL `ruoyu_teacher` | `teacher_portal/backend/Program.cs` |
| Admin Portal | `admin_portal` | 管理后台：学生管理、上传记录审核、错题管理、OSS 审计 | HTTP :5020 | :5175 | PostgreSQL `ruoyu_study_admin` | `admin_portal/backend/Program.cs` |
| User Portal | `user_portal` | 学生用户门户：聚合前端入口，代理 Identity/Student/Mistake，SSO 至教师门户 | HTTP | :5173 | 无（纯 BFF 代理） | `user_portal/backend/Program.cs` |

### 共享库

| 子项目 | 目录 | 职责 | 被依赖方 |
|--------|------|------|----------|
| ruoyu.common | `backend/ruoyu.common` | 共享常量（学科/年级/分类/状态枚举）、S3 兼容对象存储服务、数据库初始化工具 | Student、Mistake、Homework、DocRetrieval、三个 Portal |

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

## 辅助目录

| 目录 | 用途 |
|------|------|
| `.build-script/` | 各服务 Docker 构建脚本与 Dockerfile |
| `.env-script/` | 本地基础设施启动脚本（PostgreSQL/Redis/SeaweedFS/OpenSearch） |
| `.testcode/` | E2E 测试、Mock 服务、测试脚本与 fixtures |
| `docs/` | 仓库级文档（架构、部署、API 契约等） |
| `.agent/` | Agent 共享规则、提示词模板（项目无关） |
