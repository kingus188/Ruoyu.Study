# Mistake re-practice implementation dependencies

[Product requirements](../../docs/integrations/mistake-repractice/spec.md) · [Contract and verification plan](../../docs/integrations/mistake-repractice/design.md)

| Order | Repository | Depends on | Implementation and exit condition |
|---|---|---|---|
| 1 | Quaestura | Existing worksheet reader | Catalog spacing, migration and type defaults, admin input and printable batch reads. Verify upgrade and zero override. |
| 2 | Emenda | Catalog identity | Expose scoped source facts, linked IDs and histories. Verify student/subject isolation and visibility. |
| 3 | Studia | Existing learner and storage scope | Verify photo promotion, authorized reads and references for drafts, replace and rollback. |
| 4 | AI Tutor | Paper and evidence contract | Add service-only independent assessment, history comparison and restricted reanalysis. Validate output and retry behavior. |
| 5 | Exercita | 1–4 | Persist lists, publish immutable papers, handle QR returns and grade jobs. Confirm results and compute queues/progress exactly once. |
| 6 | Ruoyu.Study | 1–5 | Authorize both portal flows, replace mistake printing, expose unified homework and statistics. Update provider and consumer documentation. |
| 7 | Integrated verification | 1–6 | Build and test changed projects. Verify authorization, mixed versions, queue transitions, PDF and camera behavior. Keep any deployment separate from implementation. |

Use independent repositories and local branches. No deployment, external publication or remote writes are part of the local implementation.
