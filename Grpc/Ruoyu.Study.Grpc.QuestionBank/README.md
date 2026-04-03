# QuestionBank 题库服务

## 项目概述

QuestionBank 是基于 gRPC 的统一题库管理微服务，整合了原 Library（题库）和 Mistake（错题本）功能，提供题目管理、知识点管理、错题管理和题目-知识点关联管理功能。

## 技术栈

- **框架**: .NET 8 + gRPC
- **数据库**: PostgreSQL (单库设计)
- **ORM**: Entity Framework Core 8.0 + Npgsql
- **对象存储**: MinIO (S3 兼容)
- **架构**: DDD (领域驱动设计)

## 项目结构

```
Ruoyu.Study.Grpc.QuestionBank/
├── Ruoyu.Study.QuestionBank.Contract    # gRPC 协议定义和 DTO
├── Ruoyu.Study.QuestionBank.Database    # 数据访问层 (EF Core, Entity, MinIO OSS)
├── Ruoyu.Study.QuestionBank.Domain      # 领域逻辑 (Services)
├── Ruoyu.Study.QuestionBank.Service    # gRPC 服务实现
└── Ruoyu.Study.QuestionBank.Host      # 应用入口
```

## 核心功能

### 1. 题目管理 (Question)

| 功能 | 说明 |
|------|------|
| 添加题目 | 创建新题目，支持图片和文本内容 |
| 查询题目 | 根据 ID 获取题目详情 |
| 搜索题目 | 支持按关键字、难度等级、题目类型筛选 |
| 删除题目 | 删除指定题目 |
| 批量获取 | 根据 ID 列表批量获取题目 |

### 2. 知识点管理 (Knowledge)

| 功能 | 说明 |
|------|------|
| 添加知识点 | 创建知识点，支持层级结构 |
| 更新知识点 | 修改知识点信息 |
| 删除知识点 | 删除知识点（被引用时不可删除） |
| 查询知识点 | 根据 ID 获取详情 |
| 获取子知识点 | 获取指定父知识点的所有子节点 |
| 模糊搜索 | 根据名称模糊匹配知识点 |
| 分页查询 | 支持按年级、学科分页查询 |

### 3. 题目-知识点关联 (QuestionKnowledge)

| 功能 | 说明 |
|------|------|
| 批量打标签 | 批量将知识点关联到题目 |
| 获取题目知识点 | 获取指定题目的所有关联知识点 |
| 获取知识点题目 | 获取关联到指定知识点的所有题目 |
| 移除关联 | 移除题目的所有知识点关联 |

### 4. 错题管理 (Mistake)

| 功能 | 说明 |
|------|------|
| 添加错题 | 记录学生错题 |
| 查询错题 | 根据学生ID获取错题列表 |
| 更新错题 | 修改错题信息 |
| 删除错题 | 删除错题记录 |
| 归档错题 | 将错题标记为已掌握 |

### 5. 错题分析 (Mistake Analysis)

| 功能 | 说明 |
|------|------|
| 分析错因 | 自动分析错误类型 |
| 关联知识点 | 获取错题关联的知识点 |
| 记录处理过程 | 记录学生的错题学习过程 |

## 数据库设计

### 单库设计 (ruoyu_study_questionbank)

所有数据存储在单一 PostgreSQL 数据库中：

```sql
-- knowledge 知识点表
knowledge (
    id              VARCHAR(36) PRIMARY KEY,
    parent_id       VARCHAR(36) REFERENCES knowledge(id),
    name            VARCHAR(255) NOT NULL UNIQUE,
    description     TEXT,
    created_by      VARCHAR(36),
    created_at      TIMESTAMP WITH TIME ZONE,
    is_referenced   BOOLEAN,
    subject         INT,
    grade           INT,
    updated_by      VARCHAR(36),
    updated_at      TIMESTAMP WITH TIME ZONE
)

-- question 题目表
question (
    id              VARCHAR(36) PRIMARY KEY,
    created_at      TIMESTAMP WITH TIME ZONE,
    updated_at      TIMESTAMP WITH TIME ZONE,
    level           INT,
    type            INT,
    width           INT,
    height          INT,
    picture_path    VARCHAR(500),     -- MinIO 对象路径
    content         TEXT,
    user_id         VARCHAR(36),
    student_id      VARCHAR(36),
    mistake_id      VARCHAR(36),
    subject         INT NOT NULL,
    grade           INT NOT NULL
)

-- mistake 错题表
mistake (
    id              VARCHAR(36) PRIMARY KEY,
    student_id      VARCHAR(36) NOT NULL,
    subject         INT,
    grade           INT,
    date            TIMESTAMP WITH TIME ZONE,
    image_path      VARCHAR(500),
    thumb_path      VARCHAR(500),
    content         TEXT,
    correct_answer  VARCHAR(500),
    student_answer  VARCHAR(500),
    type            INT,
    library_id      VARCHAR(36),
    comments         TEXT,
    is_archived     BOOLEAN,
    created_at      TIMESTAMP WITH TIME ZONE,
    updated_at      TIMESTAMP WITH TIME ZONE
)

-- question_knowledge 题目知识点关联表
question_knowledge (
    id              VARCHAR(36) PRIMARY KEY,
    question_id     VARCHAR(36) REFERENCES question(id) ON DELETE CASCADE,
    knowledge_id    VARCHAR(36) REFERENCES knowledge(id) ON DELETE CASCADE,
    weight          DOUBLE PRECISION DEFAULT 1.0
)

-- process_log 错题处理日志表
process_log (
    id              VARCHAR(36) PRIMARY KEY,
    mistake_id      VARCHAR(36) REFERENCES mistake(id) ON DELETE CASCADE,
    action          INT,
    details         TEXT,
    created_at      TIMESTAMP WITH TIME ZONE
)
```

## 对象存储 (MinIO)

图片等二进制文件存储在 MinIO 中，数据库只存储对象路径。

### 存储路径格式

```
{year}/{month}/{day}/{guid}/{filename}
```

## gRPC API 端口

- **gRPC**: `:50053`
- **gRPC-Web**: 通过 HTTP/1.1 访问 gRPC

## 配置项

### 数据库连接

```json
{
  "ConnectionStrings": {
    "Default": "Host=localhost;Database=ruoyu_study_questionbank;Username=postgres;Password=postgres"
  }
}
```

### MinIO OSS

```json
{
  "Oss": {
    "Endpoint": "localhost:9000",
    "AccessKey": "minioadmin",
    "SecretKey": "minioadmin",
    "BucketName": "ruoyu-study"
  }
}
```

## Docker 部署

### PostgreSQL

```bash
docker run -d \
  --name postgres_questionbank \
  -e POSTGRES_DB=ruoyu_study_questionbank \
  -e POSTGRES_USER=postgres \
  -e POSTGRES_PASSWORD=postgres \
  -p 5432:5432 \
  -v postgres_data:/var/lib/postgresql/data \
  postgres:16
```

### MinIO

```bash
docker run -d \
  --name minio_questionbank \
  -p 9000:9000 \
  -p 9001:9001 \
  -e MINIO_ROOT_USER=minioadmin \
  -e MINIO_ROOT_PASSWORD=minioadmin \
  -v minio_data:/data \
  minio/minio server /data --console-address ":9001"
```

## 启动要求

1. **PostgreSQL**: 必须先启动 PostgreSQL 服务
2. **MinIO**: 必须先启动 MinIO 服务
3. **自动建库**: 程序启动时自动创建数据库和表结构

## 学科枚举

| 值 | 学科 |
|----|------|
| 1 | 语文 |
| 2 | 数学 |
| 3 | 英语 |
| 4 | 物理 |
| 5 | 化学 |
| 6 | 生物 |
| 7 | 历史 |
| 8 | 地理 |
| 9 | 政治 |

## 题目类型枚举

| 值 | 类型 |
|----|------|
| 1 | 选择题 |
| 2 | 填空题 |
| 3 | 解答题 |
| 4 | 判断题 |

## 难度等级

| 值 | 等级 |
|----|------|
| 1 | 入门 |
| 2 | 基础 |
| 3 | 中等 |
| 4 | 困难 |
| 5 | 挑战 |

## 错题类型枚举

| 值 | 类型 |
|----|------|
| 1 | 理解错误 |
| 2 | 计算错误 |
| 3 | 记忆错误 |
| 4 | 概念混淆 |
| 5 | 其他 |
