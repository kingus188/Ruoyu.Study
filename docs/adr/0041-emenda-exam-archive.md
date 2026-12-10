# ADR-0041 Exam archives and worksheet intake in Emenda

Accepted, 2026-12-10.

Exam archives and mistake intake both operate on ordered worksheet photos. Emenda owns the uploaded originals, display variants, archive metadata and extraction job binding. A paper can be read and scored independently of its job. Rotation writes a job-specific image and job cleanup preserves archive originals.

The portal validates the account mapping and signs each collection operation. It forwards one bounded image per request and submits the ordered receipt IDs. Emenda handles retries, analysis and result retention internally. The empty Studia archive is retired after switching the portal. Studia continues to own learner profiles and shared conversation originals.
