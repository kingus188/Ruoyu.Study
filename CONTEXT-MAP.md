# Context Map

Ruoyu.Study contains multiple bounded contexts. Contexts are divided by domain language and data ownership; they do not map mechanically to the number of microservices or Portals.

## Contexts

- [Identity and Access](https://github.com/philfanzhou/SignaCore/blob/main/CONTEXT.md) — maintained in a separate repository; defines authentication accounts, credentials, tokens and app registrations.
- [Teaching Staff](./docs/contexts/teaching-staff/CONTEXT.md) — defines teachers, staff identity and subject assignments in `src/teacher_portal/`.
- [Learner](https://github.com/philfanzhou/Studia/blob/main/CONTEXT.md) — defines student profiles, account mappings, open subjects and learning image capture.
- [Student tutoring](./docs/adr/0051-studia-tutoring.md) — Studia owns admitted questions, ordered images, answers and execution attempts. Authorized agents can read these records for analysis.
- [Learning Analysis](./docs/adr/0043-learning-analysis-archive.md) — a separate module in Studia owns formal reports, revision history and associated materials. Source records remain in their original contexts.
- [Vocabulary Learning](./docs/contexts/vocabulary-learning/CONTEXT.md) — defines vocabulary learning plans, memory cards, review scheduling and vocabulary statistics; Student forwards requests to Lexarbor following the [Lexarbor handoff](./docs/adr/0033-lexarbor-learner-handoff.md).
- [Mistake Learning](https://github.com/philfanzhou/Emenda/blob/main/CONTEXT.md) — maintained in the separate repository Emenda (formerly `src/services/ruoyu.mistake`, ADR-0031); defines learner mistakes, original answers, review and root causes.
- [Homework](https://github.com/philfanzhou/Exercita/blob/main/CONTEXT.md) — maintained by Exercita ([ADR-0035](docs/adr/0035-extract-exercita.md)). It defines homework assignment, submission, review and periodic check-ins.
- [Question Catalog](https://github.com/philfanzhou/Quaestura/blob/main/CONTEXT.md) — maintained in the separate repository Quaestura (formerly `src/services/ruoyu.questionBank`, ADR-0011); defines reusable questions, question content, knowledge points and tags.
- [Document Library](https://github.com/philfanzhou/Doctheca/blob/main/CONTEXT.md) — maintained in the separate repository Doctheca (formerly `src/services/ruoyu.doclibrary`, earlier named `ruoyu.docretrieval`, ADR-0012); defines document files, parse results, content blocks and parse images.

## Relationships

- [Ruoyu MCP gateway and domain providers](./docs/adr/0052-mcp-provider-gateway.md) — the target design keeps external agent access and cross-domain skills in Ruoyu.Study. Emenda owns single-exam reports and teaching skills. Studia retains learning assessments across sources.

- **Mistake Learning, Question Catalog and Homework** — [ADR-0046](./docs/adr/0046-mistake-repractice.md) describes [paper-based mistake re-practice](./docs/integrations/mistake-repractice/spec.md). Mistake Learning supplies original error evidence and catalog references. Question Catalog supplies print content and accepts changed print defaults from Homework after publication. Homework owns the assigned paper, return, assessment and progress.

- [Learning Analysis → Homework](./docs/adr/0044-assign-analysis-exercises.md) — Studia keeps the association between one versioned exercise and its ordinary Exercita homework. The teacher portal coordinates publication.

- **Teaching Staff → Identity and Access**: Teaching Staff provides the facts of Teacher business identity; Identity and Access combines authentication results with business identity claims.
- **Learner → Identity and Access**: Learner links authentication accounts to Students through Account Mapping.
- **User Portal → Mistake Learning**: The [Ruoyu MCP server](./docs/adr/0049-portal-mcp.md) owns device consent, student grants, tool discovery and revocation. Emenda verifies the portal caller and signed learner before reading confirmed mistakes and images.
- **Learner → Mistake Learning**: Learner provides Students, Source Uploads and classified learning images; Mistake Learning independently owns the analysis and review lifecycle. Mistake Learning has moved out to the separate repository Emenda (ADR-0031), so this relationship now crosses repository boundaries: Emenda calls Studia to hold, read and release shared originals under its service identity.
- **Learner → Homework**: Learner provides Students and learning image capture results; Homework independently owns the assignment, submission and grading lifecycle.
- **Learner → Vocabulary Learning**: Learner provides Students; Vocabulary Learning independently owns the lifecycle of plans, memory cards, review scheduling and statistics ([ADR-0019](./docs/adr/0019-vocabulary-learning-context.md)).
- **Vocabulary Learning and Homework**: Vocabulary study is a separate, continuous daily routine. Historical planId homework references are kept only for auditing; they do not enter homework lists, counts or pagination ([ADR-0024](./docs/adr/0024-vocabulary-continuous-daily-routine.md)).
- **Teaching Staff → Learner**: Staff Membership determines staff identity; Learner still independently owns Students.
- **Teaching Staff → Mistake Learning**: Staff review Mistake Items as reviewers without taking ownership of them. Mistake Learning is maintained in the separate repository Emenda (ADR-0031); staff reach it through the Portals' BFF boundary, which is now the authorization boundary for these checks.
- **Teaching Staff → Homework**: Teachers assign and review Homework; Staff Membership and Homework data stay separate. Teacher identity, managed students and subject permissions are validated by the Teacher Portal BFF at the request boundary (PD-006 option A, see [ADR-0002](docs/adr/0002-homework-identity-authority.md)).
- **Teaching Staff → Vocabulary Learning**: Teachers assign, take over or modify a student's vocabulary learning plan, and can add words to or remove items from the student's vocabulary notebook, without taking ownership of learning records; teacher identity, the English subject and managed-student checks are completed by the Teacher Portal at the request boundary.
- **Question Catalog and Homework**: The Teacher Portal selects ordered Question IDs from Quaestura. Exercita owns the reviewed PDF and its association with Normal Homework. See [ADR-0039](docs/adr/0039-question-bank-homework-worksheets.md).
- **Question Catalog and Mistake Learning**: Question Catalog has moved out to the separate repository Quaestura (ADR-0011); even before the move it had no direct integration with Mistake Learning and had no portal consumer at the time of extraction. A Question is reusable content; a Mistake Item is a learner-specific record.
- **Document Library and Question Catalog**: The two have moved out to the separate repositories Doctheca (ADR-0012) and Quaestura (ADR-0011); neither before nor after the move was there an implemented import contract, and no planned dependency is established.

## Shared Language

`ruoyu.common` provides a limited Shared Kernel:

- **Subject**: The subject that learning content belongs to.
- **Grade**: The grade of a learner or of learning content.
- **Actor Role**: The business role name in an authentication claim.
- **Classification**: The category under which a learning image is dispatched to Mistake Learning or Homework.

The Shared Kernel does not own any context's state machines, entity lifecycles or data ownership.

## Adapters and Infrastructure

- The student collection groups the mistake workspace, [exam archive](./src/user_portal/docs/modules/ExamArchive.md) and [learning reports](./src/ruoyu.common/docs/bff-shared/AnalysisArchive.md). Emenda owns [independent worksheet and exam archives](./docs/adr/0042-independent-worksheet-archives.md), ordered originals, image variants, current exam page annotations and optional linked analysis jobs. Teaching Staff can [read and annotate a linked student’s papers](./src/ruoyu.common/docs/bff-shared/MistakeReviewBff.md#teacher-exam-archive) within their assigned subjects. Unclassified exams remain private to the learner’s linked accounts. See [ADR-0041](./docs/adr/0041-emenda-exam-archive.md).

- User Portal checks Account Mapping and coordinates [student tutoring](./src/user_portal/docs/Integration/ManagedTutoring.md) without a business database. AI Tutor generates replies from supplied context. Studia holds [shared originals](./docs/adr/0036-shared-student-originals.md) by conversation. AI Tutor’s [earlier conversation and memory ownership](./docs/adr/0029-student-scoped-ai-tutor-state.md) applies to historical records.
- Apart from Teaching Staff, the capabilities of Teacher Portal are BFF adapters.
- Each Portal's administration console is an administrative adapter for that Portal's business, restricted to explicitly configured client networks and signed in with the SignaCore administrator role; it owns no domain data of its own ([ADR-0030](./docs/adr/0030-portal-hosted-administration.md)). User Portal and Teacher Portal each host one.
- Storage Audit, formerly owned by the separate repository Ruoyu.Admin, is retired together with Ruoyu.Admin ([ADR-0030](./docs/adr/0030-portal-hosted-administration.md)); no context in this repository observes unreferenced objects in object storage. Its StorageReferences v1 contract with Learner, Mistake Learning and Homework was removed in ADR-0030 step 4, together with their snapshot tables.
- The optional standalone [Emenda extraction adapter](./src/ruoyu.common/docs/bff-shared/EmendaExtraction.md) authorizes current Learner Account Mapping and staff subjects before forwarding worksheet intake, current question and crop reads, review or text correction. Emenda owns extraction and generated mistake state; the independently configured workflow does not reconfigure the existing `MistakeService` client or migrate its records.
- `ruoyu.common`, object storage, search, caching, service discovery and AI Providers are not domain contexts.
- StructaDoc (separate repository) is the external parsing adapter for Document Library: StructaDoc owns storage of Document File originals and Document Parse output, while Document Library keeps references, local copies of Parse Blocks/Parse Images, search and metadata analysis (ADR-0009). Document Library has moved out to the separate repository Doctheca (ADR-0012), so this parsing adapter relationship now exists entirely between two external repositories. Layout detection (ADR-0023) also moved with the mistake service: its consumer is now the external repository Emenda (formerly the in-repo Mistake service, ADR-0031), with the `Mistake:Layout:*` config keys and the scoped key unchanged — Student keeps the originals and immutable snapshots, Emenda owns the layout jobs and accepted results, and StructaDoc archives nothing for that route.
- Doctheca (separate repository, Document Library, ADR-0012) owns textbook audio and how it is attached to the textbook structure: Student and User Portal provide [read-only catalogs, playback links and byte forwarding](https://github.com/philfanzhou/Studia/blob/main/docs/modules/TextbookAudio.md) only through its internal API (ADR-0021). This is consumption of an external product, does not form a context relationship, and does not change data ownership for vocabulary learning. Students' listening records (per-pass content duration, validity and calendar check-ins) are stored by Student, which only references Doctheca IDs and snapshots names at creation time (ADR-0022).
- Lexarbor owns the catalog and vocabulary learning. Student forwards the existing Portal routes, provisions identities and delivers profile deletions. See [Student deployment](https://github.com/philfanzhou/Studia/blob/main/docs/development/Deployment.md#lexarbor-business-api-keys).

## Decisions

- [ADR-0001: Divide bounded contexts by domain language](./docs/adr/0001-bounded-context-boundaries.md)
- [ADR-0019: Vocabulary Learning as a separate context inside the Student process](./docs/adr/0019-vocabulary-learning-context.md)
- [ADR-0010: Move Admin Portal out as Ruoyu.Admin](./docs/adr/0010-extract-ruoyu-admin.md)
- [ADR-0011: Move QuestionBank out as Quaestura](./docs/adr/0011-extract-quaestura.md)
- [ADR-0012: Move DocLibrary out as Doctheca](./docs/adr/0012-extract-doctheca.md)
- [ADR-0021: Textbook audio is provided by Doctheca](./docs/adr/0021-textbook-audio-from-doctheca.md)
- [ADR-0022: Listening records are stored by Student](./docs/adr/0022-textbook-listening-records.md)
- [ADR-0023: Mistake consumes StructaDoc layout detection directly](./docs/adr/0023-mistake-structadoc-layout-detection.md)

- [ADR-0025: Server Beijing dates and per-pass listening](./docs/adr/0025-server-learning-calendar.md)
- [ADR-0026: A vocabulary plan must have a new-word scope](./docs/adr/0026-vocabulary-plan-requires-book.md)
- [ADR-0027: Student vocabulary notebook and Lexarbor meaning submissions](./docs/adr/0027-vocabulary-notebook-and-lexarbor-submissions.md)
- [ADR-0028: Lexarbor selects learning question types and hides letters](./docs/adr/0028-lexarbor-selects-learning-question-types.md)
- [ADR-0030: Portals host their own administration; retire Ruoyu.Admin and Storage Audit](./docs/adr/0030-portal-hosted-administration.md)
- [ADR-0031: Retire the in-repo Mistake service and move to the external Emenda product](./docs/adr/0031-retire-mistake-to-emenda.md)
- [ADR-0034: Retire the Assistant Portal](./docs/adr/0034-retire-assistant-portal.md)
- [ADR-0032: Expand learned words through the Vocabulary Notebook](./docs/adr/0032-vocabulary-notebook-word-family.md)

- [ADR-0038: Prepare model images in AI Tutor](./docs/adr/0038-tutor-model-image-preparation.md)
