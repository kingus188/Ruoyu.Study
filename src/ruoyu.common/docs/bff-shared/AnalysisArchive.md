# Learning analysis in the portals

Both portals expose 收录 → 学情分析. The default collection section remains 错题本. A learner can read existing reports without filling in a form. The teacher selects one authorized subject. The list supports exact term filtering and pagination. Each row opens the latest revision. The detail shows the summary, findings, expandable supporting facts, the revision selector, available PDFs and any link to a previous assessment.

A failed read can retry the requested revision, page or material after a temporary service error. Loss of access or a missing record clears the display and reloads from the list on retry.

## Server configuration

Deploy the Studia archive migration and API before enabling portal reads. Use the existing `StudentService:Url` over trusted internal transport with TLS termination. Set `AnalysisArchive:PortalKey` (environment variable `AnalysisArchive__PortalKey`) separately in each portal backend through its secret provider. Use distinct random secrets of 32–4096 printable non-space ASCII characters.

| Portal | Matching Studia setting | Access check for each read |
|---|---|---|
| User | `AnalysisArchive:StudentPortalKey` | Current account maps to this learner |
| Teacher | `AnalysisArchive:TeacherPortalKey` | Staff can access the learner and the requested subject |

The named AnalysisArchive client uses the corresponding bearer key and audience assertion. It disables cookies and redirects. A missing or malformed portal key fails with 503. Keep tool grants out of both portals. Studia documents the authoring contract and recovery procedure in `docs/modules/AnalysisArchive.md` in its repository.

## Browser contract

All routes are authenticated GET requests under `/api/students/{student}/analysis-reports`. Teacher requests require `subject` (1–9) for every operation. Student requests may omit it.

| Relative path | Response |
|---|---|
| Collection root | Latest summaries, 20 per page. Optional term and one-based page |
| `/{id}/revisions/{version}` | Visible body, version history, previous round reference and permitted file metadata |
| `/{id}/revisions/{version}/files/{file}` | Authorized PDF bytes as a download |

Responses use no-store. Studia projects learner-facing text and filters file metadata and bytes. Teachers can additionally read teacher PDFs. Answers and notes cannot be learner attachments. Keep private evidence, source identifiers, HTML and other working files outside the browser. Review summaries, filenames and revision reasons for disclosure before import. A learner mapping alone cannot distinguish a parent from the student.

## Verification

Run both portal backend test suites. Build both portal frontends and run `node --test tests/frontend/analysis-archive.browser.cjs` with Playwright and Chromium available. The browser fixture uses synthetic records. For rollout, verify a real account mapping and staff subject restriction with test data, then check both an old revision and a denied download. See [ADR-0043](../../../../docs/adr/0043-learning-analysis-archive.md).
