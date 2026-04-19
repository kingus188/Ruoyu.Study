# 错题与题库服务架构分析与设计指南

## 背景问题
在当前的 `Ruoyu.Study.Grpc.Mistake` 服务的实体 `MistakeEntity.cs` 中，包含了 `Content`（题目内容）、`CorrectAnswer`（正确答案）、`StudentAnswer`（学生答案）等字段，并设置了 `[MaxLength(500)]` 的限制。

## 分析 1：字段长度的必要性与局限
- **长度 500 的局限性**：在教育场景下，特别是解答题、语文英语阅读或包含 LaTeX 数学公式、Markdown 排版的文本，500 个字符的限制极易被突破。同时 OCR 识别的冗余字符也会占用大量空间。
- **改进建议**：对于长文本字段，应该移除 `[MaxLength]` 限制，使其映射为无限制的文本字段（如 `nvarchar(max)` 或 `text`），以防止插入截断或异常。

## 分析 2：字段归属与架构设计（野生题目 vs 官方题库）
当前的错题表既关联了 `QuestionId`，又自带了 `Content` 和 `CorrectAnswer`，导致了“官方题库冗余”和“单表体积过大”的架构坏味道。

**核心设计原则：万物皆题库**
不要在“错题表”里为了“学生自己上传的野生题目”留冗余字段。把学生上传的“野生题目”，在上传的那一刻，就静默地作为一道新题写入到“题库服务”中。

### 推荐的数据库架构设计 (性能优先)

#### 1. 题库微服务 (Question Service) - 垂直拆表
- **`Question` 表 (核心检索表)**：存储 `Id`, `Subject`, `Grade`, `Type`, `DifficultyLevel`, `SourceType` (1=官方, 2=野生), `OwnerStudentId` (野生题所有者)。
- **`QuestionContent` 表 (内容详情表)**：存储 `QuestionId`, `Content`, `CorrectAnswer`, `Analysis`, `ImagePaths` 等长文本。

#### 2. 错题微服务 (Mistake Service) - 极致精简
- **`Mistake` 表 (核心检索表)**：存储 `Id`, `StudentId`, `QuestionId`, `Subject`, `Grade`, `Status`, `MistakeType`, `Date`。没有长文本，查询极快。
- **`MistakeDetail` 表 (错题详情表)**：存储 `MistakeId`, `StudentAnswer`, `StudentImagePaths`, `Comments`。

### 性能收益
将大文本从核心查询表中剥离（垂直拆分），且把“静态实体（题目）”和“行为关联（错题）”分离后，错题列表的查询（最高频操作）只需扫描体积极小的 `Mistake` 表，内存命中率和 I/O 效率将达到最优。
