# ADR-0044 Assign a report exercise as ordinary homework

Accepted, 2026-12-13. Extends [ADR-0043](./0043-learning-analysis-archive.md).

A teacher can assign a learner-visible exercise PDF from a specific report revision. The PDF already exists and the report must remain reproducible. A new report revision must not change what the learner was asked to complete.

The teacher portal checks the managed learner and subject. Studia reserves one homework ID per attachment. The portal uses the existing Exercita Normal creation contract with that ID and a link attachment. Only a confirmed link is evidence of publication. Requests with uncertain outcomes reuse the reservation. Report text and materials remain immutable. Exercita owns submission and review.

The [portal contract](../../src/ruoyu.common/docs/bff-shared/AnalysisArchive.md#assigning-an-exercise) uses authenticated downloads. This keeps the PDF private without making a second copy. Access depends on Studia retaining the original and the reader still having permission. Deleting a task leaves a historical reference. No new Exercita endpoint, schema or deployment is required.
