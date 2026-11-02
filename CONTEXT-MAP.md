# Context Map

Ruoyu.Study 包含多个 bounded context。上下文由领域语言和数据主责划分，不与微服务或 Portal 数量机械对应。

## Contexts

- [Identity and Access](https://github.com/philfanzhou/SignaCore/blob/main/CONTEXT.md) — 由独立仓库维护，定义认证账户、凭据、令牌和应用注册。
- [Teaching Staff](./docs/contexts/teaching-staff/CONTEXT.md) — 定义教师、助教、教职身份和学科分配；代码分布在 `src/teacher_portal/` 与 `src/assistant_portal/`。
- [Learner](./src/services/ruoyu.student/CONTEXT.md) — 定义学生档案、账户映射、开放学科和学习图片采集。
- [Vocabulary Learning](./docs/contexts/vocabulary-learning/CONTEXT.md) — 定义词汇学习计划、记忆卡、复习调度与词汇统计；代码位于 Student 服务进程内（`src/services/ruoyu.student/`，ADR-0019）。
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
- **Learner → Vocabulary Learning**：Learner 提供 Student；Vocabulary Learning 独立拥有计划、记忆卡、复习调度和统计的生命周期（[ADR-0019](./docs/adr/0019-vocabulary-learning-context.md)）。
- **Vocabulary Learning 与 Homework**：背单词是独立的持续日常任务。历史 planId 作业引用仅作审计保留，不进入作业清单、计数或分页（[ADR-0024](./docs/adr/0024-vocabulary-continuous-daily-routine.md)）。
- **Teaching Staff → Learner**：Staff Membership 决定教职人员身份；Learner 仍独立拥有 Student。
- **Teaching Staff → Mistake Learning**：Staff 以 reviewer 身份审核 Mistake Item，不取得其所有权。
- **Teaching Staff → Homework**：Teacher 布置和评审 Homework；Staff Membership 与 Homework 数据保持分离。教师身份、管辖学生与学科权限由 Teacher Portal BFF 在请求边界校验（PD-006 方案 A，参见 [ADR-0002](docs/adr/0002-homework-identity-authority.md)）。
- **Teaching Staff → Vocabulary Learning**：Teacher 指派、接管或修改学生的词汇学习计划，并可为学生的生词本加词或移除条目，不取得学习记录所有权；教师身份、英语学科与管辖学生校验由 Teacher Portal 在请求边界完成。
- **Storage Audit → Learner / Mistake Learning / Homework**：Storage Audit 通过三域完整不可变引用快照形成只读观察，不改写业务主数据。外部Ruoyu.Admin消费[StorageReferences v1](./docs/integrations/StorageReferences.md)；任一缺失/不全必须整体失败，capture时未观察到引用不证明未来无引用或授予物理删除。改变三域图片路径/永久pins/引用合同须同步实际Admin消费者。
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

- User Portal 是无业务数据主责的学生端 BFF。其可选 [AI Tutor adapter](./src/user_portal/docs/modules/AiTutor/JsonAdapter.md) 适配题目与[学生端答疑](./src/user_portal/docs/modules/AiTutor/Conversation.md)，验证 Account Mapping 后提供学生归属和必要背景。外部 AI Tutor 拥有自身会话、执行记录及有来源的辅导记忆，不取得学生档案或业务学习记录主责（[ADR-0028](./docs/adr/0028-student-scoped-ai-tutor-state.md)），不新增本仓库领域上下文。
- Teacher Portal 与 Assistant Portal 除 Teaching Staff 之外的能力属于 BFF 适配。
- Ruoyu.Admin（独立仓库）除 Storage Audit 之外的能力属于管理适配；它对本仓库各服务的调用属于外部消费方，不构成上下文关系。
- `ruoyu.common`、对象存储、搜索、缓存、服务发现和 AI Provider 不是领域上下文。
- StructaDoc（独立仓库）是 Document Library 的外部解析适配：Document File 原件与 Document Parse 产物由 StructaDoc 主责存储，Document Library 保留引用、Parse Block/Parse Image 本地副本、搜索与元数据分析（ADR-0009）。Document Library 已迁出为独立仓库 Doctheca（ADR-0012），该解析适配关系现完全存在于两个外部仓库之间。Mistake Learning 另经其专用非归档 layout 端点直接消费 StructaDoc 的版面检测（ADR-0023）：Student 保留原件与不可变快照，Mistake 拥有版面作业与接受的结果，StructaDoc 对该路由不归档任何内容。
- Doctheca（独立仓库，Document Library，ADR-0012）拥有教材录音及其结构挂接：Student 与 User Portal 仅经其内部 API 提供[只读目录、播放链接与字节转发](./src/services/ruoyu.student/docs/modules/TextbookAudio.md)（ADR-0021），属于对外部产品的消费关系，不构成上下文关系，也不改变词汇学习的数据主责。学生的听课记录（逐遍内容时长、有效性与日历打卡）由 Student 保存，只引用 Doctheca 的 ID 并在创建时快照名称（ADR-0022）。
- Lexarbor（独立仓库，ADR-0004）是 Vocabulary Learning 的外部词库消费：Student 经内网匿名调用其公共只读词表与出题接口，属于对外部产品的消费关系，不构成上下文关系；词汇学习不可用时的影响范围与降级语义见 [ADR-0019](./docs/adr/0019-vocabulary-learning-context.md)。生词本的释义投稿以服务身份写入 Lexarbor，投稿不携带学生身份（[ADR-0027](./docs/adr/0027-vocabulary-notebook-and-lexarbor-submissions.md)）。

## Decisions

- [ADR-0001：按领域语言划分 bounded context](./docs/adr/0001-bounded-context-boundaries.md)
- [ADR-0019：Vocabulary Learning 作为 Student 进程内的独立上下文](./docs/adr/0019-vocabulary-learning-context.md)
- [ADR-0010：将 Admin Portal 迁出为 Ruoyu.Admin](./docs/adr/0010-extract-ruoyu-admin.md)
- [ADR-0011：将 QuestionBank 迁出为 Quaestura](./docs/adr/0011-extract-quaestura.md)
- [ADR-0012：将 DocLibrary 迁出为 Doctheca](./docs/adr/0012-extract-doctheca.md)
- [ADR-0021：教材录音改由 Doctheca 提供](./docs/adr/0021-textbook-audio-from-doctheca.md)
- [ADR-0022：听课记录由 Student 保存](./docs/adr/0022-textbook-listening-records.md)
- [ADR-0023：Mistake 直接消费 StructaDoc 版面检测](./docs/adr/0023-mistake-structadoc-layout-detection.md)

- [ADR-0025: Server Beijing dates and per-pass listening](./docs/adr/0025-server-learning-calendar.md)
- [ADR-0026：背单词计划必须有新词范围](./docs/adr/0026-vocabulary-plan-requires-book.md)
- [ADR-0027：学生生词本与 Lexarbor 释义投稿](./docs/adr/0027-vocabulary-notebook-and-lexarbor-submissions.md)
