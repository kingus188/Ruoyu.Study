# Context Map

Ruoyu.Study 包含多个 bounded context。上下文由领域语言和数据主责划分，不与微服务或 Portal 数量机械对应。

## Contexts

- [Identity and Access](https://github.com/philfanzhou/SignaCore/blob/main/CONTEXT.md) — 由独立仓库维护，定义认证账户、凭据、令牌和应用注册。
- [Teaching Staff](./docs/contexts/teaching-staff/CONTEXT.md) — 定义教师、助教、教职身份和学科分配；代码分布在 `src/teacher_portal/` 与 `src/assistant_portal/`。
- [Learner](./src/services/ruoyu.student/CONTEXT.md) — 定义学生档案、账户映射、开放学科和学习图片采集。
- [Mistake Learning](./src/services/ruoyu.mistake/CONTEXT.md) — 定义学习者错题、审核、练习和错因。
- [Homework](./src/services/ruoyu.homework/CONTEXT.md) — 定义作业布置、提交、评审和周期性打卡。
- [Question Catalog](https://github.com/philfanzhou/Quaestura/blob/main/CONTEXT.md) — 由独立仓库 Quaestura 维护（原 `src/services/ruoyu.questionBank`，ADR-0011），定义可复用题目、题目内容、知识点和标签。
- [Document Library](https://github.com/philfanzhou/Doctheca/blob/main/CONTEXT.md) — 由独立仓库 Doctheca 维护（原 `src/services/ruoyu.doclibrary`，更早名 `ruoyu.docretrieval`，ADR-0012），定义文档文件、解析结果、内容块和解析图片。
- [Storage Audit](https://github.com/philfanzhou/Ruoyu.Admin/blob/main/CONTEXT.md) — 由独立仓库 Ruoyu.Admin 维护，定义存储审计运行、审计记录、孤儿对象和处置结果。

## Relationships

- **Teaching Staff → Identity and Access**：Teaching Staff 提供 Teacher 或 Assistant 业务身份事实；Identity and Access 将认证结果与业务身份声明组合。
- **Learner → Identity and Access**：Learner 通过 Account Mapping 将认证账户与 Student 关联。
- **Learner → Mistake Learning**：Learner 提供 Student、Source Upload 和已分类学习图片；Mistake Learning 独立拥有审核与练习生命周期。
- **Learner → Homework**：Learner 提供 Student 和学习图片采集结果；Homework 独立拥有布置、提交和评分生命周期。
- **Teaching Staff → Learner**：Staff Membership 决定教职人员身份；Learner 仍独立拥有 Student。
- **Teaching Staff → Mistake Learning**：Staff 以 reviewer 身份审核 Mistake Item，不取得其所有权。
- **Teaching Staff → Homework**：Teacher 布置和评审 Homework；Staff Membership 与 Homework 数据保持分离。教师身份、管辖学生与学科权限由 Teacher Portal BFF 在请求边界校验（PD-006 方案 A，参见 [ADR-0002](docs/adr/0002-homework-identity-authority.md)）。
- **Storage Audit → Learner / Mistake Learning / Homework**：Storage Audit 汇总业务引用以识别 Orphan Object，不改写业务主数据。该上下文已迁出为独立仓库（ADR-0010），引用汇总只经 HTTP，本仓库的 Learner、Mistake Learning 与 Homework 端点是它的判定依据：任一契约变更或引用聚合缺失都会让 Storage Audit 把在用对象误判为 Orphan Object，而处置动作是真实删除。变更这三方的图片存储路径或引用查询端点时，必须把 Ruoyu.Admin 视为受影响方。
- **Question Catalog 与 Mistake Learning**：Question Catalog 已迁出为独立仓库 Quaestura（ADR-0011），迁出前与 Mistake Learning 即无直接集成，也无本仓库消费方；Question 是可复用内容，Mistake Item 是学习者特定记录。
- **Document Library 与 Question Catalog**：二者已分别迁出为独立仓库 Doctheca（ADR-0012）与 Quaestura（ADR-0011）；迁出前后均无已实施的导入契约，不建立规划依赖。

## Shared Language

`ruoyu.common` 提供有限 Shared Kernel：

- **Subject**：学习内容所属学科。
- **Grade**：学习者或学习内容所属年级。
- **Actor Role**：认证声明中的业务角色名称。
- **Classification**：学习图片被分发到 Mistake Learning 或 Homework 的类别。

Shared Kernel 不拥有各上下文的状态机、实体生命周期或数据主责。

## Adapters and Infrastructure

- User Portal 是无业务数据主责的学生端 BFF。
- Teacher Portal 与 Assistant Portal 除 Teaching Staff 之外的能力属于 BFF 适配。
- Ruoyu.Admin（独立仓库）除 Storage Audit 之外的能力属于管理适配；它对本仓库各服务的调用属于外部消费方，不构成上下文关系。
- `ruoyu.common`、对象存储、搜索、缓存、服务发现和 AI Provider 不是领域上下文。
- StructaDoc（独立仓库）是 Document Library 的外部解析适配：Document File 原件与 Document Parse 产物由 StructaDoc 主责存储，Document Library 保留引用、Parse Block/Parse Image 本地副本、搜索与元数据分析（ADR-0009）。Document Library 已迁出为独立仓库 Doctheca（ADR-0012），该解析适配关系现完全存在于两个外部仓库之间，不再构成本仓库的依赖。

## Decisions

- [ADR-0001：按领域语言划分 bounded context](./docs/adr/0001-bounded-context-boundaries.md)
- [ADR-0010：将 Admin Portal 迁出为 Ruoyu.Admin](./docs/adr/0010-extract-ruoyu-admin.md)
- [ADR-0011：将 QuestionBank 迁出为 Quaestura](./docs/adr/0011-extract-quaestura.md)
- [ADR-0012：将 DocLibrary 迁出为 Doctheca](./docs/adr/0012-extract-doctheca.md)
