# ADR-0053 Agree on the exam record MCP contract and authorization matrix

Accepted for design on 2026-12-28. Implementation is tracked by Ruoyu.Study [R02](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IL6FA1) and [R03](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IL6FA2) and Emenda [E08](https://github.com/philfanzhou/Emenda/issues/226), [E09](https://github.com/philfanzhou/Emenda/issues/227), [E10](https://github.com/philfanzhou/Emenda/issues/228) and [E13](https://github.com/philfanzhou/Emenda/issues/231). This decision changes no gateway code, provider descriptor, migration or configuration.

## Context

[ADR-0052](0052-mcp-provider-gateway.md) makes the User Portal `ruoyu` server the single public MCP endpoint and keeps domain state and validation in Emenda. Emenda [E01](https://github.com/philfanzhou/Emenda/issues/219) and [E02](https://github.com/philfanzhou/Emenda/issues/220) define the private exam record body, evidence rules, stable identity, alignment, precedence, lineage and the field-level authority matrix. An authorized agent needs to read private record summaries, preflight scoped evidence and save additions or corrections through the existing exam envelope without exposing private record state to callers that lack private read access, and without changing the legacy analysis context.

[Exam records tracker](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IL6F9R) coordinates the phased delivery. The wire contract must agree across both repositories before implementation starts.

## Decision

- Add three version 1 provider operations using the existing exam envelope (`examId`, canonical UUID `requestId`, JSON object `payload` of at most 48,000 characters, `maxRequestBytes` 60000, `timeoutSeconds` 45, closed input schema, no identity keys inside the payload):
  - `emenda_get_exam_record` — effect `read`, permission `emenda_get_exam_record`. The sole read entry for private record summaries, coverage and gaps.
  - `emenda_validate_exam_record` — effect `read`, permission `emenda_validate_exam_record`. Side-effect-free preflight that runs exactly the checks commit runs.
  - `emenda_save_exam_record` — effect `write`, permission `emenda_save_exam_record`. Scoped additions and explicit corrections, returning verifiable receipts.
- `emenda_get_exam_analysis_context` keeps its existing contract and response byte-for-byte. It never reveals private record existence, counts, revision, answer-area coverage, pending status or fragments.
- Capabilities are independent grants and never imply one another, except two compound rules:
  - preflight requires BOTH the validate grant and private read access for the same learner, exam and subject;
  - a candidate submission that carries an optional record position reference requires BOTH the candidate submission grant and the record write grant for the same scope, and grants no private read.
- A caller that holds only one prerequisite receives a safe denial that reveals no private state.
- The gateway rechecks compound permissions against the current grant, learner link and authorized exam immediately before delegation. The provider verifies the operation and scope itself and never trusts caller claims or infers unrelated grants.
- Reads are revision-pinned: a slice request names a revision (or the current one) and every subsequent page of that read stays on the same revision. A missing record is distinguishable from an inaccessible one only within the caller's own authorization; a caller without read access cannot probe existence.
- Writes use compare-and-save with an expected revision, a stable request key and a payload digest. Reusing a key with identical content returns the original receipt; reusing it with changed content fails. Large captures use bounded chunks with a staging session bound to operation, learner, exam, actor, expected revision, size, expiry and whole-body digest; a partial chunk never becomes a record, and receipt lookup is scoped to the actor's own authorized receipts.
- Findings and errors are versioned and stable: rule identifier and rule version, severity, a scoped fact or field pointer, and a repair action. Safe responses exist for stale evidence, duplicate scoring groups, untrusted fields and incomplete coverage. Report validation (`emenda_validate_exam_analysis`) stays separate and unchanged.
- Nothing in a response echoes the paper, learner text, credentials or private paths. Denial and revocation outcomes are indistinguishable from a missing record for a caller without access.
- Version negotiation covers the document format, the rule catalog and the guidance bundle. An unsupported combination fails safely and never partially applies. Optional skill operations must not be required by old clients, and the rollout order is provider first, then gateway admission, then client guidance.
- The identity decisions of Emenda E02 are carried without inventing alternatives: containers may carry optional `stableId`, `lineage`, `unresolvedAlignment` and `externalLinks`; `stableId` is service-issued, opaque and never authored by a client, and unknown, invented, foreign or retired identifiers are rejected. A save receipt reports, per submitted reference, `matched`, `created`, `unresolved` or `rejected` with the resulting stable identifier where one exists. Reads expose stable identity, lineage, unresolved alignment and verified external links for the authorized scope and mark unavailable evidence and approximate locators explicitly. Preflight and save surface unresolved alignments and their blocking effect: no scoring-membership change, no mark or score change, no promotion to verified, and no split or merge on the affected scope until new archived evidence or an authorized correction resolves it. Predecessor containers live in prior revisions only; coverage totals count current containers and never double-count a predecessor.
- The agreed wire contract and authorization matrix are [docs/integrations/exam-record.md](../integrations/exam-record.md), with synthetic paired fixtures ([consumer](../integrations/exam-record/fixtures/consumer-v1.json), [provider](../integrations/exam-record/fixtures/provider-v1.json)) carrying the matching contract identifier `ruoyu.study/exam-record/v1`.

## Consequences

- The three record operations are additive. Existing descriptors, the four legacy aliases, the existing 22 exam operations and their grants remain unchanged. The record capability is admitted independently, so disabling it or a failed record descriptor leaves existing exam operations and legacy context working.
- New access requires separately selected record grants; existing grants acquire no new operations and new record permissions grant no authority to change scores, review mistakes or publish reports.
- R02 and R03 can implement gateway admission, delegation and enforcement against one reviewed contract; Emenda E08–E10 and E13 implement the provider operations against the same contract and fixtures. No production enablement is implied by this decision.
- No new public listener, credential path or model dependency is introduced. The workflow is independent of AI Tutor and any particular model.

## References

- [ADR-0052 One public MCP gateway with domain-owned providers](0052-mcp-provider-gateway.md)
- [Exam record MCP contract and authorization matrix](../integrations/exam-record.md)
- [Fixture guide](../integrations/exam-record/fixtures/README.md)
- [Emenda E01 exam records design](https://github.com/philfanzhou/Emenda/blob/main/docs/design/ExamRecords.md)
- [Emenda E02 identity, alignment, precedence and authority](https://github.com/philfanzhou/Emenda/blob/main/docs/design/ExamRecordIdentity.md)
- [Emenda formatVersion 1 schema](https://github.com/philfanzhou/Emenda/blob/main/docs/design/ExamRecords.v1.schema.json)
- [R01 issue](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IL6F9W)
