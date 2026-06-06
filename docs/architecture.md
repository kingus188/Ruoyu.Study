# Ruoyu.Study 系统架构规格说明

## 1. 系统概述

Ruoyu.Study 是一个面向 K12 教育场景的微服务系统，核心功能围绕学生错题管理与作业处理展开。系统采用微服务架构，后端服务之间通过 gRPC 通信，对外通过 Portal API 层提供 REST 接口，前端使用 Vue 3 + TypeScript 构建三个独立门户应用。

系统主要服务于三类用户角色：

- **学生/家长** -- 通过用户门户上传错题图片、查看分析结果、管理错题本
- **教师** -- 通过教师门户审核错题、确认或驳回分析结果
- **管理员** -- 通过管理门户进行系统管理与审计

### 1.1 技术栈

| 层次 | 技术选型 |
|------|----------|
| 后端框架 | ASP.NET Core (.NET) |
| 服务间通信 | gRPC |
| 对外接口 | RESTful HTTP |
| 前端框架 | Vue 3 + TypeScript |
| 主数据库 | PostgreSQL |
| 轻量数据库 | SQLite |
| 对象存储 | SeaweedFS (S3 兼容) |
| 缓存 | Redis |
| 容器化 | Docker |
| VL 分析 | SiliconFlow API (Qwen3-VL-30B-A3B-Instruct) |

---

## 2. 服务架构图

```mermaid
graph TB
    subgraph Frontend["前端应用"]
        UF["用户门户前端<br/>Vue 3 / :5173"]
        TF["教师门户前端<br/>Vue 3 / :5174"]
        AF["管理门户前端<br/>Vue 3 / :5175"]
    end

    subgraph PortalAPI["Portal API 层 (REST)"]
        UB["用户门户 API<br/>HTTP"]
        TB["教师门户 API<br/>HTTP / :5004"]
        AB["管理门户 API<br/>HTTP / :5020"]
    end

    subgraph Microservices["核心微服务 (gRPC)"]
        ID["Identity 服务<br/>gRPC :5001 / HTTP :5002"]
        ST["Student 服务<br/>gRPC :5005"]
        MK["Mistake 服务<br/>gRPC :5006"]
        HW["Homework 服务<br/>gRPC :5008 / HTTP :5009"]
        QB["QuestionBank 服务"]
        VO["Vocabulary 服务<br/>HTTP :20100"]
    end

    subgraph Infrastructure["基础设施"]
        PG[("PostgreSQL<br/>:5432")]
        RD[("Redis<br/>:6379")]
        OS[("SeaweedFS<br/>:8333")]
    end

    UF --> UB
    TF --> TB
    AF --> AB

    UB -->|gRPC| ID
    UB -->|gRPC| ST
    UB -->|gRPC| MK

    TB -->|gRPC| ID
    TB -->|gRPC| ST
    TB -->|gRPC| MK

    AB -->|HTTP| ID
    AB -->|gRPC| ST
    AB -->|gRPC| MK
    AB -->|HTTP| TB

    ST -->|gRPC| MK
    ST -->|gRPC| HW
    ST -->|S3 API| OS

    MK -->|S3 API| OS
    QB -->|S3 API| OS

    ID --> PG
    ST --> PG
    MK --> PG
    AB --> PG
```

---

## 3. 服务详情

### 3.1 核心微服务

| 服务名称 | 项目路径 | 协议/端口 | 数据库 | 说明 |
|----------|----------|-----------|--------|------|
| QuantumZhou.Identity | `backend/QuantumZhou.Identity` | gRPC :5001, HTTP :5002, Admin API :5010 | PostgreSQL `quantumzhou_identity` | 身份认证与授权服务 |
| ruoyu.student | `backend/ruoyu.student` | gRPC :5005 | PostgreSQL `ruoyu_study_student` | 学生管理与图片分析服务 |
| ruoyu.mistake | `backend/ruoyu.mistake` | gRPC :5006 | PostgreSQL `ruoyu_study_mistake` | 错题追踪与审核服务 |
| ruoyu.homework | `backend/ruoyu.homework` | gRPC :5008, HTTP :5009 | SQLite `ruoyu_study_homework.db` | 作业管理服务 |
| ruoyu.questionBank | `backend/ruoyu.questionBank` | gRPC | SQLite `ruoyu_study_questionbank.db` | 题库与知识点服务 |
| ruoyu.vocabulary | `backend/ruoyu.vocabulary` | HTTP :20100 | 文件存储 | 词汇书与单词服务 |
| ruoyu.docretrieval | `backend/ruoyu.docretrieval` | gRPC :5011, HTTP :5012 | PostgreSQL `ruoyu_study_docretrieval` | 文档检索服务（含 Web 管理界面） |

### 3.2 Portal API 层

| 服务名称 | 项目路径 | 协议/端口 | 数据库 | 依赖服务 |
|----------|----------|-----------|--------|----------|
| teacher_portal/backend | `teacher_portal/backend` | HTTP :5004 | PostgreSQL `ruoyu_teacher` | Identity gRPC, Student gRPC, Mistake gRPC |
| admin_portal/backend | `admin_portal/backend` | HTTP :5020 | PostgreSQL `ruoyu_study_admin` | Student gRPC, Mistake gRPC, Identity HTTP, Teacher Portal HTTP |
| user_portal/backend | `user_portal/backend` | HTTP | 无独立数据库 | Identity gRPC, Student gRPC, Mistake gRPC |

### 3.3 前端应用

| 应用名称 | 项目路径 | 端口 | 框架 |
|----------|----------|------|------|
| 用户门户前端 | `user_portal/frontend` | :5173 | Vue 3 + TypeScript |
| 教师门户前端 | `teacher_portal/frontend` | :5174 | Vue 3 + TypeScript |
| 管理门户前端 | `admin_portal/frontend` | :5175 | Vue 3 + TypeScript |

---

## 4. 服务详细说明

### 4.1 Identity 服务 (QuantumZhou.Identity)

身份认证与授权的核心服务，为全系统提供统一的用户认证能力。

**功能范围：**

- JWT 令牌签发与验证（有效期 2 小时，刷新令牌 7 天）
- 微信登录（OAuth2.0 流程）
- 短信验证码登录（OTP 有效期 300 秒，最大尝试 5 次，锁定 600 秒）
- 应用级认证（AppId + AppSecret）
- 管理员引导账户（AdminBootstrap）
- 速率限制（每客户端每分钟 20 次请求）

**对外端口：**

| 端口 | 协议 | 用途 |
|------|------|------|
| 5001 | gRPC | 内部服务间认证调用 |
| 5002 | HTTP | 对外 REST API（含 JWT 签发） |
| 5010 | HTTP | 管理 API |

### 4.2 Student 服务 (ruoyu.student)

学生管理与视觉语言分析的核心服务，负责学生档案、图片上传、VL 分析及错题/作业分发。

**功能范围：**

- 学生档案管理
- 图片上传与指纹去重
- VL（视觉语言）分析 -- 调用 SiliconFlow API，使用 Qwen3-VL-30B-A3B-Instruct 模型
- 分析结果自动分发至 Mistake 服务或 Homework 服务
- 签到功能

**后台工作器：**

| 工作器 | 职责 |
|--------|------|
| UploadAnalysisWorker | 处理待分析的上传图片，调用 VL API 进行识别 |
| DispatchRetryWorker | 重试分发失败的分析结果 |
| FingerprintCleanupWorker | 定期清理过期指纹记录（每 6 小时，完成记录保留 30 天，失败记录保留 7 天） |

**VL 分析配置：**

| 参数 | 值 |
|------|-----|
| API 基地址 | `https://api.siliconflow.cn/v1` |
| 模型 | `Qwen/Qwen3-VL-30B-A3B-Instruct` |
| 最大 Token 数 | 1024 |
| 温度 | 0.1 |
| 单次最大图片数 | 5 |
| 请求超时 | 60 秒 |
| 最大重试次数 | 2 |

**服务依赖：**

| 依赖服务 | 地址 | 用途 |
|----------|------|------|
| Homework 服务 | `http://localhost:5008` | 分发作业类分析结果 |
| Mistake 服务 | `http://localhost:5006` | 分发错题类分析结果 |
| SeaweedFS | `localhost:8333` | 图片对象存储 |

### 4.3 Mistake 服务 (ruoyu.mistake)

错题追踪与审核服务，管理错题条目、练习记录和审核工作流。

**功能范围：**

- 错题条目 CRUD
- 练习追踪
- 审核工作流（待审核 / 已确认 / 已驳回）
- 对象存储访问

### 4.4 Homework 服务 (ruoyu.homework)

作业管理服务，处理作业相关的数据存储与查询。

**数据库：** SQLite（轻量级部署，数据文件 `data/sqlite/ruoyu_study_homework.db`）

### 4.5 QuestionBank 服务 (ruoyu.questionBank)

题库与知识点服务，管理题目和知识点的关联关系。

**数据库：** SQLite（数据文件 `data/sqlite/ruoyu_study_questionbank.db`）

### 4.6 Vocabulary 服务 (ruoyu.vocabulary)

词汇书与单词管理服务。

**端口：** HTTP :20100

### 4.7 Teacher Portal API

教师门户后端，为教师前端提供 REST API，内部调用各微服务 gRPC 接口。

**功能范围：**

- 教师账户管理（PostgreSQL 存储）
- 错题审核操作
- 学生数据查询
- SSO 单点登录支持
- 对象存储访问

**服务依赖：**

| 依赖服务 | 地址 | 协议 |
|----------|------|------|
| Identity 服务 | `http://localhost:5001` / `http://localhost:5002` | gRPC / HTTP |
| Student 服务 | `http://localhost:5005` | gRPC |
| Mistake 服务 | `http://localhost:5006` | gRPC |

### 4.8 Admin Portal API

管理门户后端，为管理员前端提供 REST API，包含审计功能。

**功能范围：**

- 系统管理操作
- 审计日志（PostgreSQL 存储）
- OSS 审计（每日凌晨 2:00 定时执行）
- 跨服务数据查询

**服务依赖：**

| 依赖服务 | 地址 | 协议 |
|----------|------|------|
| Student 服务 | `http://localhost:5005` | gRPC |
| Mistake 服务 | `http://localhost:5006` | gRPC |
| Identity 服务 | `http://localhost:5002` | HTTP |
| Teacher Portal | `http://localhost:5004` | HTTP |

### 4.9 User Portal API

用户/学生门户后端，为学生和家长前端提供 REST API。

**功能范围：**

- 用户认证代理
- 图片上传与错题提交
- 错题本查询
- SSO 单点登录至教师门户

**服务依赖：**

| 依赖服务 | 地址 | 协议 |
|----------|------|------|
| Identity 服务 | `http://localhost:5001` | gRPC |
| Student 服务 | `http://localhost:5005` | gRPC |
| Mistake 服务 | `http://localhost:5006` | gRPC |
| Teacher Portal | `http://localhost:5004` | HTTP (SSO) |

---

## 5. 数据流

### 5.1 错题上传与分析流程

```mermaid
sequenceDiagram
    participant U as 用户(学生/家长)
    participant UP as User Portal API
    participant ST as Student 服务
    participant VL as VL 分析引擎
    participant OS as SeaweedFS
    participant MK as Mistake 服务
    participant HW as Homework 服务

    U->>UP: 上传错题图片
    UP->>ST: gRPC 上传请求
    ST->>OS: 存储图片
    ST->>ST: 创建上传记录(状态: 待处理)
    ST-->>UP: 返回上传确认

    ST->>ST: UploadAnalysisWorker 取出待处理记录
    ST->>VL: 调用 VL API 分析图片
    VL-->>ST: 返回分析结果(分类: 错题/作业)

    alt 分类为错题
        ST->>MK: gRPC 分发错题数据
        MK-->>ST: 确认接收
    else 分类为作业
        ST->>HW: gRPC 分发作业数据
        HW-->>ST: 确认接收
    end

    ST->>ST: 更新上传记录(状态: 已完成)
```

### 5.2 教师审核流程

```mermaid
sequenceDiagram
    participant T as 教师
    participant TP as Teacher Portal API
    participant MK as Mistake 服务
    participant ID as Identity 服务

    T->>TP: 登录
    TP->>ID: gRPC 验证身份
    ID-->>TP: 返回 JWT 令牌

    T->>TP: 查询待审核错题
    TP->>MK: gRPC 获取待审核列表
    MK-->>TP: 返回错题列表
    TP-->>T: 展示待审核项

    T->>TP: 确认/驳回错题
    TP->>MK: gRPC 更新审核状态
    MK-->>TP: 返回更新结果
    TP-->>T: 显示操作结果
```

### 5.3 管理员操作流程

```mermaid
sequenceDiagram
    participant A as 管理员
    participant AP as Admin Portal API
    participant ST as Student 服务
    participant MK as Mistake 服务
    participant ID as Identity 服务

    A->>AP: 登录
    AP->>ID: HTTP 验证身份
    ID-->>AP: 返回认证结果

    A->>AP: 查询学生/错题数据
    AP->>ST: gRPC 查询学生信息
    AP->>MK: gRPC 查询错题信息
    ST-->>AP: 返回学生数据
    MK-->>AP: 返回错题数据
    AP-->>A: 展示综合数据
```

---

## 6. 部署架构

### 6.1 Docker 容器部署

所有服务均通过 Docker 容器部署，每个服务有独立的 Dockerfile：

| 服务 | Dockerfile 路径 |
|------|----------------|
| Identity | `scripts/2.identity/1.build/Dockerfile` |
| Student | `scripts/3.student/1.build/Dockerfile` |
| Homework | `scripts/4.homework/1.build/Dockerfile` |
| Mistake | `scripts/5.mistake/1.build/Dockerfile` |
| QuestionBank | `scripts/6.questionbank/1.build/Dockerfile` |
| Vocabulary | `scripts/7.vocabulary/1.build/Dockerfile` |
| Teacher Portal API | `scripts/8.teacher-portal/1.build.api/Dockerfile` |
| Teacher Portal 前端 | `scripts/8.teacher-portal/2.build.web/Dockerfile` |
| Admin Portal | `scripts/9.admin-portal/1.build/Dockerfile` |
| User Portal API | `scripts/10.user-portal/1.build.api/Dockerfile` |
| User Portal 前端 | `scripts/10.user-portal/2.build.web/Dockerfile` |

### 6.2 数据库部署

| 数据库 | 类型 | 用途 | 连接方式 |
|--------|------|------|----------|
| `quantumzhou_identity` | PostgreSQL | Identity 服务用户数据 | `Host:5432` |
| `ruoyu_study_student` | PostgreSQL | Student 服务学生数据 | `Host:5432` |
| `ruoyu_study_mistake` | PostgreSQL | Mistake 服务错题数据 | `Host:5432` |
| `ruoyu_study_admin` | PostgreSQL | Admin Portal 审计数据 | `Host:5432` |
| `ruoyu_study_homework.db` | SQLite | Homework 服务作业数据 | 本地文件 |
| `ruoyu_study_questionbank.db` | SQLite | QuestionBank 服务题库数据 | 本地文件 |
| `ruoyu_teacher` | PostgreSQL | Teacher Portal 教师账户 | `Host:5432` |

---

## 7. 网络拓扑

### 7.1 Docker 网络

所有容器运行在 `ruoyu-net` Docker 桥接网络中，服务之间通过容器名解析和内部端口通信。

### 7.2 端口分配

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
| 20100 | Vocabulary | HTTP | 内部 |

### 7.3 通信矩阵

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

---

## 8. 共享库 (ruoyu.common)

`ruoyu.common` 为所有微服务提供共享的常量定义、OSS 服务和数据库初始化工具。

项目路径：`backend/ruoyu.common/src/Ruoyu.Study.Common/`

### 8.1 常量定义

系统中的枚举值统一以 `int` 类型存储，通过常量类定义取值范围和显示名称映射。

#### SubjectConstants -- 学科

| 值 | 中文名 | 英文名 |
|----|--------|--------|
| 1 | 语文 | CHINESE |
| 2 | 数学 | MATHEMATICS |
| 3 | 英语 | ENGLISH |
| 4 | 物理 | PHYSICS |
| 5 | 化学 | CHEMISTRY |
| 6 | 生物 | BIOLOGY |
| 7 | 历史 | HISTORY |
| 8 | 地理 | GEOGRAPHY |
| 9 | 政治 | POLITICS |

取值范围：1 ~ 9

源码：`Constants/SubjectConstants.cs`

#### GradeConstants -- 年级

| 值 | 简称 | 全称 | 英文名 |
|----|------|------|--------|
| 1 | 一年级 | 小学一年级 | GRADE_PRIMARY_1 |
| 2 | 二年级 | 小学二年级 | GRADE_PRIMARY_2 |
| 3 | 三年级 | 小学三年级 | GRADE_PRIMARY_3 |
| 4 | 四年级 | 小学四年级 | GRADE_PRIMARY_4 |
| 5 | 五年级 | 小学五年级 | GRADE_PRIMARY_5 |
| 6 | 六年级 | 小学六年级 | GRADE_PRIMARY_6 |
| 7 | 初一 | 初中一年级 | GRADE_MIDDLE_1 |
| 8 | 初二 | 初中二年级 | GRADE_MIDDLE_2 |
| 9 | 初三 | 初中三年级 | GRADE_MIDDLE_3 |
| 10 | 高一 | 高中一年级 | GRADE_HIGH_1 |
| 11 | 高二 | 高中二年级 | GRADE_HIGH_2 |
| 12 | 高三 | 高中三年级 | GRADE_HIGH_3 |

取值范围：1 ~ 12

源码：`Constants/GradeConstants.cs`

#### ClassificationConstants -- 分类

| 值 | 中文名 | 英文名 |
|----|--------|--------|
| 1 | 错题 | MISTAKE |
| 2 | 作业 | HOMEWORK |

源码：`Constants/ClassificationConstants.cs`

#### UploadStatusConstants -- 上传状态

| 值 | 中文名 | 英文名 |
|----|--------|--------|
| 1 | 待处理 | PENDING |
| 2 | 处理中 | PROCESSING |
| 3 | 已完成 | COMPLETED |
| 4 | 处理失败 | FAILED |
| 5 | 已退回 | RETURNED |

源码：`Constants/UploadStatusConstants.cs`

#### ReviewStatusConstants -- 审核状态

| 值 | 中文名 | 英文名 |
|----|--------|--------|
| 1 | 待审核 | PENDING_REVIEW |
| 2 | 已确认 | CONFIRMED |
| 3 | 已驳回 | REJECTED |

源码：`Constants/ReviewStatusConstants.cs`

#### ErrorTypeConstants -- 错误类型

| 值 | 中文名 | 英文名 |
|----|--------|--------|
| 1 | 概念理解 | CONCEPT |
| 2 | 计算错误 | CALCULATION |
| 3 | 审题不清 | MISREAD |
| 4 | 思路错误 | METHOD |
| 5 | 步骤遗漏 | OMISSION |
| 6 | 其他 | OTHER |

取值范围：1 ~ 6

源码：`Constants/ErrorTypeConstants.cs`

### 8.2 共享服务

| 组件 | 路径 | 说明 |
|------|------|------|
| S3OssService | `Oss/S3OssService.cs` | S3 兼容的对象存储服务，用于上传/下载/删除文件 |
| DatabaseInitializer | `Database/DatabaseInitializer.cs` | 数据库自动迁移与初始化工具 |
