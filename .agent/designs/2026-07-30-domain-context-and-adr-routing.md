# Ruoyu.Study 阶段二领域上下文与 ADR 路由设计

> **迁出说明（2026-09-24）**：本文中的 `src/admin_portal` / `admin_portal` 路径已随 Admin Portal 迁出为外部仓库 [Ruoyu.Admin](https://github.com/philfanzhou/Ruoyu.Admin)（[ADR-0010](../../docs/adr/0010-extract-ruoyu-admin.md)），在本仓库已不存在。本文保留原始描述作为历史记录，不作为当前运行手册使用。


> 历史说明：Vocabulary Catalog 已于 2026-08-05 迁出为 [Lexarbor](https://github.com/philfanzhou/Lexarbor)。本文保留当时的上下文设计，不代表当前仓库结构；当前边界见 `CONTEXT-MAP.md` 和 ADR-0004。

- **状态**：已接受并实施
- **日期**：2026-07-30
- **范围**：`CONTEXT-MAP.md`、领域术语文件、跨上下文关系和 ADR 落点
- **前置设计**：[文档治理重构设计](./2026-07-30-documentation-governance.md)

## 1. 目标

阶段二不改变业务实现，也不把微服务目录机械地改名为 bounded context。目标是：

1. 明确 Ruoyu.Study 中稳定的领域语言边界。
2. 区分领域上下文、Portal 适配层、共享库和基础设施。
3. 为跨上下文决策与上下文内部决策建立唯一 ADR 路由。
4. 让 `grill-with-docs` 能从上下文地图进入正确领域，不再把整个仓库视为单一上下文。
5. 只创建有真实术语内容的 `CONTEXT.md`，不生成空模板。

## 2. 审计证据

### 2.1 数据主责

当前代码和数据库表显示出以下独立主责：

| 位置 | 主责数据 |
|---|---|
| Identity | Account、Credential、Token、App Registration、Security Key、登录与审计记录 |
| Student | Student Profile、Account Mapping、Open Subject、Upload Record、Image Fingerprint |
| Mistake | Mistake Item、Mistake Practice、Review/Process Log、Reanalyze Job |
| Homework | Homework、Homework Detail、Daily Submission、Process Log |
| QuestionBank | Question、Question Content、Knowledge、Tag 及关联 |
| Vocabulary | Vocabulary、Vocabulary Book、Vocabulary Meaning |
| DocLibrary | Document File、Document Parse、Parse Block、Parse Image |
| Teacher Portal | Teacher Account、Teacher Subject |
| Assistant Portal | Assistant Account、Assistant Subject |
| Admin Portal | OSS Audit Record、OSS Audit Run |

独立数据库支持边界判断，但不是充分条件；最终边界还必须以业务语言和不变量为准。

### 2.2 跨边界引用

- Identity 拥有认证账户；其他上下文只保存 Account ID 或消费 JWT。
- Student 拥有 Student 与 Upload Record；Mistake 和 Homework 只引用 Student ID、Upload Record ID 或图片路径。
- Mistake Item 是学生特定的动态学习记录，不是 QuestionBank 中的静态 Question。
- Homework 已通过现有 ADR 将 Periodic Check-In 定义为 Homework 类型，而不是独立上下文。
- QuestionBank、Vocabulary 和 DocLibrary 当前没有互相持久化对方业务数据。
- Teacher 与 Assistant 都维护 Account ID 和 Subject Assignment，并在登记时执行身份互斥校验。
- User Portal 没有数据库，只做 BFF 适配。
- Admin Portal 的学生、错题管理是适配行为；只有 Storage Audit 数据是其自有模型。

### 2.3 现有文档缺口

- 仓库尚无 `CONTEXT-MAP.md` 或正式 `CONTEXT.md`。
- Homework 与 QuestionBank 缺少规则要求的 `docs/README.md` 入口。
- 已有 5 个 ADR 分散在各服务 `docs/overview/`，使用上下文内独立编号。
- `PROJECT.md` 的部分协议描述已落后于 Student/Mistake 的 WebAPI-Only ADR；上下文地图不应复制易漂移的端口和协议细节。
- `PROJECT.md` 的 `.agent/` 辅助目录说明仍写有已经删除的“提示词模板”。

## 3. 边界原则

1. bounded context 由领域语言和数据主责决定，不由部署单元数量决定。
2. Portal 默认是适配层；只有出现独立数据、术语和不变量时，才承载一个 supporting context。
3. 共享库和基础设施不是领域上下文。
4. `CONTEXT.md` 只记录术语，不记录端口、数据库、框架、任务或实现方案。
5. `CONTEXT-MAP.md` 记录上下文、代码位置和语义关系，不复制完整通信矩阵。
6. 关系描述使用业务语义；协议与端口继续由 `PROJECT.md` 和集成文档维护。

## 4. 已确认上下文

### 4.1 Identity and Access

- **代码位置**：独立仓库 [SignaCore](https://github.com/philfanzhou/SignaCore)
- **类型**：通用 supporting context
- **拥有语言**：Account、Credential、Token、App Registration、Authentication
- **明确不拥有**：Student、Teacher、Assistant 等业务身份和业务权限定义

### 4.2 Teaching Staff

- **代码位置**：`src/teacher_portal/`、`src/assistant_portal/`
- **类型**：supporting context
- **拥有语言**：Teacher、Assistant、Staff Membership、Subject Assignment
- **关键不变量**：同一个 Account 的 Teacher 与 Assistant 身份互斥
- **推荐决策**：教师与助教属于同一上下文中的两种 Staff Membership，不拆成两个 bounded context

Teacher Portal 和 Assistant Portal 的其余 BFF 代理能力不属于该上下文。

### 4.3 Learner

- **代码位置**：`src/services/ruoyu.student/`
- **类型**：核心上下文
- **拥有语言**：Student、Account Mapping、Open Subject、Upload Record、Image Fingerprint
- **关键边界**：上传记录是 Learner 的图片采集容器；Mistake 与 Homework 只能通过公开契约消费
- **推荐决策**：阶段二先把学生档案与学习图片采集保留在同一上下文，不提前拆分 Learning Intake

如果未来出现非学生主体上传、独立采集工作流或与 Student 生命周期无关的 Intake 规则，再通过 ADR 拆分。

### 4.4 Mistake Learning

- **代码位置**：`src/services/ruoyu.mistake/`
- **类型**：核心上下文
- **拥有语言**：Mistake Item、Review、Practice、Root Cause、Source Upload
- **明确不拥有**：Student Profile、Upload Record、Question

### 4.5 Homework

- **Current owner**: [Exercita](https://github.com/philfanzhou/Exercita) ([ADR-0035](../../docs/adr/0035-extract-exercita.md)).
- **类型**：核心上下文
- **拥有语言**：Homework、Submission、Review、Periodic Check-In、Daily Submission
- **既有决策**：Periodic Check-In 是 Homework 的周期性类型，不是独立上下文

### 4.6 Question Catalog

- **代码位置**：`src/services/ruoyu.questionBank/`
- **类型**：supporting context
- **拥有语言**：Question、Question Content、Knowledge Point、Tag
- **明确不拥有**：学习者的 Mistake Item、Practice 或 Review

英文规范术语使用 **Knowledge Point**；代码实体 `Knowledge` 是实现名称，不作为跨上下文通用词。

### 4.7 Vocabulary Catalog

- **代码位置**：`src/services/ruoyu.vocabulary/`
- **类型**：supporting context
- **拥有语言**：Vocabulary Entry、Vocabulary Book、Meaning

英文规范术语使用 **Vocabulary Entry** 表示一个单词条目，避免用 `Vocabulary` 同时指上下文和单条记录。

### 4.8 Document Library

- **代码位置**：`src/services/ruoyu.doclibrary/`
- **类型**：supporting context
- **拥有语言**：Document File、Document Parse、Parse Block、Parse Image
- **当前边界**：不保存 QuestionBank 导入状态或 Question ID

### 4.9 Storage Audit

- **代码位置**：`src/admin_portal/`
- **类型**：technical supporting context
- **拥有语言**：Audit Run、Audit Record、Orphan Object、Resolution
- **明确不拥有**：Student、Mistake 或 OSS 对象的业务主数据

Admin Portal 的其他管理 API 是适配/编排层，不因此成为独立领域上下文。

## 5. 不作为上下文的组件

| 组件 | 定位 |
|---|---|
| User Portal | 无数据库的学生端 BFF 适配层 |
| Teacher/Assistant Portal 的业务代理 | Teaching Staff 之外的 BFF 适配层 |
| Admin Portal 的学生/错题代理 | 管理适配层 |
| `ruoyu.common` | Shared Kernel 与技术共享库，不拥有业务生命周期 |
| `doc-converter` | 基础设施工具 |
| SeaweedFS、OpenSearch、Redis、Consul | 基础设施 |
| VL/LLM Provider | 外部能力提供方 |

`ruoyu.common` 中的 Subject、Grade、Actor Role 和 Classification 是有限 Shared Kernel。上下文自己的状态机和生命周期术语不得因为代码共享而转移所有权。

## 6. 上下文关系

| 上游 | 下游 | 语义关系 |
|---|---|---|
| Identity and Access | 所有需要认证的上下文 | 提供 Account 标识、Token 与认证结果；不拥有业务角色事实 |
| Teaching Staff | Identity and Access | 提供 Teacher/Assistant 业务角色事实，Identity 将结果放入认证声明 |
| Learner | Identity and Access | 通过 Account Mapping 将 Account 与 Student 关联 |
| Learner | Mistake Learning | 提供 Student、Source Upload 与已分类图片；Mistake 独立管理审核和练习 |
| Learner | Homework | 提供 Student 和图片采集结果；Homework 独立管理布置、提交与评分 |
| Teaching Staff | Learner | Staff 读取其可操作的 Student，不复制 Student 主数据 |
| Teaching Staff | Mistake Learning | Staff 以 reviewer 身份执行审核，不拥有 Mistake Item |
| Teaching Staff | Homework | Teacher 布置和评审 Homework；Staff Membership 与 Homework 数据分离 |
| Storage Audit | Learner/Mistake Learning | 聚合被引用路径，识别 Orphan Object；不直接改写业务表 |
| Question Catalog | Mistake Learning | 当前无直接集成；Question 与 Mistake Item 保持不同语义 |
| Document Library | Question Catalog | 当前无真实调用和导入契约，不在地图中虚构依赖 |
| Vocabulary Catalog | 其他学习上下文 | 当前仅共享 Subject/Grade 等有限词汇，无业务数据调用 |

## 7. 文件布局

阶段二已创建：

```text
CONTEXT-MAP.md
docs/
  adr/
    0001-bounded-context-boundaries.md
  contexts/
    teaching-staff/
      CONTEXT.md
src/
  services/
    SignaCore/
      CONTEXT.md
    ruoyu.student/
      CONTEXT.md
    ruoyu.mistake/
      CONTEXT.md
    ruoyu.questionBank/
      CONTEXT.md
    ruoyu.vocabulary/
      CONTEXT.md
    ruoyu.doclibrary/
      CONTEXT.md
  admin_portal/
    CONTEXT.md
```

Teaching Staff 跨两个 Portal，因此使用 `docs/contexts/teaching-staff/CONTEXT.md` 作为例外；地图同时列出两个代码位置。

## 8. `CONTEXT.md` 内容约束

每个文件只包含：

1. 一至两句上下文说明。
2. `## Language`。
3. 已从代码和权威文档核实的术语。
4. 每个术语一至两句定义。
5. 必要时使用 `_Avoid_` 指明会造成跨上下文混淆的同义词。

禁止写入：

- 端口、协议、数据库和框架；
- API 清单；
- 实施任务和完成状态；
- 设计取舍；
- 尚未确认的未来能力。

## 9. ADR 路由

### 9.1 跨上下文 ADR

路径：

```text
docs/adr/NNNN-slug.md
```

适用于：

- bounded context 边界；
- 数据主责跨上下文调整；
- 跨上下文集成模式；
- 平台级不可逆技术选择。

### 9.2 上下文内部 ADR

路径：

```text
<context-root>/docs/adr/NNNN-slug.md
```

Teaching Staff 使用：

```text
docs/contexts/teaching-staff/adr/NNNN-slug.md
```

### 9.3 编号

- 每个 ADR 目录独立使用四位顺序号。
- 新建前扫描该目录最大编号并加一。
- 不在文件名中复用全仓库单一编号。

### 9.4 创建门槛

仅当以下三项同时成立时创建 ADR：

1. 决策难以逆转。
2. 如果不解释，未来维护者会感到意外。
3. 存在真实备选方案并完成取舍。

需求、API 规格、实施任务、测试计划和普通库升级不写成 ADR。

### 9.5 现有 ADR

现有 5 个 `docs/overview/ADR-*.md` 在阶段二不批量移动：

- 保留 Git 历史和现有引用。
- 新 ADR 使用新路由。
- 旧 ADR 被实质修改时，迁入对应 `docs/adr/` 并同步引用。
- 不满足当前 ADR 门槛的历史文件在触及时改为 design 文档，不做机械迁移。

阶段二已创建首个跨上下文 ADR：

```text
docs/adr/0001-bounded-context-boundaries.md
```

它记录本设计批准后的边界选择、Portal 非上下文的原则和两项关键取舍。

## 10. 规则更新

阶段二已同步：

- `AGENTS.md`：领域或架构任务先读 `CONTEXT-MAP.md`；进入上下文后读对应 `CONTEXT.md`。
- `.agent/rules/documentation-policy.md`：加入 CONTEXT 与 ADR 权威路由。
- `docs/README.md`：加入 Context Map、contexts 与 ADR 导航。
- `PROJECT.md`：修正 `.agent/` 辅助目录的旧“提示词模板”描述；协议漂移另建事实修复任务，不在 Context 文件复制。
- Homework 与 QuestionBank：补齐 `docs/README.md` 导航入口，不改业务内容。

## 11. 实施顺序

1. 确认 Teaching Staff 与 Learner 两项边界。
2. 创建 `CONTEXT-MAP.md`。
3. 为 9 个已确认上下文创建最小术语文件。
4. 创建并接受跨上下文 ADR `0001-bounded-context-boundaries.md`。
5. 更新 Agent、文档 policy 和仓库导航。
6. 补齐 Homework、QuestionBank 的文档入口。
7. 验证地图链接、上下文文件结构、ADR 编号和活动引用。

## 12. 非目标

- 不修改任何业务代码、配置、数据库或 API。
- 不在阶段二迁移 `HumanReview.md`。
- 不合并历史六件套。
- 不批量移动现有 ADR。
- 不解决所有历史协议文档漂移。
- 不为规划中的 Assistant → DocLibrary/QuestionBank 调用建立虚构关系。

## 13. 验收标准

- 根目录只有一个有效的 `CONTEXT-MAP.md`。
- 地图中的每个上下文链接都存在。
- 每个 `CONTEXT.md` 只包含领域术语，不包含实现细节。
- Portal、共享库和基础设施的定位明确。
- Question 与 Mistake Item、Account 与 Student、Homework 与 Submission 不再混用。
- 跨上下文和上下文内部 ADR 有唯一明确的落点。
- 新 ADR 使用四位编号且没有同目录重复编号。
- Homework 与 QuestionBank 有有效 `docs/README.md`。
- `grill-with-docs` 能从地图定位目标上下文，且不会自动创建仓库根单一 `CONTEXT.md`。
- 阶段二提交不包含 `src/**/*.cs`、前端代码、配置或业务数据变更。

## 14. 已确认边界

### 决策 A：Teaching Staff

**已确认**：Teacher 与 Assistant 是同一 Teaching Staff 上下文中的两种 Membership。

选择拆分为两个上下文的条件：二者出现不同术语、不同生命周期或不再共享 Subject Assignment 与互斥规则。

### 决策 B：Learner

**已确认**：Student Profile 与学习图片 Intake 暂时保留在同一 Learner 上下文。

选择拆分 Learning Intake 的条件：出现非 Student 主体上传、独立于 Student 生命周期的采集规则，或多个业务上下文直接管理 Intake 生命周期。
