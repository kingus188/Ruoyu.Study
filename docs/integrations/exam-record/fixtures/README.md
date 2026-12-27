# Exam record MCP fixture guide

Synthetic interface fixtures for the [exam record MCP contract](../../exam-record.md) under [ADR-0053](../../../adr/0053-exam-record-mcp-contract.md). Both files carry the same contract identifier `ruoyu.study/exam-record/v1` and contract version `1`.

- [Consumer fixtures](consumer-v1.json) describe public `/mcp` calls, the required grants, the gateway allow/deny decision and, for allowed cases, the provider case whose result the consumer receives.
- [Provider fixtures](provider-v1.json) contain the three reviewed descriptor entries, the private delegated request for each case and the expected provider result. Cases with `steps` represent one logical staged save: every step shares the envelope `requestId` and payload `requestKey`, while each dispatch carries its own delegation `invocation`.

Paired cases share `caseId` and identical public arguments. `expected.publicResultCase` or `expected.publicResultStep` on a consumer case resolves to the matching provider result. Cases are independent scenarios; the same synthetic exam may appear with alternative revision histories. All identifiers, answers, timestamps and digests are synthetic; no real student material, names, identifiers or private paths are present.

| Case | Polarity | Consumer | Provider | Scenario |
| --- | --- | --- | --- | --- |
| `tool-only-read-empty` | positive | yes | yes | Tool-only client reads an authorized exam with no prior record, extraction job/version or report. |
| `no-extraction-version-save` | positive | yes | yes | Direct save from an empty baseline on an exam with no extraction version. |
| `no-mistakes-validate` | positive | yes | yes | Preflight of an all-correct paper with no mistakes and no candidate links. |
| `older-client-legacy-context` | positive | yes | yes | Older client without record tools or skills calls the unchanged legacy analysis context. |
| `read-question-slice-pinned` | positive | yes | yes | Revision-pinned question slice with identity, lineage, alignment, verified links and evidence markers. |
| `preflight-stale-evidence` | negative | yes | yes | Preflight rejects stale evidence. |
| `preflight-duplicate-groups` | negative | yes | yes | Preflight rejects duplicate scoring groups. |
| `save-untrusted-field` | negative | yes | yes | Nested identity field rejected before delegation and independently by the provider. |
| `preflight-incomplete-coverage` | negative | yes | yes | Declared-but-uncaptured scope accepted with explicit coverage gaps. |
| `preflight-compound-missing-read` | negative | yes | yes | Validate grant without private read access receives a safe denial. |
| `preflight-compound-missing-validate` | negative | yes | no | Read grant without validate grant receives a safe denial at the gateway. |
| `save-receipt-other-actor` | negative | yes | yes | Another authorized actor cannot read actor A's receipt. |
| `candidate-reference-missing-write` | negative | yes | no | Candidate grant alone cannot submit a record position reference. |
| `candidate-reference-with-write` | positive | yes | yes | Candidate plus record write grants submit a candidate linked to a response position without private read access. |
| `save-staged-chunks-and-receipt` | positive | yes | yes | Bounded chunk staging, commit and receipt lookup for one logical save. |
| `unsupported-document-format` | negative | yes | yes | Unsupported document format fails safely without partial application. |
| `unresolved-alignment-blocks-mark` | negative | yes | yes | Preflight rejects a mark change on a scope carrying unresolved alignment. |

These files are review artifacts, not gateway code or contract snapshots under `src/user_portal/backend/WebApi/Mcp/Contracts/`.
