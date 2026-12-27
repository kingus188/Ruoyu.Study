# Exam record MCP contract and authorization matrix

**Target wire contract v1, contract ID `ruoyu.study/exam-record/v1`.** This contract is agreed between Ruoyu.Study and Emenda under [ADR-0053](../adr/0053-exam-record-mcp-contract.md), the gateway decision in [ADR-0052](../adr/0052-mcp-provider-gateway.md) and the existing [Ruoyu MCP contract](../../src/user_portal/docs/Integration/Mcp.md). It specifies `emenda_get_exam_record`, `emenda_validate_exam_record`, `emenda_save_exam_record` and the optional candidate record reference. [R02](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IL6FA1) registers and delegates the operations; [R03](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IL6FA2) enforces grants; Emenda [E08](https://github.com/philfanzhou/Emenda/issues/226), [E09](https://github.com/philfanzhou/Emenda/issues/227), [E10](https://github.com/philfanzhou/Emenda/issues/228) and [E13](https://github.com/philfanzhou/Emenda/issues/231) implement the provider. This document changes no gateway code, no provider descriptor under `src/user_portal/backend/WebApi/Mcp/Contracts/`, no migration and no configuration.

The domain body is owned by Emenda: [ExamRecords.md](https://github.com/philfanzhou/Emenda/blob/main/docs/design/ExamRecords.md) is the semantic authority for formatVersion 1, [ExamRecordIdentity.md](https://github.com/philfanzhou/Emenda/blob/main/docs/design/ExamRecordIdentity.md) for identity, alignment, precedence, lineage and the authority matrix, and [ExamRecords.v1.schema.json](https://github.com/philfanzhou/Emenda/blob/main/docs/design/ExamRecords.v1.schema.json) is the structural authority. Where a domain rule and a wire projection differ, the Emenda specification defines the body meaning and this contract defines the wire envelope, authorization and safe-failure behavior. Synthetic examples in [ExamRecordsExamples.md](https://github.com/philfanzhou/Emenda/blob/main/docs/design/ExamRecordsExamples.md) and [ExamRecordIdentityExamples.md](https://github.com/philfanzhou/Emenda/blob/main/docs/design/ExamRecordIdentityExamples.md) illustrate the body; [R01](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IL6F9W) defines this wire contract.

## Contract identity and shared envelope

| Public tool | Provider local name | Permission | Effect | Purpose |
| --- | --- | --- | --- | --- |
| `emenda_get_exam_record` | `get_exam_record` | `emenda_get_exam_record` | `read` | Sole read entry for private record summaries, coverage, gaps, revision-pinned slices, rules discovery and the evidence baseline. |
| `emenda_validate_exam_record` | `validate_exam_record` | `emenda_validate_exam_record` | `read` | Side-effect-free preflight that runs exactly the checks commit runs. |
| `emenda_save_exam_record` | `save_exam_record` | `emenda_save_exam_record` | `write` | Scoped additions and explicit corrections, returning verifiable receipts. |

All three operations use version 1 of the existing exam envelope:

- Arguments are a single closed JSON object containing required `examId` (canonical UUID of the archived exam), `requestId` (canonical UUID of the logical write, preserved across every dispatch and retry of that write) and `payload` (a JSON object encoded as a string, at most 48,000 characters). No other argument is accepted.
- `maxRequestBytes` is 60,000; `timeoutSeconds` is 45; the complete HTTP message stays within the existing 64 KiB gateway envelope. A provider descriptor entry must match these limits and the exact closed input schema of the existing exam operations in [emenda.exam.v1.json](../../src/user_portal/backend/WebApi/Mcp/Contracts/emenda.exam.v1.json).
- The payload is one JSON object with no duplicate property names and depth at most 32. No identity key is accepted anywhere inside it, case-insensitively at any depth, including arrays: `actor`, `actorId`, `teacherId`, `reviewerId`, `accountId`, `student`, `studentId`, `learner`, `learnerId`, `grantId`, `caller`, `examId`, `subject`, `subjectId`, `operation`. The gateway rejects a violating payload before delegation; the provider rejects it independently.
- The gateway resolves the learner from the current grant and the subject from trusted archive records. It binds grant, account, exam, subject, `requestId`, invocation and the lowercase SHA-256 of the UTF-8 payload string in the existing delegation format `v1.<grant>.<account>.<exam>.<subject>.<requestId>.<invocation>.<payloadDigest>` and signs the exact purpose `mcp-exam:<operation>:<delegation>`.
- One `requestId` is preserved across the entire logical write — begin, every part, commit, receipt lookup and any retry of the same dispatch — as required by the [Ruoyu MCP contract](../../src/user_portal/docs/Integration/Mcp.md) and the Emenda [provider transport](https://github.com/philfanzhou/Emenda/blob/main/docs/Integration/ExamAnalysisProvider.md#private-submission-transport), while every dispatch carries its own fresh `invocation` identity. Every dispatch rechecks the current grant, learner link, staff subject assignment and authorized exam. Preserve the exact payload string across a retry of the same dispatch.

Every non-denial response carries the common members `contractId` (the string `ruoyu.study/exam-record/v1`), `operation` (the public tool name) and `versions`:

```json
{
  "contractId": "ruoyu.study/exam-record/v1",
  "operation": "emenda_get_exam_record",
  "versions": {
    "contract": { "id": "ruoyu.study/exam-record/v1", "version": 1 },
    "documentFormat": { "current": 1, "supported": [1] },
    "ruleCatalog": { "current": { "version": "2026-12-01", "digest": "<lower-case SHA-256>" } },
    "guidanceBundle": { "name": "emenda-exam-records", "version": "1.0.0", "digest": "<lower-case SHA-256>" }
  }
}
```

`guidanceBundle` is an object or explicit `null` when no bundle is offered. `versions` is omitted only from the safe denial.

**Safe denial.** A caller without effective access receives one response with no `versions`, operation data or existence indicator:

```json
{
  "contractId": "ruoyu.study/exam-record/v1",
  "operation": "emenda_validate_exam_record",
  "error": {
    "code": "record_unavailable",
    "severity": "error",
    "ruleId": "ruoyu.exam-record/record_unavailable",
    "ruleVersion": "1",
    "pointer": "/",
    "repair": "The operation is unavailable for the current grant and scope."
  }
}
```

`record_unavailable` is returned identically when a required grant is absent or revoked, when the learner link is missing, when the exam or subject is outside the caller's authorization, and when a record does not exist for a caller without access. It never reveals whether an exam or record exists, its revision, counts, coverage, pending status, findings or associations. A caller that holds only one prerequisite of a compound permission receives this same safe denial.

## Versions and negotiation

### Three independent version dimensions

| Dimension | Where identified | Compatibility rule |
| --- | --- | --- |
| Document format | `formatVersion` in the record body; `versions.documentFormat` on the wire | Currently `1`. An incompatible meaning change requires a new `formatVersion`. A stored snapshot is never downgraded or rewritten in place. |
| Rule catalog | `rules.version` and `rules.digest` in the body; `versions.ruleCatalog.current` on the wire | The document records the catalog applied at its last reconciliation. Old snapshots remain readable under their recorded catalog version; verified facts are not silently rewritten. |
| Guidance bundle | Optional `guidance` in the body; `versions.guidanceBundle` on the wire | Guidance never overrides facts. Omitted or `null` body guidance keeps its Emenda body meaning; a new revision records the negotiated bundle or `null`. |

### Request compatibility

Every operation payload may carry an optional `compatibility` object. It is closed and has three optional members:

| Member | Meaning |
| --- | --- |
| `documentFormatVersions` | Non-empty array of integers the client supports. When present, a stored or submitted format version outside the list fails with `incompatible_format`. When omitted, the service uses its supported formats. |
| `ruleCatalogVersions` | Array of rule-catalog version strings the client supports. When present, a write or preflight fails with `incompatible_rules` if the service's current catalog is not listed; a read fails with `incompatible_rules` if the snapshot's recorded catalog is not listed. When omitted, the service uses its current or recorded catalog. |
| `guidanceBundle` | Exact `{name, version, digest}` bundle the client pins, or `null` to require that no bundle is offered. When present, a mismatch with `versions.guidanceBundle` fails with `incompatible_guidance`. When omitted, any offered bundle is accepted and reported. |

When `compatibility` is omitted, the service applies contract version 1 defaults and reports the effective values in `versions`. A client must treat an unsupported value in `versions` as terminal and must not partially apply any result. A request with an unsupported combination of document format, rule catalog and guidance bundle fails with one of the diagnostics in the catalogue, includes `versions` in the response, returns no record fragments and creates no record, revision, staging session or receipt. Readability of an older stored format is defined by the Emenda compatibility matrix; this contract adds no in-place conversion.

### Existing descriptors before implementation

- The existing `emenda.v1.json` descriptor and its four legacy aliases stay byte-for-byte unchanged, as do the 22 operations in `emenda.exam.v1.json` and their permissions, effects, schemas and limits. `emenda_get_exam_analysis_context` keeps its existing contract and response byte-for-byte.
- The three record operations are additive descriptor entries at operation version 1. R02 synchronizes the reviewed schema, effect, permission, version and limits on both sides; a provider descriptor must not be edited before the matching gateway policy exists.
- The record capability is an optional capability. The gateway admits the capability independently from the existing exam operations: when the capability is disabled, or when its descriptor entries fail validation or version negotiation, the gateway exposes none of the three record operations and denies direct calls to them, while the existing exam operations, the legacy context operation and their grants continue unchanged. The capability never falls back to another provider or to a legacy route.
- Older clients that do not know the record tools keep their tool list, grants and behavior. Optional skill operations are never required by old clients: a tool-only client can discover and invoke any granted record tool through ordinary `tools/list` and `tools/call`, a native Skills host and a local package resolve the same guidance, and shared guidance never grants permission.

### Rollout order and safe-failure matrix

Rollout order is fixed: **provider first, then gateway admission, then client guidance.**

1. Emenda deploys the record handlers behind its existing off-by-default exam-operation switch and keeps the previous advertised descriptor until gateway admission is ready.
2. The gateway operator admits the three reviewed policy entries and enables the record capability for granted callers. Legacy paths stay enabled.
3. Client guidance and skill packages are released last. They declare required and optional grants, never confer access, and do not disable old workflows when absent.

Rollback runs in the reverse order: disable or remove gateway record admission first, then disable provider record serving, then roll back guidance. Device grants are not rewritten by rollback. Unfinished staging sessions are discarded and never become records; committed receipts remain readable only while the capability and the caller's grant are present.

| Provider record capability | Gateway admission | Client | Safe result |
| --- | --- | --- | --- |
| Absent or older descriptor | Any | Any | Record tools are absent from public discovery and direct calls receive `record_unavailable`; legacy operations are unaffected. |
| Present v1 | Disabled, absent or failed validation | Any | None of the three record tools is exposed; direct calls receive `record_unavailable`; existing exam operations, legacy context and their grants are unchanged. |
| Present v1 | Admitted v1 | Older client or grant without record permissions | `tools/list` omits the record tools; legacy context is unchanged; direct record calls receive `record_unavailable`. |
| Present v1 | Admitted v1 | Granted client | Operations proceed under the authorization matrix below. |
| Present changed schema, effect, permission, version or limits | Admitted v1 | Any | The record capability fails admission; none of the three tools is exposed; legacy operations continue. |
| Present v1 | Admitted v1 | Unsupported document, rule or bundle combination | The operation fails safely with the matching diagnostic and `versions`; no partial read, mutation or staging occurs. |
| Present v1, unavailable or timed out | Admitted v1 | Granted client | The call gets a scoped unavailable result; other providers continue. A write with an unknown outcome is reconciled by identical retry under the same `requestId` and request key, or by receipt lookup, never under a new request key or `requestId`. |
| Present v1, permission revoked mid-operation | Admitted v1 | Granted client | The next dispatch, commit or receipt lookup receives `record_unavailable`; staged data never commits. |

## Operation: `emenda_get_exam_record`

**Effect `read`; permission `emenda_get_exam_record`.** This is the sole read entry for private record summaries, coverage, gaps, revision-pinned slices, rules discovery and the evidence baseline. A read never initiates a write, staging session, receipt, job, candidate or migration.

### Input

The closed payload has optional `view` (`summary`, `pages` or `questions`; default `summary`), optional `revision` (positive integer; omitted means the current revision) and optional `cursor` (opaque, accepted only for `pages` and `questions` and only together with `revision`). `summary` with `cursor`, a `cursor` without `revision`, or any unknown member is rejected with `invalid_request`; a cursor that is malformed, foreign or bound to another revision than the request pins is rejected with `invalid_cursor`.

### Empty state

For an authorized exam with no prior record, extraction job, extraction version or report, the response has `recordState: "empty"` and contains `contractId`, `operation`, `versions`, `evidenceBaseline` and `workPlan` (an object whose `steps` member is the ordered array of optional capture steps, each with `order`, `operation`, optional `view` and `purpose`). It has no `revision`, `coverage`, `outstanding` or `sourceDrift` and creates nothing. The empty response is the same for every `view`; no cursor applies.

### Output

`recordState` is `empty` or `available`.

A `summary` response for an available record contains:

| Member | Meaning |
| --- | --- |
| `revision` | Positive integer of the pinned snapshot. |
| `formatVersion` | Stored document format version. |
| `appliedRules` | `{version, digest}` recorded at the last reconciliation. |
| `recordedGuidance` | Stored body guidance object, or explicit `null` when no guidance package was applied. |
| `evidenceBaseline` | Authorized archive material baseline: `digest` and `pages`. |
| `coverage` | The four slices `pages`, `questions`, `answerAreas` and `evaluation` with `basis: "declared_inventory"`, each with `total`, `covered` and `gaps`. Totals equal the current declared containers; predecessor containers in history are never counted. |
| `outstanding` | Array of pending evidence, unresolved alignment and coverage-gap descriptors, each with `kind`, scoped `pointer`, optional `containerRef`, `code` and `count`. |
| `sourceDrift` | `state: "none"` or `"drift_detected"` with `changes[]`: `pageId`, `kind` (`source_version_changed`, `source_digest_changed`, `source_missing`), `recorded` and `current`. |
| `workPlan` | Object whose `steps` member is the ordered array of optional capture steps, each with `order`, `operation`, optional `view` and `purpose`. A plan is guidance only and never executes or grants anything. |

A `pages` or `questions` response has `recordState: "available"`, `view`, `revision`, `slice` and optional `nextCursor`. A question slice returns up to 20 question containers; a page slice returns up to 50 archive page descriptors. The service splits only at container boundaries, never truncates a container and never drops facts; `nextCursor` is omitted at the end.

### Revision-pinned reads

A request may name a `revision` or omit it for the current revision. Every subsequent page of that read supplies the same `revision` and the returned cursor; the cursor is opaque and bound to the caller, grant, operation, learner, exam, subject, view, revision and canonical query. Every page of an in-flight read stays on the pinned revision even when a newer revision exists. Revisions are immutable snapshots; reading one never rewrites it. An unknown revision for an authorized exam returns `revision_not_found`. A malformed, foreign or revision-mismatched cursor returns `invalid_cursor` without data. A missing record is distinguishable from an inaccessible one only within the caller's own authorization: an authorized caller with no record receives the empty state; a caller without access receives `record_unavailable`.

### Evidence baseline, drift and evidence markers

`evidenceBaseline` lists the authorized archive pages the caller may cite: `pageId`, `order`, `sourceVersion`, `digest`, optional `role` and `availability`. `digest` is the lowercase SHA-256 of the compact UTF-8 JSON array of these pages in archive order with members `pageId`, `order`, `sourceVersion` and `digest` in that order. A validate or save payload's `baselineDigest` carries this value. Only these pages and source versions are allowed material; a new evidence descriptor that cites another page, version or digest produces `stale_evidence` or `invalid_evidence`.

Read responses explicitly mark evidence limits:

- Every evidence descriptor in a slice carries read-projection members `approximate` (boolean) and `availability` (`available` or `unavailable`), with optional `availabilityReason` (`source_missing`, `source_retired`, `inaccessible`). These projection members are never part of the stored body and are never accepted in a delta.
- `approximate: true` is set only for a `coarse_region` locator; a `page` or `verified_crop` locator has `approximate: false`. A coarse locator is never presented as a verified crop and never carries extraction-region identity.
- Unavailable evidence remains attributable with its provenance, but its source content is not served and `availability: "unavailable"` explains why. The service never fabricates or substitutes evidence.

### Identity, lineage, alignment and links in slices

Question, subpart, response-position, shared-mark and score-group containers are returned in their stored formatVersion 1 shape for the authorized scope. The read exposes `stableId`, `lineage`, `unresolvedAlignment`, `externalLinks`, permitted activity context, fact provenance and confirmation scope, and excludes unrelated review workflows and unauthorized source content. Omission semantics are per member:

- Omitting `stableId`, `lineage` or `unresolvedAlignment` leaves that identity, lineage or alignment unknown and is never inferred.
- Omitting `externalLinks` means no link is recorded, not that links are unknown; no reader infers an omitted member.
- `externalLinks` entries with `status: "verified"` are authoritative links; any other status is not an association and is never interpreted as one.
- A predecessor container lives only in a prior revision through `lineage.predecessors`. A retired `stableId` is never reissued, and coverage totals count current containers only.

### Rules and guidance discovery

`versions.ruleCatalog.current` identifies the current rule catalog for a new capture or reconciliation; `appliedRules` identifies what the pinned snapshot recorded. `versions.guidanceBundle` and `recordedGuidance` identify the offered and stored guidance. This discovery requires no prior chat state and no native skill support. Shared guidance and rules text never grant access and never replace the stored facts.

## Operation: `emenda_validate_exam_record`

**Effect `read`; permission `emenda_validate_exam_record`.** Preflight is side-effect-free and runs exactly the checks commit runs. It is separate from report validation: `emenda_validate_exam_analysis` and its Markdown report checks keep their existing contract and permission, and neither operation invokes the other.

### Grants

Preflight requires **both** the validate grant `emenda_validate_exam_record` and effective private read access through `emenda_get_exam_record` for the same learner, exam and subject. Neither grant implies the other. A caller that holds only one prerequisite receives the safe `record_unavailable` denial before any diff, stored position, pending status or existence indicator is returned.

### Input

The closed payload has required `expectedRevision` (integer at least 0; 0 means an empty baseline), `formatVersion` (document format authored; currently 1), `baselineDigest` (from `evidenceBaseline.digest`) and `delta`, plus optional `compatibility`. The delta shape is defined under `emenda_save_exam_record` and is identical for preflight and commit.

### Delta input

`delta` is a closed object with optional `recordContext`, `evidence` and `questions`. It never includes `coverage`, `source.times`, `guidance`, `extensions`, `unresolvedAlignment`, `externalLinks`, `recordedBy`, `recordedAt` or `status`.

- A client-submitted fact is a fact input: `{value, origin, evidence, note?, supersedes?}`. The service supplies `recordedBy` (opaque actor reference from the trusted context), `recordedAt` and `status`; a client never supplies them. Permitted origins are `transcription`, `derivation`, `review` and `correction` (which requires `supersedes`); `human_confirmation` and `original_evidence` are rejected as self-asserted. `supersedes` is `{path, evidence, previousValue?, note?}` where `path` is an RFC 6901 JSON Pointer to the exact superseded field in the preceding stored snapshot.
- `evidence` lists new evidence descriptors (`id`, `pageId`, `sourceVersion`, `sourceDigest`, `locator`, optional `note`). They must match the evidence baseline; a `coarse_region` locator carrying `regionId`, `cropDigest` or another extra member is rejected. Inline binary, data URLs and remote URLs are forbidden; response images carry only service-issued opaque references and digests.
- `questions` lists question, subpart, response-position, shared-mark and score-group inputs in the formatVersion 1 container shape. A new container uses temporary local references (`ref`, `id`) and carries no `stableId`. An existing container is addressed only by a read-base `ref`/`id`, by its `stableId`, or by a reference from an earlier receipt for the same base. A client-supplied `stableId` must name an existing container of the base revision of the same learner activity; unknown, invented, foreign, retired or duplicate identifiers are rejected. `lineage.predecessors` may be proposed only for a verified split or merge and is recorded as service-authored lineage only after authority, fresh verified evidence and predecessor identity in an earlier revision are checked; it is rejected on any other change. A new container never inherits prior marks, scores, scoring membership, shared-mark membership or verified judgments.
- Scoped additions and explicit corrections are accepted; whole-document replacement is rejected with `whole_document_replacement`. A correction changes only the field named by its `supersedes.path` and preserves omitted facts, original marks, other positions, unaffected confirmations and stored unknown extension content.
- Unresolved alignment has a blocking effect. While `unresolvedAlignment` is present on a container, its affected scope (the container and, for a question or subpart, its descendant positions; for a shared mark or score group, its membership) must not add, change or remove scoring membership, change marks or scores, promote a judgment to `verified`, or split or merge; the service surfaces the marker and returns `unresolved_alignment_blocks_scope` for such a change. New readings, evidence, observations and notes may still be added as unverified until new archived evidence leaving a single candidate or an authorized correction naming the exact scope resolves it.

### Output

A preflight response has `expectedRevision`, `baselineDigest`, `outcome` and `findings`, and when `outcome` is not `rejected` also `references`, `normalizedChanges`, `inferredGroups`, `coverage` and `pendingItems`.

| Member | Meaning |
| --- | --- |
| `outcome` | `accepted` (no warning or error findings), `accepted_with_gaps` (no error findings, at least one warning or acceptable coverage gap) or `rejected` (at least one error finding). |
| `references` | Per submitted local reference: `ref`, `kind`, `predictedOutcome` (`matched`, `new`, `unresolved` or `rejected`), optional `stableId` for an existing match and optional `reasonCode`. |
| `normalizedChanges` | `recordContextFields`, `evidenceIds` and normalized `questions` in delta input shape with existing containers rewritten to base references and stable identifiers. Omitted when `outcome` is `rejected`. |
| `inferredGroups` | Deterministic grouping suggestions such as `shared_mark` or `score_group` with `ownerRef`, `members` and optional `basis`; never persisted by preflight. |
| `coverage` | The four coverage slices for the would-be snapshot with totals equal to declared containers. |
| `pendingItems` | Outstanding evidence, alignment or review items that remain after the delta, each with `kind`, `pointer` and optional `containerRef`, `count`. |
| `findings` | Diagnostics from the catalogue below; may include warnings and info findings even when accepted. |

Oversized preflight returns `bounded_scope_required` or `request_too_large` with repair guidance for bounded question slices and never creates a staging session. Repeated previews create no record, revision, upload session, write receipt, job, candidate or score change. For identical evidence and proposed changes, preflight and commit validation return the same findings and decisions; changed evidence is rechecked at commit.

## Operation: `emenda_save_exam_record`

**Effect `write`; permission `emenda_save_exam_record`.** Save applies scoped additions and explicit corrections, revalidates every write and assembles the authoritative snapshot inside Emenda. It accepts the same `delta` shape as preflight. A save grant works without a read grant or validate grant; preflight is optional and skipping it never bypasses rules. Save never changes official scores, annotations, candidate decisions, report visibility or attempt counts.

### Direct save input

The closed payload for a direct save has required `expectedRevision` (integer at least 0; 0 means an empty baseline), `formatVersion`, `requestKey` (canonical UUID), `baselineDigest` and `delta`, plus optional `compatibility`. The request key is the stable idempotency key of the logical write. The gateway's delegated payload digest binds the exact payload string. Reusing a request key with identical content returns the original receipt and status; reusing it with changed content fails with `request_conflict` without changing anything. A stale `expectedRevision` fails with `revision_conflict` and the current revision in `details`; a stale `baselineDigest` or evidence source yields `stale_evidence` findings and commits nothing. A save response has `outcome: "committed"` or `"rejected"`; `receipt` is present only when committed, and `findings` carries the diagnostics and is empty on a clean commit. A rejected batch is atomic and retains previously saved ranges; no receipt or revision is created.

### Staged save input

A save whose serialized delta exceeds the direct payload limit uses bounded chunks. `begin`, every `part`, `commit` and receipt lookup are dispatches of one logical write: they share its envelope `requestId` and its payload `requestKey`, while each dispatch carries its own fresh `invocation` identity. The staged body is the UTF-8 JSON encoding of the complete `delta` object once, whose bytes are split across parts with no re-encoding. Limits: whole body at most 4 MiB (4,194,304 bytes), each part at most 24,576 raw bytes, at most eight active sessions per paper, session expiry 30 minutes, and a sweep every five minutes removes expired sessions. A part is encoded with unpadded Base64URL (standard Base64 is accepted), and every digest is a 64-character lower-case SHA-256 of the raw bytes.

| Stage payload | Members | Result |
| --- | --- | --- |
| `begin` | `stage: "begin"`, `expectedRevision`, `formatVersion`, `requestKey`, `baselineDigest`, `length`, `sha256` (whole-body digest), optional `compatibility` | Allocates a session bound to operation, learner, exam, actor, expected revision, size, expiry and whole-body digest. Returns `stage: "session"`, `requestKey`, `expiresAt`, `maxBodyBytes` and `maxPartBytes`. |
| `part` | `stage: "part"`, `requestKey`, `part` (zero-based integer), `data`, `sha256` (part digest) | Accepts any order; identical parts replay safely. Returns `stage: "part"`, `requestKey`, `part`, `received: true`. Conflicting content for one index fails with `part_conflict`. |
| `commit` | `stage: "commit"`, `requestKey`, `sha256` (whole-body digest) | Rechecks permission, rule compatibility, expected revision, baseline, length, complete digest and scope; the mutation and receipt commit atomically. Returns the same outcome and receipt as a direct save. |
| `receipt` | `stage: "receipt"`, `requestKey`, and `sha256` equal to the whole-body digest for a staged save (optional for a direct save; when present it must equal the recorded request digest) | Returns `stage: "receipt"`, `state: "committed"` and the original receipt, or `state: "pending"` while the complete body is not committed. Unknown keys return `receipt_not_found`. |

`parts_missing`, `digest_mismatch`, `session_expired` and `session_limit_reached` are safe protocol errors with repair advice. An expired session never becomes a record. A partial chunk never becomes a record; only `commit` after the complete length and digest validate does. Reusing a request key after commit with changed content fails with `request_conflict`. A save that is denied or revoked at any step, including between staging and commit, returns `record_unavailable` and cannot commit; staged data is discarded.

### Receipt and idempotent lookup

| Receipt member | Meaning |
| --- | --- |
| `requestKey` | The stable request key of the logical write. |
| `operation` | `emenda_save_exam_record`. |
| `revision` | Actual revision produced by the commit. |
| `formatVersion` | Format of the stored snapshot. |
| `digest` | Lower-case SHA-256 of the authoritative stored snapshot body at `revision`. |
| `requestDigest` | Digest bound to the logical write: the whole-body digest for a staged save, or the delegated payload digest for a direct save. |
| `changed` | `true` when this commit produced a new revision; `false` when nothing effective changed. |
| `outcomes` | Per submitted local reference: `ref`, `kind`, one outcome of `matched`, `created`, `unresolved` or `rejected`, optional `stableId` where one exists, and optional `reasonCode`. A reference is never issued twice or reissued after retirement. |
| `savedScope` | `recordContextFields`, `evidenceIds` and `questionRefs` included in the submitted change. |
| `reconciliation` | Score reconciliation for the submitted scope: `status` and `summary[]` (for example `ref`, `stableId`, `earned`, `maximum`, `basis`). |
| `remainingGaps` | Gaps that remain inside the submitted scope; full coverage and gaps require `emenda_get_exam_record`. |
| `completedAt` | Service-supplied ISO 8601 completion time. |

The receipt never echoes the paper, response text, learner identity, credentials or private paths. A receipt is scoped to the actor, grant, learner, exam, subject, operation, request key and content digest that created it; lookup by another actor, grant or scope returns the same outcome as an unknown key and reveals nothing. A different authorized actor resumes by reading the saved revision under its own grant and retrying only missing work under a new request key; it never looks up another actor's receipt. After a lost reply, reconcile with receipt lookup or an identical retry of the same `requestId`, request key and exact payload string, each with its own fresh `invocation`; never switch keys or `requestId` to work around an ambiguous result.

## Candidate record reference

The existing `emenda_submit_exam_mistakes` operation keeps its contract, permission `emenda_submit_exam_mistakes` and effect `write`. Its payload gains one optional, additive member `recordReference`: a closed object `{stableId, revision}` naming an existing response-position container in the authorized record revision. A legacy payload without `recordReference` keeps its existing response and requires only the candidate submission grant.

**Compound grant.** A candidate submission that carries an optional record position reference requires **both** the candidate submission grant `emenda_submit_exam_mistakes` and the record write grant `emenda_save_exam_record` for the same learner, exam and subject, and grants no private read. Either grant alone receives the safe `record_unavailable` denial. The gateway rechecks both current grants, the learner link and the authorized exam immediately before delegation. The provider verifies the operation and scope itself: it validates the reference against the authorized exam and record revision on its own, never trusts caller claims and never infers a grant from another grant.

**No private state to a caller without read access.** A caller holding the candidate and record write grants but no read grant can submit the candidate and receives only the existing candidate outcome plus an additive `recordAssociation` object: `{state: "linked" | "pending" | "rejected", code?}`. A unique validated match links a verified candidate once (`linked`). Without a unique match the association stays pending (`pending`) and the response does not confirm whether the position exists. A foreign, retired, cross-exam or malformed reference is rejected with `code: "record_reference_rejected"`, identically for each cause. The response never contains record content, coverage, gaps, pending record status, private associations or any other container identity. A candidate-only caller using the legacy payload learns nothing about private records and cannot probe summaries, pending records, associations or receipt details.

## Permission truth table and enforcement

| Capability | Operation | Required grants for the same learner, exam and subject | Effect | Reveals or changes |
| --- | --- | --- | --- | --- |
| Legacy analysis context | `emenda_get_exam_analysis_context` | Existing `emenda_get_exam_analysis_context` only; no record grant | `read` | Existing response byte-for-byte. Never reveals private record existence, counts, revision, answer-area coverage, pending status or fragments, and never delegates a private read. |
| Private read, rules discovery and evidence baseline | `emenda_get_exam_record` | `emenda_get_exam_record` only | `read` | Authorized scope record summary, coverage, gaps, revision-pinned slices, stable identity, lineage, unresolved alignment, verified links, rules and guidance descriptors, evidence baseline. No write. |
| Preflight | `emenda_validate_exam_record` | BOTH `emenda_validate_exam_record` and `emenda_get_exam_record` | `read` | Would-be validation result only; side-effect-free. |
| Direct save | `emenda_save_exam_record` | `emenda_save_exam_record` only | `write` | Scoped additions and explicit corrections plus the caller's own receipt. No general read. |
| Staging (begin, part, commit) | `emenda_save_exam_record` | `emenda_save_exam_record` for the session scope | `write` | Writes only after a complete validated commit; each dispatch rechecks current authorization; a partial chunk never becomes a record. |
| Receipt lookup | `emenda_save_exam_record` | `emenda_save_exam_record` and ownership by the same actor, grant and scope | `read` of own receipt | The caller's own authorized receipt only; another actor or scope sees `receipt_not_found`, revocation sees `record_unavailable`, and neither reveals details. |
| Candidate linking without a record reference | `emenda_submit_exam_mistakes` | `emenda_submit_exam_mistakes` only | `write` | Existing candidate behavior; no record state. |
| Candidate linking with a record position reference | `emenda_submit_exam_mistakes` | BOTH `emenda_submit_exam_mistakes` and `emenda_save_exam_record` | `write` | Candidate outcome plus `recordAssociation` only; grants no private read and exposes no referenced private state. |
| Record preflight separation | `emenda_validate_exam_record` vs `emenda_validate_exam_analysis` | Independent permissions and contracts | `read` | Report validation stays separate and unchanged; record preflight never validates a Markdown report. |

**Single-prerequisite denial.** A caller that holds only one prerequisite of a compound permission receives the safe `record_unavailable` denial. Preflight with only the validate grant or only the read grant is denied. A candidate submission with a record reference and only the candidate grant or only the record write grant is denied. No denial returns a diff, identifies a stored position or reveals whether a record exists.

**Grant isolation.** Capabilities are independent grants and never imply one another, except the two compound rules above. Existing grants acquire no new operations. New record permissions grant no authority to change scores, review mistakes or publish reports. Read, preflight and save grants are selected separately on the device grant. Revocation at any step denies the next dispatch. Removing the learner link blocks the next call; an MCP grant is never a substitute for current portal authorization.

**Recheck and independent verification.** The gateway rechecks compound permissions against the current grant, learner link and authorized exam immediately before delegation. The provider verifies the operation and scope itself and never trusts caller claims or infers unrelated grants. Access lookup failure denies the call. A gateway denial uses the same safe denial shape as the provider; the provider denial applies when a request reaches it without valid delegated scope.

**Write or reference without read access.** A caller holding only the write grant can save changes addressed by stable identifiers it already holds (from its own receipt or another authorized source); the service validates every reference server-side and reports only the submitted outcomes. It cannot read stored content, summaries, coverage or gaps outside its submitted scope. A candidate reference caller needs candidate plus write grants, receives only candidate outcome and `recordAssociation`, and never receives the referenced private state.

**Non-disclosure.** Nothing in a response echoes the paper, learner text, credentials or private paths. Denial and revocation outcomes are indistinguishable from a missing record for a caller without access. Logs record correlation, grant reference, operation, provider, contract version, outcome and duration; payloads, images, answers and credentials stay out of telemetry.

## Diagnostics and finding catalogue

A diagnostic is one JSON object:

```json
{
  "code": "stale_evidence",
  "severity": "error",
  "ruleId": "example.exam-record.stale_evidence",
  "ruleVersion": "2026-12-01",
  "pointer": "/delta/evidence/0/sourceDigest",
  "location": { "pageId": "<uuid>", "evidenceId": "ev-1", "container": "sid-q1-r1" },
  "repair": "Reload emenda_get_exam_record and resubmit evidence that matches the current evidence baseline.",
  "details": {}
}
```

`severity` is `error` (rejects or blocks), `warning` (acceptable gap or unresolved detail) or `info` (optional detail or retained unknown). `pointer` is an RFC 6901 JSON Pointer to the scoped fact or field, or `/` for the request. `location` is optional field and location detail (page, evidence, container). `repair` is the safe recovery action. `details` is optional structured data such as `currentRevision`. Every diagnostic is versioned: `ruleId` and `ruleVersion` are the rule identifier and version from the applied rule catalog for rule findings, or `ruoyu.exam-record/<code>` with version `1` for wire, authorization and transport checks. Fixtures use synthetic `example.exam-record.<code>` rule identifiers because Emenda E05 has not yet published its rule registry. Clients match on `code`, `severity`, `ruleId` and `ruleVersion` without parsing human text.

| Code | Severity | Scope | Trigger and repair |
| --- | --- | --- | --- |
| `record_unavailable` | error | wire | Safe denial for absent or revoked grant, missing learner link, out-of-scope exam or subject, or a missing record for a caller without access. Repair: none; retry only after authorization is restored. |
| `untrusted_field` | error | wire | Banned identity key, service-owned field, inline binary or unknown member in a delta or payload. Repair: remove the field; trusted context supplies identity and provenance. |
| `invalid_request` | error | wire | Malformed payload, duplicate property, missing required member, unknown member or invalid argument combination. Repair: send the closed shape. |
| `invalid_cursor` | error | wire | Cursor is malformed, foreign (issued for another caller, grant, operation, learner, exam, subject, view or query) or issued for a different revision than the request pins. Repair: restart the read with the pinned revision and the cursor returned for that read, or without a cursor. |
| `request_too_large` | error | wire | Payload over 48,000 characters, serialized arguments over 60,000 bytes or HTTP message over 64 KiB. Repair: split into bounded question or page slices; use staged save for a large delta. |
| `bounded_scope_required` | error | wire | Oversized preflight. Repair: submit bounded question slices; preview never stages or writes. |
| `incompatible_contract` | error | wire | Unsupported operation or contract version, including mixed gateway/provider versions. Repair: update the client or descriptor; capability fails closed without exposing record state. |
| `incompatible_format` | error | wire | Document format version is not supported by the client declaration or service. Repair: submit or read a supported format; never downgrade a stored snapshot in place. |
| `incompatible_rules` | error | wire | Rule catalog version is not in the client declaration or service support. Repair: refresh `versions` and retry with a supported catalog. |
| `incompatible_guidance` | error | wire | Guidance bundle pin does not match the offered bundle. Repair: refresh `versions` or retry with a matching pin. |
| `revision_conflict` | error | wire | `expectedRevision` differs from the current revision; `details.currentRevision` is supplied to the write-authorized caller. Repair: read the current revision, reapply scoped changes under a new request key. |
| `revision_not_found` | error | wire | Requested revision does not exist for the authorized exam. Repair: read the current revision or an existing retained revision. |
| `request_conflict` | error | wire | Request key reused with changed content or mismatched whole digest. Repair: reuse the original content and key or inspect current state and submit a new request key. |
| `part_conflict` | error | wire | Conflicting content for one staged part index. Repair: resend the original part. |
| `parts_missing` | error | wire | Commit attempted without all parts. Repair: send the absent parts. |
| `digest_mismatch` | error | wire | A part or whole-body digest does not match the received bytes. Repair: resend the original bytes and digests. |
| `session_expired` | error | wire | Staging session expired or was swept. Repair: verify current state and restart with a new request key. |
| `session_limit_reached` | error | wire | Eight active staging sessions per paper are in use. Repair: finish or expire an existing session. |
| `receipt_not_found` | error | wire | Unknown request key, another actor's key or scope mismatch. Repair: use your own request key or read the current revision. |
| `stale_evidence` | error | rule | Evidence source version or digest does not match the current baseline, or `baselineDigest` is stale. Repair: reload the record evidence baseline and resubmit current evidence. |
| `stale_annotation` | error | rule | Referenced annotation or extraction region was replaced or is stale. Repair: re-read the authorized page and annotation source and resubmit current evidence. |
| `invalid_evidence` | error | rule | Malformed evidence descriptor, unauthorized page or a coarse locator carrying extraction-region identity. Repair: cite an authorized baseline page with a valid locator. |
| `duplicate_group` | error | rule | Duplicate scoring groups or shared scoring membership double-count a response position. Repair: merge duplicate groups or remove the repeated member; a shared mark is counted once. |
| `duplicate_member` | error | rule | The same member appears twice in one score group or shared mark. Repair: list each member once. |
| `incomplete_coverage` | warning | rule | Declared inventory has uncovered containers or gaps. Repair: continue an incremental capture; leave gaps visible and never drop facts for a limit. |
| `unknown_help` | info | rule | Activity context omits help or attempt count and remains unknown; it never defaults to none or 1. Repair: leave unknown or cite authoritative evidence. |
| `uncertain_mark` | warning | rule | A mark or score rests on an uncertain reading or lacks verified evidence. Repair: add a verified crop or authoritative record; keep it unverified otherwise. |
| `false_confirmation` | error | rule | Self-asserted human confirmation, verified status, or authority not held by the actor. Repair: use the trusted human path; an agent cannot promote its own reading. |
| `false_certainty` | error | rule | A blank or uncertain reading is promoted to verified without evidence or authority. Repair: record it as an unverified reading or observation. |
| `whole_document_replacement` | error | rule | Save attempts to replace the whole document instead of scoped additions and explicit corrections. Repair: submit only changed fields with `supersedes` paths. |
| `invalid_correction` | error | rule | Correction lacks a valid `supersedes` path, justifying evidence or authority, or the path names a field outside the submitted scope. Repair: name the exact field in the preceding snapshot with evidence. |
| `unknown_stable_id` | error | rule | A supplied `stableId` does not name an existing container of the base revision. Repair: read the base revision and omit `stableId` for new containers. |
| `retired_stable_id` | error | rule | A `stableId` was retired by a split or merge and is never reissued. Repair: use the current replacement container. |
| `duplicate_stable_id` | error | rule | The same `stableId` appears twice in a snapshot. Repair: keep distinct existing identities only. |
| `foreign_reference` | error | rule | Reference belongs to another record, learner, paper or activity. Repair: use references from this base revision only. |
| `expired_reference` | error | rule | Reference was issued against another base or earlier submission and is no longer present. Repair: re-read the current revision. |
| `stale_lineage` | error | rule | Split or merge lacks verified boundary evidence or authority, names a predecessor not preserved in an earlier revision, or inherits marks or verified judgments. Repair: read the prior revision and submit verified boundaries with fresh evidence. |
| `unresolved_alignment_blocks_scope` | error | rule | A change touches scoring membership, mark, score, verified promotion, split or merge on a scope carrying `unresolvedAlignment`. Repair: resolve with new archived evidence leaving one candidate or an authorized correction naming the exact scope; unverified readings and notes remain allowed. |
| `coverage_total_mismatch` | error | rule | Coverage totals do not equal declared current containers or count a predecessor. Repair: recompute totals from current containers only. |

**Safe responses.** `stale_evidence`, `duplicate_group`, `untrusted_field` and `incomplete_coverage` are always returned with their stable code, severity, field and location pointer and repair advice; stale evidence, duplicate groups and untrusted fields are errors that reject or deny without partial application, while incomplete coverage is an acceptable warning for a scoped capture. Report validation (`emenda_validate_exam_analysis`) remains separate: its codes, findings and responses are not part of this catalogue and this catalogue never changes report validation.

## Workflow compatibility and optional guidance

- **Record-free full review.** The existing exam analysis workflow (grading, annotation, mistake review, report preparation and publication) runs unchanged with no record grant and no record present. A record-free full review leaves no private record; a later authorized actor reads the empty state and may start a capture from the authorized baseline. No skill, tool, report or workflow requires a record.
- **Full paper with no mistakes.** A complete capture where no response is mistaken is valid with zero candidate links and zero mistakes; omitted `externalLinks` means no link is recorded.
- **Retry by a different authorized actor.** A second authorized actor with its own grant resumes by reading the saved revision under its own grant, uses stable identifiers and current local references, and retries only missing work under a new request key. Receipts are scoped to the original actor; duplicate submission is idempotent and creates no new learner activity or revision when nothing effective changes.
- **Clients.** A tool-only client uses ordinary tools and receives the same results as a native Skills or local-package client. Optional skill operations are never required by old clients; a missing record capability removes only the record tools. Shared guidance is text-only and never grants permission. The workflow is independent of AI Tutor and any particular model.

## Fixtures

The paired fixtures are [consumer-v1.json](exam-record/fixtures/consumer-v1.json) and [provider-v1.json](exam-record/fixtures/provider-v1.json), indexed by [the fixture guide](exam-record/fixtures/README.md). Both carry the same contract identifier `ruoyu.study/exam-record/v1`; paired cases share a `caseId` and identical public arguments. Consumer fixtures describe public calls, required grants and gateway decisions; provider fixtures contain the reviewed descriptor entries, private delegation and provider result. Cases cover positive and negative flows, including a tool-only client, an exam with no extraction version, an exam with no mistakes, an older client, stale evidence, duplicate groups, untrusted fields, incomplete coverage, compound-grant denials, candidate reference linking, staged chunks and receipt lookup, unsupported format and unresolved-alignment blocking. All data is synthetic. Fixtures are review artifacts, not gateway code or contract snapshots under `src/user_portal/backend/WebApi/Mcp/Contracts/`.

## Traceability to acceptance criteria

| Criterion (R01) | Satisfied by | Fixtures |
| --- | --- | --- |
| 1. Document tool inputs, outputs, effects, grants and size limits; specify empty state, revision-pinned reads, evidence baseline, rules discovery, incremental capture, expected revision, correction scope, request key, digest and receipt lookup. | Shared envelope; `emenda_get_exam_record`; `emenda_validate_exam_record`; `emenda_save_exam_record`. | `tool-only-read-empty`, `no-extraction-version-save`, `read-question-slice-pinned`, `save-staged-chunks-and-receipt`. |
| 2. Define independent read, preflight and write capabilities and how they compose; preserve legacy grants; exclude student, actor and subject assertions from nested payloads; specify denial and revocation outcomes without leaking private answers. | Shared envelope; Permission truth table and enforcement; Safe denial; `record_unavailable`. | `preflight-compound-missing-read`, `preflight-compound-missing-validate`, `older-client-legacy-context`, `save-untrusted-field`, `candidate-reference-missing-write`. |
| 3. Agree on error codes, severity, field and location pointers, recovery advice and safe responses for stale evidence, duplicate groups, untrusted fields and incomplete coverage; keep report validation separate. | Diagnostics and finding catalogue; Safe responses; Operation sections. | `preflight-stale-evidence`, `preflight-duplicate-groups`, `save-untrusted-field`, `preflight-incomplete-coverage`. |
| 4. Review positive and negative consumer/provider fixtures with matching contract IDs; include a tool-only client, no extraction version, no mistakes and an older client; record compatibility and version negotiation for existing descriptors before implementation. | Fixtures; Versions and negotiation; Existing descriptors before implementation; Fixture guide. | `tool-only-read-empty`, `no-extraction-version-save`, `no-mistakes-validate`, `older-client-legacy-context`, all negative cases. |
| 5. Supply a permission truth table for legacy context, read, validate, save, candidate linking, staging and receipt lookup; preflight requires both validation and private read access; a context grant alone reveals no private existence, counts, revision or pending status; document safe denial when only one prerequisite is present. | Permission truth table and enforcement; Safe denial; `emenda_get_exam_analysis_context` rules in shared envelope and truth table. | `older-client-legacy-context`, `preflight-compound-missing-read`, `preflight-compound-missing-validate`. |
| 6. Define how a write or candidate reference is authorized without exposing the referenced private state to a caller lacking read access; recheck compound permissions at the gateway before delegation; provider verifies operation and scope without trusting caller claims or inferring unrelated grants. | Permission truth table and enforcement; Candidate record reference; Write or reference without read access; Recheck and independent verification. | `candidate-reference-with-write`, `candidate-reference-missing-write`, `save-receipt-other-actor`. |
| 7. Version rule identifiers, findings, evidence pointers and capability negotiation; describe optional skill operations for old clients, rollout order, and safe failure for unsupported document, rule and bundle combinations; cover record-free full review and retry by a different authorized actor. | Versions and negotiation; Rollout order and safe-failure matrix; Diagnostics and finding catalogue; Workflow compatibility and optional guidance. | `unsupported-document-format`, `older-client-legacy-context`, `save-receipt-other-actor`. |
