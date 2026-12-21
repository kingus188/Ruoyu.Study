# ADR-0046. Publish paper-based mistake re-practice through Homework

**Implemented in local branches.** The [product behavior](../integrations/mistake-repractice/spec.md) is agreed. The ownership and integration choices below are the implementation contract. They describe no deployed change.

## Context

A learner or one of several teachers can compose a paper for the same student. Each author needs a private persistent selection. Once assigned, the paper must appear in the existing homework queues, survive edits to the catalog, accept photographed returns and support one shared confirmation. Several original mistakes may correspond to a single printed question.

[ADR-0039](0039-question-bank-homework-worksheets.md) links a teacher-approved PDF to ordinary homework. The new flow needs a learner creator, a preview before final QR stamping, independent AI assessment, cancellation and seven visible states. [ADR-0042](0042-independent-worksheet-archives.md) separates family photo archives from analysis. Starting grading here is an explicit homework operation. It must never start recognition on a family archive.

## Decision

- **Exercita** owns one new Homework kind, `MistakeRepractice`, including private lists, publication, assigned PDF, page map, submissions, grading coordination, current results and derived progress. The item key is the student plus catalog question across papers and the assignment plus question within a paper. Publication can commit homework, links and draft consumption together.
- **Emenda** owns original mistakes, original causes, collection time and links to catalog questions. It supplies authorized facts and corrects the derived index through a versioned read contract. It does not receive a new original error for a failed attempt. Do not restore the retired practice routes or table.
- **Quaestura** owns the reusable printable content, default answer space and per-picture print widths. After successful publication, Exercita sends changes to these two defaults through a dedicated revision-checked operation. The catalog controls image identity and all question content. Use the immutable assigned PDF and returned pages as assessment evidence. Retain identifiers for tracking and retrieve historical error evidence for comparison independently of the catalog.
- **Studia** remains the learner identity and homework image promotion boundary under [ADR-0005](0005-homework-image-promotion-and-reference-ownership.md). Exercita owns durable homework references including saved page drafts. **AI Tutor** performs private, scoped analysis without owning the work, changing results or granting access.
- **Ruoyu.Study** hosts both browser flows and the authorization adapters. Derive actors on the server under [ADR-0002](0002-homework-identity-authority.md). Retain the student's linked-account scope and the teacher's student and subject checks on each operation. Keep business data out of portal storage.

## Trade-offs and rejected alternatives

Extending Emenda's old practice storage would introduce a second assignment and queue lifecycle. Composing a normal task from an invented teacher identity would lose author and cancellation semantics. Keeping lists or published content only in a browser would lose cross-device state and durable evidence. Reusing the catalog answer at grading time would make a printed paper depend on a later mutable answer.

A dedicated Homework kind requires explicit support in every list, counter and consumer. Full scoped reads trade higher per-request work for immediate reconciliation. Publication rechecks links and current catalog revisions. Retaining the assigned PDF and current submitted photos makes their backup and lifetime part of the Homework contract. See the [technical design](../integrations/mistake-repractice/design.md) for migration, failure handling and rollback.

This decision extends the relationship between Question Catalog, Mistake Learning and Homework. It leaves existing ordinary worksheet publication, attachment handling, exam archives and other homework kinds unchanged.
