# ruoyu.student docs 收口计划

## 概要

基于当前 `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs` 的实际状态，主体重构已完成：

- 已形成根目录总览层
- 已形成 `modules/` 非集成功能层
- 已形成 `Integration/` 外部交互层
- 已形成 `database/` 统一数据库事实源

当前不再是“大迁移”阶段，而是“收口”阶段。重点工作是：

1. 补齐目录入口
2. 修复 README / 索引遗漏
3. 继续压缩根目录过渡文档
4. 收口数据库旧入口
5. 清理迁移后的旧路径引用

## 当前状态分析

### 已完成

- 根 `README.md` 已成为主入口
- 非集成功能已迁入 `modules/`
- `database/README.md`、`database/tables/*`、`relations.md`、`migrations.md` 已存在
- `Requirements.md`、`Design.md` 已明显瘦身
- `database.md` 仍作为过渡期旧入口保留

### 剩余问题

- `Integration/README.md` 仍有索引遗漏风险，尤其要核对 `TeacherPortalUploadAccess`
- `modules/` 缺少统一入口 `modules/README.md`
- 根目录仍保留 `Requirements.md`、`Design.md`、`database.md` 三份过渡文档，需继续明确其边界
- `database/` 虽已成为事实源，但仍可能存在旧入口误导
- 少量模块文档可能仍保留旧路径引用或重复数据库结构描述

## 计划修改项

### 1. 入口与导航

- 为 `modules/` 新增 `README.md`
- 修复 `Integration/README.md` 的功能点列表
- 更新根 `README.md`，让内部业务能力统一指向 `modules/README.md`
- 检查 `Integration/Portals/README.md` 与总入口一致性

### 2. 顶层过渡文档收口

- `Requirements.md` 继续保留服务范围级说明
- `Design.md` 继续保留服务级架构说明
- `database.md` 改造成跳转说明，不再维护事实内容
- 清理任何会把历史已移除范围重新写成当前范围的内容

### 3. 数据库事实源收口

- 统一以 `database/` 为唯一事实源
- 模块 DESIGN 文档只保留“数据库依赖说明”
- 删除重复的完整字段表 / DDL / 整表索引清单

### 4. 链接与路径修复

- 检查是否仍有旧目录路径引用
- 修复所有失效相对链接
- 保证“README 中列出的目录 == 实际目录”

## 明确边界

以下内容不属于当前范围，不得重新纳入文档规划：

- 每日打卡 / CheckIn / 学习统计
- WinForm / 桌面工具 / Desktop

如果旧文档中仍提到这些内容，只能作为“已移除范围”处理，不能恢复为待补能力。

## 验证标准

完成后必须满足：

- 根 README、`modules/README.md`、`Integration/README.md`、各功能块 README 一致
- `database/` 成为唯一数据库事实源入口
- `database.md` 不再承载事实内容
- 无“目录有但 README 没写”或“README 写了但目录没有”的情况
- 不再存在明显指向旧目录的失效路径

## 可直接交付其他 agent 的提示词

```text
你现在要在仓库 `d:\Code\Ruoyu.Study` 中，基于最新执行基准文档

`d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs\DocsOptimizationPlan.md`

继续完成 `src/services/ruoyu.student\docs` 的文档收口与修正工作。

注意：这不是从头重构。`modules/`、`Integration/`、`database/` 已经存在，当前任务是“按最新计划完成剩余收口项”。

====================
一、总目标
====================

请根据最新的 `DocsOptimizationPlan.md`，继续整理 `src/services/ruoyu.student\docs`，让文档体系达到以下状态：

1. 根目录只承担总览、导航和统一事实源入口职责
2. `modules/` 成为唯一的非集成功能文档层
3. `Integration/` 成为唯一的外部系统交互文档层
4. `database/` 成为唯一数据库事实源入口
5. 过渡期旧文档（`Requirements.md`、`Design.md`、`database.md`）不再误导读者
6. 所有 README、目录入口、相对链接保持一致

====================
二、强约束
====================

必须严格遵守：

1. 只修改文档，不修改任何业务代码
2. 不要新增或恢复任何“每日打卡 / 学习统计 / CheckIn”相关功能文档
3. 不要新增或恢复任何“WinForm / 桌面工具 / Desktop”相关功能文档
4. 上述内容如果还出现在旧文档中，只能作为“已移除范围”或“历史残留”处理，不能重新纳入当前规划
5. 禁止写脚本批量修改文档，必须逐个文件阅读、逐个文件修改
6. 不要发明不存在的模块、数据库表、接口或系统关系
7. 若旧文档与当前代码冲突，以当前代码和最新 `DocsOptimizationPlan.md` 为准
8. 若目录现状与旧计划表述冲突，以目录现状为准，并同步修正文档

====================
三、开始前必须先读
====================

先完整阅读以下文件：

- `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs\DocsOptimizationPlan.md`
- `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs\README.md`
- `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs\Requirements.md`
- `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs\Design.md`
- `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs\database.md`
- `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs\database\README.md`
- `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs\Integration\README.md`
- `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs\Integration\Portals\README.md`

同时检查以下目录：

- `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs\modules`
- `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs\Integration`
- `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs\database`

并核对数据库事实源相关代码：

- `d:\Code\Ruoyu.Study\src/services/ruoyu.student\src\Database\`
- `d:\Code\Ruoyu.Study\src/services/ruoyu.student\src\Domain\`
- `d:\Code\Ruoyu.Study\src/services/ruoyu.student\src\Contract\Protos\student.proto`

====================
四、你需要完成的具体任务
====================

按下面顺序执行。

--------------------------------
任务 1：修正剩余入口问题
--------------------------------

1. 检查并修复 `Integration/README.md`
   - 必须与实际子目录一致
   - 当前重点核对 `TeacherPortalUploadAccess` 是否已出现在总入口中
   - 不允许出现子目录有、总入口没有的情况

2. 为 `modules/` 增加统一入口文档
   - 新增 `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs\modules\README.md`
   - 说明本目录是内部业务能力文档层
   - 列出所有当前功能块：
     - StudentProfile
     - StudentUserMapping
     - StudentOpenSubject
     - ImageUpload
     - OssManagement
     - VlImageAnalysis
   - 说明每个功能点仍采用 6 件套结构

3. 更新根 `README.md`
   - 如果新增了 `modules/README.md`，根 README 应指向该入口
   - 确保根 README 不再直接承担过多模块内部说明

--------------------------------
任务 2：继续压缩过渡期旧文档
--------------------------------

1. 检查 `Requirements.md`
   - 保留服务范围级说明
   - 保留“已移除范围”说明
   - 删除仍然重复 `modules/` 下详细功能点的内容
   - 确保不会把已移除功能重新写成当前需求

2. 检查 `Design.md`
   - 只保留服务级设计、统一架构、统一约束
   - 删除重复于 `modules/` 下 DESIGN 的细节
   - 保持与 `database/`、`Integration/` 的职责边界清晰

3. 检查 `database.md`
   - 它现在只能作为旧入口/过渡入口
   - 不允许继续和 `database/` 并行维护完整事实
   - 必要时将其改成“跳转说明文档”或“兼容入口说明文档”

--------------------------------
任务 3：继续收口数据库事实源
--------------------------------

1. 以 `database/` 为唯一事实源
2. 检查 `modules/` 各功能点 DESIGN 文档：
   - 是否仍保留完整表结构
   - 是否仍重复字段表、DDL、整表索引清单
3. 对重复数据库内容进行收缩：
   - 模块文档只保留：
     - 依赖哪些表
     - 依赖哪些字段
     - 依赖哪些索引
     - 哪些事务或删除策略与本功能有关
     - 指向 `database/` 的链接

4. 不要删除有价值的“数据库依赖说明”，只删除重复的完整事实描述

--------------------------------
任务 4：修复路径与链接一致性
--------------------------------

1. 检查所有 `01-FEATURE.md` 里的文档索引
2. 检查是否还有指向旧目录而不是 `modules/` 的相对路径
3. 检查 `README.md`、`modules/README.md`、`Integration/README.md`、各功能块 README 的导航一致性
4. 确保目录入口和实际目录完全一致

--------------------------------
任务 5：保持计划文档同步
--------------------------------

如果你在执行过程中发现 `DocsOptimizationPlan.md` 仍有与当前目录状态不符的表述，可以同步修正，但必须遵守：

1. 不要把它改回“迁移前计划”
2. 只允许继续把它维护成“当前状态 + 剩余收口项”
3. 不要再次把已移除功能写回待补规划

====================
五、明确禁止事项
====================

禁止做以下事情：

1. 不要新建 `CheckIn`、`Stats`、`WinForm`、`Desktop` 相关目录
2. 不要把历史移除功能重新定义为“缺失能力域”
3. 不要为了拆目录而强行新增 `overview/`、`architecture/`，除非你确认当前根目录仍存在明显重复且确有必要
4. 不要同时维护两份数据库事实源
5. 不要保留“目录里有，README 没写”或“README 写了，目录里没有”的状态

====================
六、质量要求
====================

输出结果必须满足：

1. 使用标准 Markdown
2. 所有目录导航清晰可用
3. `modules/`、`Integration/`、`database/` 分层明确
4. 根目录不再像第二套模块文档
5. 过渡期旧文档不再误导读者
6. 所有数据库事实以 `database/` 为准
7. 不引入新的废话、空洞概念或重复结构

====================
七、完成后必须汇报
====================

完成后请结构化汇报：

1. 你修改了哪些文件
2. 你是否新增了 `modules/README.md`
3. 你是否修复了 `Integration/README.md` 的遗漏项
4. 你如何处理了 `Requirements.md`、`Design.md`、`database.md`
5. 你如何处理了模块文档里的数据库重复内容
6. 你如何验证目录导航和链接一致
7. 还有哪些问题暂未处理，以及原因

最终目标：

让 `d:\Code\Ruoyu.Study\src/services/ruoyu.student\docs`
从“主体改造已完成”推进到“入口清晰、边界稳定、旧文档不误导、事实源统一”的可持续维护状态。
```

