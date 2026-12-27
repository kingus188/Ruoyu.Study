# Exam analysis delivery plan

Design only. [ADR-0052](../../docs/adr/0052-mcp-provider-gateway.md) and the [platform contract](../../docs/integrations/exam-analysis.md) define ownership. Pair this plan with [Emenda's domain design](https://github.com/philfanzhou/Emenda/blob/main/docs/design/ExamAnalysis.md) and [provider proposal](https://github.com/philfanzhou/Emenda/blob/main/docs/Integration/ExamAnalysisProvider.md). Each phase has an observable exit condition. These are future implementation gates, not release claims.

| Phase | Lead and dependencies | Deliverable | Exit condition |
| --- | --- | --- | --- |
| 1. Private provider contract | Ruoyu.Study with Emenda | Admit one private provider, define namespace, version and permission descriptors, preserve existing aliases and test delegated identity. | Existing read-only clients and grants still work. A fake second provider cannot shadow a tool, leak learner data or expand permissions. |
| 2. Skill distribution | Ruoyu.Study and Emenda after 1 | Negotiate native capabilities and provide tool fallback and an installable package from one de-identified sample release. | Three clients obtain the same version and digest. A host without extension support still reads tools. A broken manifest disables only that skill. |
| 3. Paper report | Emenda leads, both portal BFFs consume | Add per-exam Markdown revisions, trusted reference resolution, controlled draft and publication, teacher editing and learner reading. Can proceed alongside 2 after the scope contract is fixed. | Free headings and ordinary tables survive editing. Concurrent saves conflict safely. A learner sees only approved revisions. The teacher sees only linked learners in assigned subjects. |
| 4. Scoped operations | Emenda with Ruoyu gateway after 1 and 3 | Bind score, page, review, draft and publishing services to separate grants. Add upload staging, idempotency, receipts and private preview. | Resume after interruption without duplicate items. A read grant cannot write. No stale token overwrites work. Every confirmed item belongs to the selected exam. |
| 5. Teaching workflow | Emenda after 2 and 4 | Publish versioned workflow, grading, annotation, mistake and review guides, subject references and validation rules. | Different agents can produce different prose while meeting the same evidence and correctness checks. A client bypassing instructions still fails invalid submissions. |
| 6. Two PDF choices | Emenda renderer and Ruoyu.Study shared UI after 3–5 | Render complete snapshots and deliver them to both portals and authorized agents. Preserve the existing standard browser export. | Both roles get the same published content. Verify source order, marks, formulas, pagination, cancellation, mixed orientation and no silent partial download. |
| 7. Legacy compatibility and rollout | Both repositories after 6 | Rehearse selective import and exercise the release sequence below in isolated environments. | Existing exams keep IDs, raw pages, scores, marks and confirmed items. A second import is idempotent. Both original and new workflows survive rollback rehearsal. |
| 8. Additional providers | Owning repositories after the pilot | Onboard providers individually and add a Ruoyu composite skill only for an actual multi-domain workflow. | One client connection remains sufficient. One provider can fail or be disabled without granting or breaking unrelated tools. |

## Reference scenarios

Use fabricated or de-identified equivalents. Never commit production photos, names, IDs, tokens, reports or answer cards. Verify expected counts against the fixture before comparing outputs. The two example layouts are illustrations, not mandatory chapter or page counts.

| Fixture | Acceptance |
| --- | --- |
| Physics, 14 originals, 169 marks, 10 reviewed items | A 88/100 and B 13/18 reconcile to 101/118. A short narrative can prioritize three checks worth 2 + 2 + 1. Label the possible 5 points as conditional. Preserve all 14 originals and red marks. |
| Chemistry, 8 paper images and 2 answer cards, 120 marks, 7 reviewed items | Reconcile 36/45 plus 22/55 to 58/100. Show the 22 points lost across two major questions separately from 6 potentially recoverable points on two choice questions. Verify chemical notation, calculation table, red marks, final answer evidence and mixed rotations. |
| Boundary cases | Reviewed zero errors, unanswered questions, unknown sub-scores, no report, pending decisions, 60 pages, long formulas and tables, hidden annotations, concurrent teacher edit, lost access and a failing last image. |

Check mobile and desktop in both portals. Compare normalized results, scope and rendering against a reviewed rubric across clients. Record bundle version and renderer version. Separate mechanical checks from expert judgments of teaching accuracy. For actual legacy papers, require a separate authorized import with an identity and source review. Never treat all saved page notes as a publishable report.

## Release and recovery

1. Follow [release and deployment](../../docs/release-and-deployment.md). Test provider schemas and contract snapshots, gateway grants, portal APIs and browser workflows before enabling the feature. Prepare backups of new persistent report records and assets.
2. Release compatible private provider reads and additive storage first. Deploy the gateway and portal consumers with new capabilities disabled. Verify old readers, renderer availability and scoped artifact downloads before enabling writes for a limited test cohort.
3. Enable draft editing, review, publication and complete export independently. Monitor safe counts for denied calls, conflicts, incomplete jobs, render failures and client compatibility. Never log learner content. No deployment, production switch or bulk backfill is authorized by the plan.
4. On failure, disable the affected capability, stop new jobs and reconcile any accepted writes by receipt. Retain published revisions and compatible readers. Revert to existing reads and standard export without dropping populated storage, reopening reviews or re-enabling direct public provider access.
