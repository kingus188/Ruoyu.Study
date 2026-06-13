# ruoyu.docretrieval 文档结构重组计划

## Summary

- 目标：重新梳理 `src/services/ruoyu.docretrieval/docs`，不再按“文档类型（requirements / process / spec / checklist / tasks）”横向组织，而改为按“功能模块”纵向组织。
- 核心判断：当前文档内容已经比较完整，但同一模块的信息被分散在 [README.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/README.md)、[requirements.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/requirements.md)、[process.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/process.md)、[spec.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/spec.md) 中，导致阅读路径按“文档体裁”而不是按“能力模块”展开。
- 重组原则：
  - 每个大的功能模块一个独立文件夹
  - 模块内同时容纳需求、流程、接口、技术细节
  - 跨模块内容单独收敛到 `architecture/` 与 `delivery/`
  - ADR 保持独立，但迁入更清晰的架构目录下

## Current State Analysis

### 现有文档结构问题

- 当前入口 [README.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/README.md) 是按"文档类型"导航：
  - `requirements.md`
  - `process.md`
  - `spec.md`
  - `checklist.md`
  - `tasks.md`
  - `adr/`
- 这种组织方式适合 Spec 阶段写作，但不适合后续长期维护，因为一个功能模块的信息被拆散到多个文件中。

### 当前已识别出的“大功能模块”

基于现有内容，真正稳定的大模块不是按技术层，而是按业务能力边界：

1. **文档导入模块**
   - 上传文档
   - 导入任务受理
   - 异步解析 / OCR / 建索引
   - 导入状态查看
   - 重名 / 重文件 / 加密文件校验
2. **文档管理模块**
   - 文档列表
   - 元数据修改
   - 文档删除
   - 删除后的索引与文件清理
3. **查询定位模块**
   - 单词查询
   - 短语查询
   - 精确检索
   - 语义召回
   - 排序 / 去重 / 分页 / 锚点返回

### 当前属于“跨模块支撑”的内容

这些内容重要，但不应硬塞进某个功能模块目录：

- 服务总体定位、范围、术语
- 分层架构
- 数据模型
- OpenSearch / Qdrant / SeaweedFS / PostgreSQL 轮询等基础设施决策
- 阶段任务、验收清单、流程规范
- ADR 决策记录

### 当前文件与模块的内容分布

- [requirements.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/requirements.md)
  - 同时包含服务定位、导入、管理、查询三类能力
- [process.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/process.md)
  - 已经天然分成四条流：导入、查询、修改元数据、删除
  - 其中“修改元数据”和“删除”应并入文档管理模块
- [spec.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/spec.md)
  - 同时包含：
    - 总体架构
    - 文档解析
    - 精确检索
    - 语义召回
    - Web 管理接口
    - gRPC 查询接口
    - 数据模型
    - 技术选型
    - 实施路径
- [tasks.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/tasks.md) 与 [checklist.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/checklist.md)
  - 属于交付治理文档，不属于功能模块文档
- `adr/*.md`
  - 明确是架构层文档，应该保留独立体系

## Proposed Changes

### 1. 目标目录结构

建议将 `docs/` 重构为以下结构：

```text
src/services/ruoyu.docretrieval/docs/
├── README.md
├── overview/
│   ├── README.md
│   ├── service-scope.md
│   └── glossary.md
├── modules/
│   ├── ingestion/
│   │   ├── README.md
│   │   ├── requirements.md
│   │   ├── process.md
│   │   ├── interfaces.md
│   │   └── technical-design.md
│   ├── management/
│   │   ├── README.md
│   │   ├── requirements.md
│   │   ├── process.md
│   │   ├── interfaces.md
│   │   └── technical-design.md
│   └── retrieval/
│       ├── README.md
│       ├── requirements.md
│       ├── process.md
│       ├── grpc-contract.md
│       ├── exact-search.md
│       ├── semantic-retrieval.md
│       └── ranking-pagination.md
├── architecture/
│   ├── README.md
│   ├── system-architecture.md
│   ├── parsing-and-anchor-model.md
│   ├── data-model.md
│   ├── storage-and-indexing.md
│   └── adr/
│       ├── README.md
│       ├── 0001-record-architecture-decisions.md
│       ├── 0002-language-stack.md
│       ├── 0003-vector-database.md
│       ├── 0004-document-storage.md
│       └── 0005-ingestion-queue.md
└── delivery/
    ├── README.md
    ├── checklist.md
    ├── tasks.md
    └── spec-process.md
```

### 2. 模块划分决策

#### 2.1 文档导入模块 `modules/ingestion/`

范围：

- 文档上传
- 同步校验
- 导入任务受理
- 异步解析 / OCR / 建索引
- 导入状态查看

来源文件：

- [requirements.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/requirements.md) 中上传、支持类型、去重、加密校验相关段落
- [process.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/process.md) 中“4.1 文档导入流”
- [spec.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/spec.md) 中文档解析层、上传接口、导入任务表、队列机制相关部分

拆分思路：

- `requirements.md`：只保留导入能力的业务约束
- `process.md`：导入流状态机与异常分支
- `interfaces.md`：上传接口、状态查看接口
- `technical-design.md`：解析器、OCR、任务队列、任务状态模型

#### 2.2 文档管理模块 `modules/management/`

范围：

- 文档列表
- 文档状态查看（管理视角）
- 元数据修改
- 硬删除
- 删除后的清理语义

来源文件：

- [requirements.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/requirements.md) 中文档列表、元数据修改、删除相关段落
- [process.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/process.md) 中“4.3 修改文档元数据流”“4.4 删除文档流”
- [spec.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/spec.md) 中 Web 管理接口、删除语义、文档表结构相关部分

拆分思路：

- `requirements.md`：管理能力边界与业务规则
- `process.md`：修改 / 删除流程与状态约束
- `interfaces.md`：列表、删除、修改元数据、状态查看接口
- `technical-design.md`：删除一致性、元数据同步更新、数据库与索引清理

#### 2.3 查询定位模块 `modules/retrieval/`

范围：

- 单词查询
- 短语查询
- 精确检索
- 语义召回
- 混合检索
- 排序、去重、分页、高亮、锚点返回

来源文件：

- [requirements.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/requirements.md) 中查询定位接口、业务验收口径、查询约束
- [process.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/process.md) 中“4.2 查询定位流”
- [spec.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/spec.md) 中精确检索层、语义召回层、gRPC 协议、排序与分页规则

拆分思路：

- `requirements.md`：查询能力的业务期待与返回语义
- `process.md`：查询流、去重、排序、过滤、无命中处理
- `grpc-contract.md`：proto、消息、错误码、分页游标
- `exact-search.md`：OpenSearch 索引设计、短语 / 单词查询规则
- `semantic-retrieval.md`：Embedding、Qdrant、混合召回
- `ranking-pagination.md`：排序、去重、翻页、偏移高亮

### 3. 跨模块文档收敛

#### 3.1 `overview/`

用途：

- 放服务总述，不放模块细节

建议文件：

- `service-scope.md`
  - 服务定位
  - 对内 / 对外边界
  - 非目标能力
- `glossary.md`
  - Document / Anchor / Segment / Occurrence / IngestionJob 等术语

来源：

- [requirements.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/requirements.md) 的“业务背景、服务定位、术语”
- [spec.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/spec.md) 的“概述、术语表”

#### 3.2 `architecture/`

用途：

- 收纳跨模块的技术主干

建议文件：

- `system-architecture.md`
  - 整体分层
  - gRPC / Web Admin / 解析 / 检索 / 向量层关系
- `parsing-and-anchor-model.md`
  - 句子切分
  - 题目边界识别
  - OCR 后处理
  - Anchor 模型
- `data-model.md`
  - Document / Page / Segment / Question / Occurrence / IngestionJob
- `storage-and-indexing.md`
  - PostgreSQL
  - OpenSearch
  - Qdrant
  - SeaweedFS

来源：

- [spec.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/spec.md) 的第 3、4、6 节
- 当前 `adr/` 目录整体迁入 `architecture/adr/`

#### 3.3 `delivery/`

用途：

- 保留交付治理，而不是功能说明

建议文件：

- `checklist.md`：从现有 [checklist.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/checklist.md) 迁移
- `tasks.md`：从现有 [tasks.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/tasks.md) 迁移
- `spec-process.md`
  - 说明：何时改 overview、何时改 modules、何时改 architecture、何时新增 ADR

### 4. 顶层 README 重写策略

需要重写 [README.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/README.md)，让它变成新的“模块入口页”，不再按旧文件名导航。

新 README 需要包含：

- 服务一句话定位
- 当前阶段说明
- 新目录树
- 按模块导航
- 按角色导航
  - 业务读者先看什么
  - 研发读者先看什么
  - 架构读者先看什么
  - 执行者先看什么
- 文档维护规则

### 5. 旧文件处理策略

不建议直接保留当前 `requirements.md / process.md / spec.md` 作为主入口继续并存，否则会形成双入口和内容漂移。

推荐处理：

- 将当前内容迁移拆分到新结构
- 原顶层旧文件改成“兼容跳转说明”或直接移除
- 若保留兼容文件，则其内容只应包含：
  - 该文件已拆分
  - 新目录路径
  - 迁移说明

### 6. 链接与引用更新范围

这次重构不仅是移动文件，还要更新内部链接：

- `README.md` 中全部导航链接
- 各模块内互链
- `checklist.md`、`tasks.md`、ADR 中对旧路径的引用
- [spec.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/spec.md) 当前对旧计划文档、旧配套文档的引用
- ADR 中对 [checklist.md](file:///d:/Code/Ruoyu.Study/src/services/ruoyu.docretrieval/docs/checklist.md) 的锚点引用

## Assumptions & Decisions

### 已确认决策

- 本次重组目标是**按功能模块组织**，不是简单移动文件。
- “大的功能模块”按能力边界划分，而不是按协议、数据库、中间件划分。
- 当前 `checklist.md / tasks.md / adr/` 不应硬塞进功能模块目录，它们属于跨模块治理与架构层文档。
- 重组后应该避免继续保留“requirements/process/spec 三个顶层主文件并行作为主入口”。

### 分类决策

- 模块层：`ingestion / management / retrieval`
- 总览层：`overview`
- 架构层：`architecture`
- 交付层：`delivery`

### 明确不做

- 不按文档格式拆目录（PDF / Word / PPT）
- 不按技术组件拆成功能模块（OpenSearch / Qdrant / PostgreSQL / SeaweedFS）
- 不保留双套主结构长期并存
- 不让 README 继续只充当“旧式文件清单”

## Verification Steps

### 结构验证

- 新 README 能在 1 层内导航到所有模块
- 每个大模块都有独立文件夹
- 任一模块读者进入该模块目录后，能看到：
  - 这个模块做什么
  - 业务规则是什么
  - 主要流程是什么
  - 暴露什么接口
  - 技术如何实现

### 内容验证

- 现有顶层文档的核心信息全部有去处，没有丢段
- 不再出现“要理解一个模块，必须在顶层来回翻 requirements/process/spec”的情况
- 跨模块技术内容只保留在 `architecture/`
- 交付类内容只保留在 `delivery/`

### 链接验证

- 所有 Markdown 相对链接可用
- ADR 对 checklist / architecture 的引用可跳转
- README 中的目录树与真实目录一致

### 最终验收口径

- 文档组织从“按写作文体”转为“按功能模块”
- 新成员能先按模块读文档，再按需要下钻到架构与任务层
- 顶层目录不再堆积多个混合大文件
