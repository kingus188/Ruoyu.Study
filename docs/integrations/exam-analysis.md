# Ruoyu MCP gateway and exam analysis in both portals

**Target design** under [ADR-0052](../adr/0052-mcp-provider-gateway.md). [Delivery phases and acceptance gates](../../.agent/plans/exam-analysis.md) cover both repositories. This document defines platform responsibilities and user-visible behavior. The [Emenda design](https://github.com/philfanzhou/Emenda/blob/main/docs/design/ExamAnalysis.md) defines the paper workflow, Markdown format and rendering rules. The [Emenda provider contract](https://github.com/philfanzhou/Emenda/blob/main/docs/Integration/ExamAnalysisProvider.md) defines its proposed operations and permissions.

## Current baseline

The [User Portal MCP endpoint](../../src/user_portal/docs/Integration/Mcp.md) registers four read-only Emenda tools and filters grants. Emenda accepts signed private calls in gateway mode. Both portals already use [ExamBrowser](../../src/ruoyu.common/frontend/shared/components/data/ExamBrowser.vue), [ExamGallery](../../src/ruoyu.common/frontend/shared/components/data/ExamGallery.vue) and the [browser PDF exporter](../../src/ruoyu.common/frontend/shared/utils/examPdf.ts). The [exam archive](../../src/user_portal/docs/modules/ExamArchive.md) has scores, page annotations and links to mistakes. A closed extraction summary contains counts. A long comment on a page is still a page annotation.

The provider catalog, remote skills, agent write operations, published paper reports and complete report PDF below are planned. The [teacher contract](../../src/ruoyu.common/docs/bff-shared/MistakeReviewBff.md#teacher-exam-archive) currently omits extraction jobs and their results. The learner list supports an exam filter, while the teacher mistake list currently selects a subject. A full report requires an authorized per-exam read on both sides.

## Ownership and call paths

| Owner | Responsibility | Boundary |
| --- | --- | --- |
| Ruoyu.Study / User Portal MCP gateway | One public Streamable HTTP server, pairing, provider registry, scoped catalogs, delegated calls, compatibility and audit | No grading logic, student reports or domain skill copies in the gateway |
| Ruoyu.Study / portal BFFs | Authorize the selected learner and paper on each read, write and file request. Proxy restricted service responses | Browser sessions and MCP grants remain independent |
| Ruoyu.Study / shared portal UI | Navigation, teacher editing, learner reading, progress, error recovery, standard export and full PDF download | No AI calls or report generation at download time |
| Emenda | Exam archive, scoring, annotated pages, intake and review, subject guidance, paper reports, revision checks and complete PDF | Enforces domain rules for every caller, including portal HTTP calls |
| Studia | Student relationships and learning reports that can compare multiple sources | No automatic copy of a paper report into 学情分析 |
| Exercita and Quaestura | Assignments and practice in Exercita, catalog and question selection in Quaestura | A future composite skill can request both, with distinct permissions |
| Lexarbor, Doctheca and StructaDoc | Vocabulary, teaching materials and document layout respectively | Future provider candidates where useful. Existing internal dependencies need no public MCP exposure |
| SignaCore and Teaching Staff | Account identity and current staff/subject assignments through existing integrations | A tool name or skill cannot establish membership |

An external agent connects only to Ruoyu. The gateway calls Emenda's private `/api/mcp` in gateway mode. A browser instead calls its portal BFF, which invokes private Emenda application operations. Both paths use the same domain checks and report renderer. Neither portal forwards browser or device credentials to a provider. No new public listener is needed.

## Provider admission and routing

1. An operator registers a unique provider key, trusted private destination, credential reference, permitted protocols, deadlines, size limits and approved operation-to-permission mappings. Use one credential per provider. Reject user-supplied destinations and redirects outside the registered service.
2. Negotiate capabilities with each provider independently. Collect paged tool, skill and resource catalogs. Validate names, schemas, required permissions, effects, versions and resource ownership before atomically replacing that provider's catalog. Use standard MCP discovery plus a versioned internal policy descriptor for permission and effect metadata. Treat tool annotations as hints only.
3. Namespace new public tools as `<provider>_<operation>` and skill names as `<provider>-<skill>`. Reject collisions, unsupported versions and ambiguous aliases. Reserve platform names for gateway utilities and cross-domain skills. Retain `mistake_summary`, `list_mistakes`, `get_mistake` and `get_mistake_image` as the four existing read routes. An alias must enforce the same operation grant as its destination. Do not broaden old grants.
4. Compute visibility from provider availability, approved policy, user grant, current account link, role and applicable subject scope. Apply the same checks to direct calls, resource URIs and unlisted skill lookups. Scope pagination cursors to the caller, grant and catalog revision. Never cache a learner response in a shared catalog.
5. Route through a validated lookup from public name to provider and operation. Validate the request against its admitted schema. Derive the learner from the grant and resolve the paper's subject from trusted records. Pass an authenticated actor, purpose, exact operation, learner and applicable scope in short-lived provider-bound delegation. The existing `mcp-read` assertion cannot authorize mutations. Require independent provider checks at execution, including resource ownership.
6. Audit correlation ID, provider and operation, actor reference, authorization outcome, skill or contract version, duration and result code. Keep credentials, images, report text and student answers out of logs. Invalidate routing on revocation or policy removal. On access lookup failure deny the call.

Discovery is separate from approval. An implementation-compatible addition can be enabled through provider release and reviewed policy configuration without a hand-written BFF proxy per tool. A new operation, changed effect, wider scope or incompatible schema stays unavailable until explicitly admitted. New writes require separate grants. Only an actor entitled to delegate a capability may grant it. Existing read-only pairing does not enable teacher edits.

Refresh on catalog change or bounded expiry. Retain only validated public metadata within its lifetime. An unhealthy provider returns a scoped unavailable result. Other providers continue serving their catalogs. Never route an unavailable tool to a similarly named provider. A timed-out mutation requires receipt lookup or an identical idempotent retry.

## Skills over MCP and compatibility

Follow the [official Skills extension](https://modelcontextprotocol.io/extensions/skills/overview), [published extension specification](https://github.com/modelcontextprotocol/ext-skills) and [Agent Skills format](https://agentskills.io/specification). The accepted SEP and the Beta extension have distinct release lifecycles. Pin the negotiated extension revision and verify it against the selected .NET SDK before advertising it. Do not assume a host activates a skill just because it read a resource.

| Client | How it obtains the workflow |
| --- | --- |
| Native extension support | Advertise resources and `io.modelcontextprotocol/skills` only when supported. Offer `skills/list`, `skills/get` and `resources/read`. Advertise optional directory reads only when implemented end to end. |
| Tools only | Provide permission-filtered `list_skills`, `get_skill` and `get_skill_reference` as ordinary tools. Return the same entry, version, instructions and approved reference bytes. |
| Local skills | Publish an installable bundle from the identical versioned source. The agent still calls Ruoyu for data and actions. Check compatibility against the analysis context at task start. |

Use a stable public skill URI such as `skill://emenda/emenda-exam-analysis/SKILL.md` mapped to a single admitted manifest. The public skill name must agree with the package frontmatter. Preserve file integrity metadata and verify bytes against the manifest. Restrict resources to listed files within that package. Reject traversal, arbitrary URLs, cross-provider reads, malformed manifests and mismatched digests. Cache by provider, package version and digest. Keep the initial teaching bundle text-only, reviewed and de-identified. Do not load instructions from uploaded papers or report bodies.

The analysis context supplies the required workflow version, available actions and outstanding checks. Pin it for the run. If versions disagree, reload a compatible package or report the mismatch before writing. A client with limited skill support can still submit valid data. Publication rules apply regardless of client behavior.

Domain skills belong to their provider. A Ruoyu composite skill might compare recent papers, request catalog exercises and prepare an assignment. Each step calls the owning provider within the current grant. Missing assignment permission leaves a proposed exercise list. No implicit publication or distributed transaction follows from running a skill.

## Portal experience

Both portals expose **收录 → 考试档案 → 试卷详情** with 原卷与批注, 试卷分析 and 关联错题. Preserve the current page and list position when switching sections. Clear the open document, preview URLs and in-flight work on learner, subject, account or permission changes. Link to the paper from a confirmed mistake where authorized.

| Action | Learner or linked family account | Assigned teacher |
| --- | --- | --- |
| Read analysis | Current published revision and permitted published history | Published history plus authorized draft and preview |
| Edit report | No | Edit Markdown, insert scoped references, preview, save a revision and explicitly publish |
| Change score or marks | Preserve current learner metadata rights and read-only marks | Existing score and shared annotation controls |
| Export | Standard and eligible published complete versions | Same export choices plus clearly labeled draft preview |

Keep the learner's existing analysis controls unchanged. No learner-initiated extraction or confirmation is implied by export. Preserve teacher subject checks on list, detail, save, publish and download. Use the paper's current identity to scope confirmed mistakes, including pagination and a check of the returned exam ID. Never filter a general subject list in the browser. The teacher client receives the allowed public projection without requiring a raw extraction job ID.

Render a navigable outline from Markdown headings with a collapsible mobile view. Preserve headings chosen by the author. Display report revision, source freshness and unresolved gaps. The teacher editor shows unsaved changes and validation issues. A stale save retains the local draft for comparison and requires a refreshed base. The preview and downloaded report resolve identical content through Emenda's safe document representation. No raw HTML from an agent enters the portal.

### Two downloads

Keep the standard action easy to reach, with a second explicit choice under 导出 PDF. Expose both by keyboard and touch. Finish or cancel unsaved edits before export.

| Choice | Source and behavior |
| --- | --- |
| 标准批注版 | Existing browser export with scores and every saved original and mark, even with the overlay hidden. Preserve the existing filename and one photo per page. |
| 完整分析版 | Request the authorized published revision and its resolved paper snapshot from Emenda. Include the free-form analysis first, followed by every annotated paper page and answer card. Distinguish filenames by mode and revision. |

Show preparation, page progress, cancel and retry. Keep the download private and recheck authorization on every fetch. For a missing report, display the available material and label a partial export 已有资料汇编 with omissions. If only photos or marks exist, keep the standard action and explain why full export is unavailable. A missing required page, failed authorization or inconsistent snapshot stops the download. A failure never silently substitutes a partial or standard PDF.

## Compatibility and verification

A client without the new endpoints keeps the existing score, annotation and standard PDF workflow. Gate capabilities independently so a provider failure cannot disable existing reads. Introduce compatible private contracts and validate the consumer before enabling new writes, then enable publishing and complete exports. Follow the [release policy](../release-and-deployment.md) for any later deployment.

Extend gateway tests for two disjoint students, exact tool grants, alias equivalence, revocation, provider outages, manifest integrity and multi-client parity. Extend the [exam archive browser suite](../../tests/frontend/exam-archive.browser.cjs) for both portals, touch layouts, hidden overlays, saved edits, failed page loads and both download modes. Cross-repository gates and rollback boundaries belong to the [implementation plan](../../.agent/plans/exam-analysis.md).
