# ADR-0043 Learning analysis archive in Studia

Accepted, 2026-12-13.

## Context

An analysis can compare correct and incorrect work across exams, homework and classroom observations. A later reader needs to know what was known at the time, which evidence contradicted the explanation and what to check in the next piece of work. Reading a report should require no new submission from the learner.

## Decision

Host the archive as a separate module and PostgreSQL schema within [Studia](./0037-extract-studia.md). It owns formal reports, append-only revisions and versioned materials. A correction appends a snapshot. A new round may refer to an exact earlier revision. Authoring and interpretation remain external. Save selected reports only and exclude chat history.

[Emenda](./0041-emenda-exam-archive.md) owns exams and mistake review. [Exercita](./0035-extract-exercita.md) owns homework and submissions. Evidence excerpts preserve the basis of an assessment. A source identifier grants no access and attaching an exercise creates no assignment.

The [portal integration](../../src/ruoyu.common/docs/bff-shared/AnalysisArchive.md) provides authorized reads. Only a separately authorized external tool may write. Studia filters the response by audience. Learner-linked accounts may include students, so parent-only material requires a separate access decision.

## Consequences

Studia can commit bounded attachments and a revision together, reuse learner identity and recover the archive from one database backup. This adds storage and backup cost to Studia and couples archive retention to profile deletion. Revisit separate storage or deployment if volumes, retention or access requirements diverge. Disable writes before rolling clients back and preserve populated schemas.
