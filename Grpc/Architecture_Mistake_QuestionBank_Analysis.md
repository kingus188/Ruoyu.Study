# 错题与题库服务架构分析与设计指南

## 背景问题
在当前的 `Ruoyu.Study.Grpc.Mistake` 服务的实体 `MistakeEntity.cs` 中，包含了 `Content`（题目内容）、`CorrectAnswer`（正确答案）、`StudentAnswer`（学生答案）等字段，并设置了 `[MaxLength(500)]` 的限制。

## 分析 1：字段长度的必要性与局限
- **长度 500 的局限性**：在教育场景下，特别是解答题、语文英语阅读或包含 LaTeX 数学公式、Markdown 排版的文本，500 个字符的限制极易被突破。同时 OCR 识别的冗余字符也会占用大量空间。
- **改进建议**：对于长文本字段，应该移除 `[MaxLength]` 限制，使其映射为无限制的文本字段（如 `nvarchar(max)` 或 `text`），以防止插入截断或异常。

## 分析 2：微服务边界与野生题目处理工作流 (Mistake vs QuestionBank)

**核心业务决策：所有学生上传的题目，首先作为“野生错题”进入 Mistake 服务，处于初始状态。必须经过系统自动处理（AI匹配）或人工介入处理后，才能成为正式错题，或与 QuestionBank 中的标准题目进行关联。**

基于上述业务决策，**强烈建议 `Mistake` 和 `QuestionBank` 保持为两个独立的微服务**。

### 为什么必须保持分离？
1. **数据质量隔离**：学生刚上传的野生题目通常包含 OCR 识别错误、排版混乱、甚至无意义的废弃图片。Mistake 服务作为缓冲层，吸收这些“脏数据”；而 QuestionBank 作为基础设施，必须保持数据的高质量和结构化。如果合并，题库表将被大量垃圾数据污染。
2. **生命周期不同**：Mistake 管理的是“用户行为状态机”（上传 -> 待处理 -> 已关联 -> 已消灭）；QuestionBank 管理的是“静态内容资产”（录入 -> 审核 -> 检索）。

### 推荐的架构工作流 (Workflow)

#### 阶段 1：数据摄入 (Ingestion)
- 学生上传题目。
- **Mistake 服务**创建错题记录：
  - `Status` = `Pending` (初始待处理状态)。
  - `OriginalImages` = 存储学生上传的原始图片素材（包括题目本身、学生的作答过程、老师批改的痕迹等，通常直接拍照上传）。如果是多张图片，可存储为 JSON 数组或逗号分隔的字符串。
  - `QuestionId` = `null` (暂无关联)。
  - **(关键点)**：此处绝对不定义 `Content` 和 `CorrectAnswer` 字段。错题服务在初始阶段只负责记录“学生上传的图像素材”。

#### 阶段 2：处理与净化 (Processing)
- **自动匹配**：后台服务识别 `OriginalImages` 中的文字，调用 `QuestionBank` 的检索接口。若相似度极高，则找到对应的 `QuestionId`。
- **人工转正**：若为全新题目，教师或运营人员根据图片素材在后台录入完整的题目排版和标准答案。随后调用 `QuestionBank` 的接口，将其作为一道新题录入题库，生成新的 `QuestionId`。

#### 阶段 3：状态流转 (Resolution)
- **Mistake 服务**更新原错题记录：
  - 填入确定的 `QuestionId`。
  - `Status` 更新为 `Processed` (已处理) 或 `Associated` (已关联)。
  - **(架构优化)**：因为错题服务从一开始就没有设计 `Content` 和 `CorrectAnswer`，所以无需清理逻辑。所有的题干和正确答案天然且唯一地存在于 QuestionBank 服务中。

### 最终的数据库架构建议 (性能与扩展性优先)

#### 1. 题库微服务 (Question Service) - 垂直拆表
- **`Question` 表 (核心检索表)**：存储 `Id`, `Subject`, `Grade`, `Type`, `DifficultyLevel`, `SourceType` (官方/私有)。
- **`QuestionContent` 表 (内容详情表)**：存储 `QuestionId`, `Content` (题干), `CorrectAnswer` (标准答案), `Analysis` (解析) 等无长度限制的长文本。

#### 2. 错题微服务 (Mistake Service) - 状态机核心
- **`Mistake` 表 (核心检索表)**：存储 `Id`, `StudentId`, `QuestionId` (可空), `Subject`, `Status`, `MistakeType`。体积小，查询极快。
- **`MistakeDetail` 表 (错题详情表)**：存储 `MistakeId`, `OriginalImages` (原始上传图片素材), `Comments`。完全剥离标准题干与标准答案，甚至不再需要单独的文字版学生答案字段。
