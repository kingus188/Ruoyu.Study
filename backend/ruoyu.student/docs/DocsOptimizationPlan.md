# ruoyu.student 文档优化评估与执行方案

## 1. 文档目标

本文档用于回答 5 个问题：

1. 当前 `backend/ruoyu.student/docs` 的文档覆盖是否充足
2. 非集成功能文档是否应迁移到与 `Integration` 同级的独立目录
3. 根目录粗粒度文档是否应精简和拆分
4. 数据库文档最终应集中存储还是下沉到各功能模块
5. 以上调整应如何分阶段落地执行

本文档是执行文档，不是讨论稿。后续文档整理工作应以此为基准推进。

---

## 2. 当前现状评估

### 2.1 现有文档结构

当前 `docs` 由三层组成：

- 根目录总览文档
- 非集成功能块文档
- `Integration` 集成功能块文档

根目录当前核心文档包括：

- `README.md`
- `Requirements.md`
- `Design.md`
- `database.md`
- `SystemContext.md`
- `Integration.md`
- `KeyFlows.md`
- `DataOwnership.md`
- `DotNetCodingPolicy.md`

非集成功能块当前包括：

- `StudentProfile`
- `StudentUserMapping`
- `StudentOpenSubject`
- `ImageUpload`
- `OssManagement`
- `VlImageAnalysis`

集成功能块当前包括：

- `Portals`
- `Mistake`
- `Homework`
- `Identity`
- `Oss`
- `VlProvider`

### 2.2 完整性结论

总体判断：**文档体系已经具备较强的结构化基础，但完整性仍然不是“充分且闭环”的状态。**

优点：

- 已形成“顶层总览 + 功能点 6 件套 + Integration 交互层”的清晰框架
- 上传、分析、错题集成、OSS 管理等主线能力覆盖较完整
- 关键跨服务边界已开始从顶层总览中独立出来

不足：

- 文档范围与需求范围不完全一致
- 根目录总览文档重复较多
- 数据库信息重复分散且已出现事实漂移
- 非集成功能文档仍按旧目录散落，和 `Integration` 层级不对称
- 顶层与子目录索引存在少量不一致

### 2.3 评估清单

#### A. 覆盖已较完整的部分

- 学生档案：创建、查询、更新、等级计算
- 学生与 Identity 账户映射
- 开放学科查询与设置
- 上传记录、图片旋转、图片指纹、指纹清理
- OSS 管理
- VL 分析链路
- 与 Portal / Mistake / Homework / Identity / OSS / VL 的系统集成文档层

#### B. 明显不足的部分

- 顶层旧文档仍混入已明确废弃或不在当前范围内的历史内容，影响当前能力边界判断
- 根目录 `Requirements.md` 与 `Design.md` 承载了过多实现细节，导致和模块文档重复
- `database.md` 与多个模块 DESIGN 文档重复描述同一批表结构，且内容已出现不一致
- `Integration` 总入口与功能块入口存在少量索引偏差

#### C. 可优化方向

- 补齐缺失能力域的模块化文档
- 从顶层旧文档中清理已明确不在当前范围内的历史内容
- 将非集成功能文档收敛到独立目录
- 将根目录文档压缩为“总览 / 导航 / 统一事实源”
- 将数据库事实源统一收口，模块文档只保留用法说明
- 将“已实现 / 部分实现 / 规划中”状态显式标注，避免读者误判

---

## 3. 非集成功能文档结构调整规划

### 3.1 是否需要迁移

结论：**需要迁移。**

当前问题不是文档数量不够，而是结构层级不对称：

- `Integration` 已经是独立目录
- 非集成功能点仍散落在多个旧业务目录下
- 根目录同时承担“总览”和“功能块入口”的职责，导致导航噪音偏大

参考 `backend/ruoyu.docretrieval/docs/modules` 的组织方式，`ruoyu.student/docs` 也应形成：

- 根目录：只负责总览和统一事实源
- `Integration/`：只负责外部系统交互
- 一个与 `Integration/` 同级的非集成功能目录：只负责内部业务能力

### 3.2 推荐方案

推荐新增：

```text
backend/ruoyu.student/docs/
├── modules/
└── Integration/
```

其中：

- `modules/` 存放所有**非集成功能点**
- `Integration/` 继续存放所有**外部系统交互功能点**

### 3.3 是否要完全照搬 docretrieval/modules

结论：**原则照搬，目录层次不完全照搬。**

`docretrieval/docs/modules` 的优点应复用：

- 根 README 单一入口
- 功能点固定 6 件套
- 文档边界清楚
- 每个功能点可独立交付和验证

但 `ruoyu.student` 体量更大，功能点更多，不建议完全扁平铺在 `modules/` 下一层。

推荐结构：

```text
backend/ruoyu.student/docs/
├── modules/
│   ├── StudentProfile/
│   │   ├── StudentCreate/
│   │   ├── StudentQuery/
│   │   ├── StudentUpdate/
│   │   └── LevelCalculation/
│   ├── StudentUserMapping/
│   │   └── UserStudentLink/
│   ├── StudentOpenSubject/
│   │   ├── AvailableSubjectList/
│   │   ├── OpenSubjectQuery/
│   │   └── OpenSubjectSet/
│   ├── ImageUpload/
│   │   ├── UploadRecord/
│   │   ├── ImageRotation/
│   │   ├── ImageFingerprint/
│   │   └── FingerprintCleanup/
│   ├── OssManagement/
│   │   ├── OssObjectList/
│   │   ├── OssObjectMove/
│   │   ├── OssObjectDelete/
│   │   └── OssPathQuery/
│   ├── VlImageAnalysis/
│   │   ├── VlAnalyzer/
│   │   ├── UploadAnalysisWorker/
│   │   ├── ManualAnalyze/
│   │   └── MistakeIntegration/
│   └── ...
└── Integration/
```

### 3.4 可行性分析

可行性高，原因如下：

- 当前大多数非集成功能点已天然按业务域分组
- 现有文档已经是“功能点目录 + 6 件套”结构，迁移成本主要是目录和导航更新
- 与 `Integration` 并列后，读者可以立刻区分“内部能力”和“外部交互”
- 后续补充当前有效范围内的新能力域时也更自然

风险点：

- 大量相对路径链接需要一起更新
- 根 README 和顶层总览文档入口需要同步重写
- 若直接搬迁但不重构根目录文档，重复问题仍会残留

### 3.5 实施方案

#### 阶段 1：建新结构，不改正文

- 新建 `docs/modules/`
- 在 `modules/` 下按业务域创建新目录
- 保持原功能点 6 件套原样迁入
- 先保证目录落位正确

#### 阶段 2：统一入口

- 更新根 `README.md`
- 将根 README 的“模块目录”改为：
  - `modules/`
  - `Integration/`
  - 顶层总览文档

#### 阶段 3：修正内部链接

- 统一所有 `01-FEATURE.md` 的文档索引链接
- 统一所有顶层导航到新路径

#### 阶段 4：补齐缺失能力域

- 仅补充当前已确认属于 `ruoyu.student` 范围内、且确有代码与文档需求支撑的能力域
- 不把已明确废弃或不在当前范围内的历史功能重新纳入模块规划

---

## 4. 根目录文档精简优化方案

### 4.1 是否需要精简

结论：**需要。**

当前根目录文档过重，存在两个问题：

- 根目录文档承载了过多实现性内容
- 根目录文档之间边界不够硬，产生重复

### 4.2 当前根目录文档问题

#### `README.md`

- 当前已经承担总入口角色，这一点应保留
- 但后续应只保留导航，不再重复解释模块内部细节

#### `Requirements.md`

- 当前粒度过粗
- 同时承载服务范围、业务需求和部分历史残留描述
- 与模块 FEATURE/SPEC 的边界过于重叠

#### `Design.md`

- 当前同时承载：
  - 分层架构
  - 数据模型
  - gRPC 契约
  - 业务流程
- 与模块 DESIGN 重复严重

#### `database.md`

- 当前承担统一数据库文档的角色是正确的
- 但内容不完整，且和模块文档存在事实漂移

#### `SystemContext.md / Integration.md / KeyFlows.md / DataOwnership.md`

- 方向是对的
- 但系统边界、流程边界、数据归属之间仍有一定内容重复

### 4.3 精简原则

- 根目录文档只保留“总览、导航、统一事实源”
- 功能点实现细节全部下沉到 `modules/` 或 `Integration/`
- 顶层不再重复写一整套功能需求和详细设计

### 4.4 推荐拆解后的根目录结构

推荐未来结构如下：

```text
backend/ruoyu.student/docs/
├── README.md
├── overview/
│   ├── ServiceScope.md
│   ├── CapabilityMap.md
│   └── CurrentStatus.md
├── architecture/
│   ├── InternalArchitecture.md
│   ├── GrpcContracts.md
│   └── RuntimeComponents.md
├── database/
│   ├── README.md
│   ├── tables/
│   ├── relations.md
│   └── migrations.md
├── SystemContext.md
├── Integration.md
├── KeyFlows.md
├── DataOwnership.md
├── modules/
├── Integration/
└── DotNetCodingPolicy.md
```

### 4.5 各文档职责规划

#### 保留在根目录或顶层目录的文档

- `README.md`：文档地图与阅读入口
- `SystemContext.md`：系统参与者、上下游、定位
- `Integration.md`：集成矩阵、边界总表、失败语义摘要
- `KeyFlows.md`：关键跨服务时序
- `DataOwnership.md`：数据主责、引用规则、双写禁区
- `DotNetCodingPolicy.md`：统一编码规范

#### 建议从 `Requirements.md` 拆出

- `overview/ServiceScope.md`
- `overview/CapabilityMap.md`
- `overview/CurrentStatus.md`

#### 建议从 `Design.md` 拆出

- `architecture/InternalArchitecture.md`
- `architecture/GrpcContracts.md`
- `architecture/RuntimeComponents.md`

---

## 5. 数据库文档存储方案选型

### 5.1 备选方案

#### 方案 A：继续保留统一集中式数据库文档

特点：

- 数据库事实统一收口
- 表结构、索引、约束集中维护
- 各模块只引用，不重复复制

#### 方案 B：把数据库相关内容拆入各功能模块

特点：

- 模块自包含
- 读者看单模块时无需跳转
- 但容易重复和漂移

### 5.2 方案结论

结论：**选择方案 A，但做结构化升级。**

也就是：

- 保留统一数据库事实源
- 不再把完整表结构复制到各模块文档
- 模块文档只写“本功能如何使用数据库”

### 5.3 选型理由

#### 选择统一事实源的原因

- 当前重复已经造成不一致
- 上传、指纹、开放学科、映射等表会被多个模块共同引用
- 数据库结构本身属于跨模块共享事实，不适合各模块各自维护一份
- 统一文档更利于和迁移脚本、实体模型、索引设计保持一致

#### 不选择模块分散式的原因

- 同一张表会在多个模块中反复出现
- 后续字段变更时容易漏改
- 读者会遇到“不同模块说法不同”的情况

### 5.4 最终存储方案

采用“集中存储 + 模块引用”的模式：

```text
backend/ruoyu.student/docs/
└── database/
    ├── README.md
    ├── tables/
    │   ├── student_profile.md
    │   ├── student_user_mapping.md
    │   ├── student_open_subjects.md
    │   ├── image_upload_record.md
    │   ├── image_fingerprint.md
    │   ├── check_in.md
    │   └── check_in_item.md
    ├── relations.md
    └── migrations.md
```

模块文档中只保留如下信息：

- 依赖哪些表
- 依赖哪些字段
- 哪些索引影响本功能
- 哪些事务边界和删除策略与本功能有关
- 统一数据库文档链接

### 5.5 执行步骤

#### 步骤 1：校正统一数据库事实源

- 以代码实体、迁移、当前实现为准
- 补齐遗漏表
- 修正字段与索引漂移

#### 步骤 2：将 `database.md` 结构化

- 拆为 `database/README.md + tables/* + relations.md + migrations.md`
- 或在过渡阶段保留旧文件并增加新目录入口

#### 步骤 3：清理模块 DESIGN 中的重复表结构

- 删除完整字段表、完整 DDL、整表索引清单
- 保留“本功能数据库依赖”

#### 步骤 4：统一引用方式

- 每个模块 DESIGN 文档都增加“数据库依赖”小节
- 统一链接到对应 `database/tables/*.md`

---

## 6. 分阶段落地执行计划

### 第一阶段：修正入口与事实源

目标：不动大量正文，先把入口和事实收口。

执行项：

1. 修复根 `README.md` 导航
2. 修复 `Integration` 总索引与子目录索引不一致问题
3. 从顶层旧文档中清理已明确不在当前范围内的历史内容
4. 校正统一数据库文档与当前代码的一致性

产出：

- 更新后的根 README
- 更新后的 Integration 索引
- 一版可信的数据库事实源

### 第二阶段：建立新目录骨架

目标：建立未来稳定结构。

执行项：

1. 新建 `docs/modules/`
2. 新建 `docs/database/`
3. 新建 `docs/overview/`
4. 新建 `docs/architecture/`

产出：

- 新目录结构
- 根 README 指向新目录

### 第三阶段：迁移非集成功能文档

目标：让 `modules/` 成为唯一非集成功能层。

执行项：

1. 将 `StudentProfile` 等旧目录迁入 `modules/`
2. 修正全部内部链接
3. 确认每个功能点 6 件套完整

产出：

- `modules/` 目录稳定可用
- 非集成功能与集成层级对齐

### 第四阶段：拆分粗粒度顶层文档

目标：压缩顶层重复。

执行项：

1. 将 `Requirements.md` 拆为更细的总览文档
2. 将 `Design.md` 拆为更细的架构文档
3. 明确每份顶层文档只保留职责范围内内容

产出：

- 精简后的顶层总览
- 更清晰的阅读入口

### 第五阶段：补齐缺失能力域

目标：让目录结构真正覆盖需求范围。

优先补充：

1. 仅补充当前已确认在范围内、且缺少模块化文档承接的能力域
2. 所有新增模块必须以当前代码和当前产品边界为准，不从历史文档倒推出范围

---

## 7. 执行优先级

### P0

- 修复导航不一致
- 校正数据库事实源
- 明确缺失能力域状态

### P1

- 建立 `modules/` 新结构
- 迁移非集成功能文档
- 精简根目录总览文档
- 清理顶层历史残留范围描述

### P2

- 结构化数据库文档
- 对顶层重复内容做统一收敛

---

## 8. 最终结论

### 8.1 完整性结论

当前 `ruoyu.student/docs` 已经具备较好的结构化基础，但还不能认为“文档体系已经充分完备”。其主要问题不在于没有文档，而在于：

- 结构层级不对称
- 顶层文档过重
- 数据库事实分散且漂移
- 顶层旧文档仍混入部分历史范围内容

### 8.2 结构调整结论

应将所有非集成功能点迁移到与 `Integration` 同级的 `modules/` 独立目录中，并继续保留“业务域 -> 功能点 -> 6 件套”的组织方式。

### 8.3 根目录优化结论

根目录应精简为：

- 文档地图
- 系统上下文
- 集成边界
- 关键时序
- 数据归属
- 统一数据库事实源
- 编码规范

其余详细需求与设计应下沉到 `modules/`、`Integration/`、`overview/`、`architecture/`、`database/`。

### 8.4 数据库文档结论

数据库文档应继续采用统一集中式方案，但要升级为结构化统一事实源。模块文档不再复制完整数据库结构，只保留数据库用法与引用。

---

## 9. 执行口径

后续所有文档整理工作，统一遵守以下口径：

- 根目录只保留总览与统一事实源
- 非集成功能统一进入 `modules/`
- 外部系统交互统一进入 `Integration/`
- 数据库事实只维护一份
- 模块文档负责“怎么用”，统一文档负责“是什么”
- 若代码与旧文档冲突，以代码实现为准修正文档

本文件即为后续执行基准。
