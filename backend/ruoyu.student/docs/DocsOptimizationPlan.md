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

当前 `docs` 已基本形成四层结构：

- 根目录总览文档
- `modules/` 非集成功能块文档
- `Integration` 集成功能块文档
- `database/` 统一数据库事实源

根目录当前核心文档包括：

- `README.md`
- `SystemContext.md`
- `Integration.md`
- `KeyFlows.md`
- `DataOwnership.md`
- `DotNetCodingPolicy.md`

根目录当前仍保留 3 份过渡期历史文档：

- `Requirements.md`
- `Design.md`
- `database.md`

非集成功能块当前包括：

- `modules/StudentProfile`
- `modules/StudentUserMapping`
- `modules/StudentOpenSubject`
- `modules/ImageUpload`
- `modules/OssManagement`
- `modules/VlImageAnalysis`

集成功能块当前包括：

- `Portals`
- `Mistake`
- `Homework`
- `Identity`
- `Oss`
- `VlProvider`

统一数据库事实源当前包括：

- `database/README.md`
- `database/tables/*`
- `database/relations.md`
- `database/migrations.md`

### 2.2 完整性结论

总体判断：**文档体系的主骨架已经落地，但仍处于“已完成主体改造、尚未完成收口”的状态。**

优点：

- 已形成“顶层总览 + modules + Integration + database” 的清晰框架
- 上传、分析、错题集成、OSS 管理等主线能力覆盖较完整
- 关键跨服务边界已开始从顶层总览中独立出来
- 非集成功能文档已迁入 `modules/`
- 数据库统一事实源已从 `database.md` 升级为 `database/` 目录

不足：

- `DocsOptimizationPlan.md` 本身曾滞后于当前目录状态，需要持续同步
- 根目录仍保留过渡期历史文档，收口尚未完成
- 数据库新旧两套入口并存，仍需继续降低重复和误导
- 根目录个别文档仍存在指向 `database.md` 的旧入口引用
- 部分 `modules/` 文档内部仍使用 `FEATURE.md`、`SPEC.md` 等旧命名描述自引用文档
- 少量模块 DESIGN 文档的数据库依赖说明格式尚未完全统一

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

- `database/` 已落地，但 `database.md` 仍在过渡期保留，存在双入口认知成本
- `DataOwnership.md` 仍引用 `database.md` 旧入口，未完全收口到 `database/`
- 部分 `modules/` 文档内部仍保留 `FEATURE.md` / `SPEC.md` / `TASKS.md` 等旧命名写法
- 少量模块 DESIGN 文档虽然已去除完整表结构，但“数据库依赖说明”写法尚未完全统一

#### C. 可优化方向

- 持续将 `DocsOptimizationPlan.md` 维护为“当前状态 + 剩余收口任务”
- 将根目录数据库引用统一收口到 `database/`
- 清理模块内部旧命名自引用和旧目录树示例
- 将数据库事实源统一收口，模块文档只保留用法说明
- 明确过渡期旧文档的退出策略，避免长期双入口并存
- 视需要统一模块 DESIGN 文档中的“数据库依赖说明”格式

---

## 3. 非集成功能文档结构调整规划

### 3.1 是否需要迁移

结论：**迁移工作已完成，当前进入收口阶段。**

此前的核心问题是结构层级不对称：

- `Integration` 已经是独立目录
- 非集成功能点仍散落在多个旧业务目录下
- 根目录同时承担“总览”和“功能块入口”的职责，导致导航噪音偏大

目前这一问题已经通过 `modules/` 落地得到修正。现阶段的重点不再是“要不要迁移”，而是：

- 将根目录数据库引用统一收口到 `database/`
- 清理 `modules/` 内部旧命名自引用
- 评估旧入口 `database.md` 的退场时机
- 视需要统一模块 DESIGN 的数据库依赖说明格式

### 3.2 当前状态

当前已形成：

```text
backend/ruoyu.student/docs/
├── modules/
└── Integration/
```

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

### 3.4 收口可行性分析

可行性高，原因如下：

- 当前大多数非集成功能点已完成落位
- `modules/` 与 `Integration/` 分层已经清晰
- 后续工作以导航修复、边界收缩、旧入口退场为主，风险比目录迁移低
- 后续补充当前有效范围内的新能力域时，也可以直接沿用现有结构

风险点：

- 过渡期旧文档与新结构并存，容易让维护者误判哪份才是主入口
- README 列表和实际目录容易再次漂移
- 若不继续压缩根目录文档，仍会形成“总览层重复讲模块细节”的问题

### 3.5 实施方案

#### 阶段 1：已完成事项归档

- 已新建 `docs/modules/`
- 已将主要非集成功能点迁入 `modules/`
- 已新建 `docs/database/` 并建立统一数据库事实源
- 已更新根 `README.md` 为新结构入口

#### 阶段 2：剩余入口收口

- `modules/README.md` 已新增
- `Integration/README.md` 索引遗漏已修复
- `Requirements.md`、`Design.md`、`database.md` 的过渡状态已明确

#### 阶段 3：修正内部链接与旧入口

- 统一所有 `01-FEATURE.md` 的文档索引链接
- 统一所有顶层导航到新路径
- 检查是否仍存在零散指向旧目录而非 `modules/` 的相对链接

#### 阶段 4：持续收缩顶层文档

- 继续压缩 `Requirements.md` 与 `Design.md` 中重复于 `modules/` 的内容
- 保持根目录只承担总览职责
- 不把已明确废弃或不在当前范围内的历史功能重新纳入模块规划
- 评估 `database.md` 是否继续保留为过渡入口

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
- 当前方向正确，后续只需继续保持“只保留导航，不再重复解释模块内部细节”

#### `Requirements.md`

- 当前已经明显收缩到服务范围级
- 仍需继续避免与模块 FEATURE/SPEC 重复
- 应继续承担“范围说明 + 已移除范围说明”，不回到详细功能清单模式

#### `Design.md`

- 当前同时承载：
  - 分层架构
  - 数据模型
  - gRPC 契约
  - 业务流程
- 当前已比旧版收缩很多，但仍应继续只保留服务级设计

#### `database.md`

- 已不再是主事实源
- 当前应仅作为过渡入口，避免与 `database/` 并行长期维护

#### `SystemContext.md / Integration.md / KeyFlows.md / DataOwnership.md`

- 方向是对的
- 但系统边界、流程边界、数据归属之间仍有一定内容重复

### 4.3 精简原则

- 根目录文档只保留“总览、导航、统一事实源”
- 功能点实现细节全部下沉到 `modules/` 或 `Integration/`
- 顶层不再重复写一整套功能需求和详细设计

### 4.4 推荐拆解后的根目录结构

推荐收口后的稳定结构如下：

```text
backend/ruoyu.student/docs/
├── README.md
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

#### 对 `Requirements.md` / `Design.md` 的建议

- 不强制继续拆出 `overview/`、`architecture/`
- 若当前根目录总览已经足够薄，则优先保持文件数稳定
- 后续是否拆分，应以“是否仍存在明显重复”作为判断标准，而不是为了拆分而拆分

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
    │   └── image_fingerprint.md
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

#### 步骤 2：维护 `database/` 主入口

- `database/README.md + tables/* + relations.md + migrations.md` 已创建
- 后续重点是把所有数据库引用逐步收口到 `database/`
- `database.md` 仅作为过渡入口，不再扩写事实内容

#### 步骤 3：清理模块 DESIGN 中的重复表结构

- 删除完整字段表、完整 DDL、整表索引清单
- 保留“本功能数据库依赖”

#### 步骤 4：统一引用方式

- 逐步让各模块 DESIGN 文档采用一致的“数据库依赖说明”写法
- 统一链接到对应 `database/tables/*.md`

---

## 6. 分阶段落地执行计划

### 第一阶段：修正入口与事实源

状态：**主体已完成，进入收口。**

执行项：

1. 根 `README.md` 新导航已完成
2. 顶层旧文档中的历史范围说明已开始清理
3. `database/` 统一事实源已建立
4. 剩余需继续处理的，是旧入口引用收口、模块内部旧命名清理、`database.md` 退场评估，以及数据库依赖说明统一

产出：

- 更新后的根 README
- 更新后的 Integration 索引
- 一版可信的数据库事实源

### 第二阶段：完成剩余目录入口

目标：建立未来稳定结构。

执行项：

1. 维护 `modules/README.md` 作为唯一内部能力总入口
2. 保持 `Integration/README.md` 与子块 README 持续一致
3. 继续明确 `database.md` 的过渡说明

产出：

- 新目录结构
- 根 README 指向新目录

### 第三阶段：完成迁移后的链接修复

目标：让 `modules/` 成为唯一非集成功能层。

执行项：

1. 修正全部内部链接
2. 确认每个功能点 6 件套完整
3. 清理遗留旧路径引用

产出：

- `modules/` 目录稳定可用
- 非集成功能与集成层级对齐

### 第四阶段：继续压缩粗粒度顶层文档

目标：压缩顶层重复。

执行项：

1. 继续压缩 `Requirements.md`
2. 继续压缩 `Design.md`
3. 明确每份顶层文档只保留职责范围内内容

产出：

- 精简后的顶层总览
- 更清晰的阅读入口

### 第五阶段：按当前范围补充缺失文档

目标：让目录结构真正覆盖需求范围。

优先补充：

1. 仅补充当前已确认在范围内、且缺少文档承接的能力
2. 所有新增内容必须以当前代码和当前产品边界为准，不从历史文档倒推出范围

---

## 7. 执行优先级

### P0

- 统一数据库主入口引用到 `database/`
- 确认 `DocsOptimizationPlan.md` 与当前目录状态持续一致

### P1

- 清理根目录个别文档对 `database.md` 的旧引用
- 清理 `modules/` 内部 `FEATURE.md` / `SPEC.md` / `TASKS.md` 等旧命名残留
- 统一模块 DESIGN 文档中的数据库依赖说明格式

### P2

- 继续精简根目录过渡文档
- 评估 `database.md` 的最终退场方式
- 对顶层重复内容做统一收敛

---

## 8. 最终结论

### 8.1 完整性结论

当前 `ruoyu.student/docs` 的主体重构已经完成，但还不能认为“文档体系已经完全收口”。其主要剩余问题不在于缺少大块目录，而在于：

- 新旧数据库入口仍在过渡期并存
- 根目录个别文档仍引用旧数据库入口
- 部分模块文档仍保留旧命名自引用
- 少量模块 DESIGN 文档的数据库依赖说明格式尚未统一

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

其余详细需求与设计应优先下沉到 `modules/`、`Integration/`、`database/`；是否继续拆出额外目录，以是否仍存在明显重复为准。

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

---

## 10. 收口执行记录（2026-06-09）

### 10.1 修改的文件

| 文件 | 修改内容 |
|------|----------|
| `Integration/README.md` | 补齐 TeacherPortalUploadAccess 入口 |
| `Integration/VlProvider/VlImageAnalysis/06-CONVENTIONS.md` | 修正旧路径 `docs/VlImageAnalysis/` → `docs/modules/VlImageAnalysis/` |
| `modules/README.md` | 新建，作为内部业务能力文档总入口 |
| `README.md` | 内部业务能力改为指向 `modules/README.md` 总入口 |
| `database.md` | 改为跳转说明文档，不再维护事实内容 |
| `modules/` 下 27 个 .md 文件 | 修正旧路径 `docs/Xxx/` → `docs/modules/Xxx/` |
| `modules/ImageUpload/ImageFingerprint/03-DESIGN.md` | 收缩 §2.4 完整实体配置为数据库依赖说明+链接 |
| `modules/ImageUpload/UploadRecord/03-DESIGN.md` | 收缩完整字段列表为数据库依赖说明+链接 |
| `modules/StudentProfile/StudentCreate/03-DESIGN.md` | 收缩完整字段列表为数据库依赖说明+链接 |
| `modules/StudentUserMapping/UserStudentLink/03-DESIGN.md` | 收缩完整字段列表为数据库依赖说明+链接 |
| `modules/StudentOpenSubject/OpenSubjectSet/03-DESIGN.md` | 收缩完整字段列表为数据库依赖说明+链接 |
| `modules/StudentOpenSubject/OpenSubjectQuery/03-DESIGN.md` | 收缩完整字段列表为数据库依赖说明+链接 |

### 10.2 新增的 `modules/README.md`

已创建。内容包含：6 个功能域清单、组织方式说明、与其他目录的关系、数据库依赖说明规则。

### 10.3 修复的 `Integration/README.md` 遗漏项

已补齐 `TeacherPortalUploadAccess` 入口。当前 Integration/README.md 的 Portals 功能点列表与 `Integration/Portals/` 实际子目录完全一致。

### 10.4 对 `Requirements.md`、`Design.md`、`database.md` 的处理

- **Requirements.md**：已在上一轮精简为服务范围级需求，含"已移除的范围"表格，不再重复模块 FEATURE/SPEC 内容。本轮无需进一步修改。
- **Design.md**：已在上一轮精简为服务级架构，引用 database/ 和 modules/。本轮无需进一步修改。
- **database.md**：本轮改为跳转说明文档，明确标注"本文件已不再是数据库事实源"，指向 database/ 目录。

### 10.5 模块文档中的数据库重复内容处理

已收缩 6 个模块 DESIGN 文档中的完整字段表/实体配置/索引清单，替换为"数据库依赖说明 + database/ 链接"。收缩原则：

- 删除完整字段表、DDL、实体配置代码块
- 保留"依赖哪些表/字段/索引"的说明
- 添加指向 database/tables/ 的链接

OssPathQuery/03-DESIGN.md 中的 `image_fingerprint` 引用是使用说明（查询 oss_path 列、索引命中验证），不是完整表结构重复，保留。

### 10.6 目录导航和链接一致性验证

- 根 README.md 所有链接指向已验证存在的文件/目录
- modules/README.md 的功能域列表与实际目录一致
- Integration/README.md 的功能点列表与实际目录一致
- Integration/Portals/README.md 的功能点列表与实际目录一致
- modules/ 下 27 个文件的旧路径 `docs/Xxx/` 已全部修正为 `docs/modules/Xxx/`
- Integration/VlProvider 中的旧路径已修正
- 无"README 有但目录没有"或"目录有但 README 没有"的情况

### 10.7 仍暂未处理的问题

| 问题 | 原因 |
|------|------|
| `DataOwnership.md` 仍引用 `database.md` 旧入口 | 根目录大部分入口已切到 `database/`，但该文档尚未同步，容易让读者回到过渡页 |
| `modules/` 下部分文档正文仍保留 `FEATURE.md` / `SPEC.md` / `TASKS.md` / `TESTS.md` / `CONVENTIONS.md` 旧命名 | 文件实体已统一为 `01-06` 命名，但正文目录树、说明文字、自引用链接尚未全部同步 |
| modules/ 下部分 DESIGN 文档尚未统一“数据库依赖说明”写法 | 仅收缩了已有完整字段表的 6 个文件；其余文件虽无明显重复，但格式仍未完全统一 |
| `database.md` 仍作为过渡入口保留 | 避免外部引用突然断链，待所有引用方确认迁移后可删除 |
