# Learning analysis in the portals

Both portals expose 收录 → 学情分析. The default collection section remains 错题本. A learner can read existing reports without filling in a form. Subjects are toggle pills: a learner chooses 全部 or one subject, and a teacher chooses among their authorized subjects (a teacher with one subject sees its name as the title instead). When the pills are wider than the screen they scroll sideways, and only an edge that still hides subjects fades out. The list supports exact term filtering and pagination. The term box suggests the terms already listed, and an active term shows as a removable chip. Consecutive rows of one term share a group. The list opens on its loading placeholder, and a filtered empty result offers 查看全部. Each row leads with the full subject name in its shared colour, like a homework row, followed by the title, the date (and the revision from the second one on) and an excerpt. It opens the latest revision. The detail shows the summary, findings, expandable supporting facts, the revision selector, available PDFs and any link to a previous assessment. Its back bar stays in view while reading. Going back restores the list position and focus on the opened row.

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

## Assigning an exercise

In the teacher portal, choose 布置为作业 next to a student-visible exercise. Check the learner, subject and version, adjust the title or instructions and confirm. The task defaults to comment-only review and no deadline. The student opens 作业, downloads the PDF and submits photos as usual. On the original report, 查看作业 or 查看作答 opens the normal review drawer. Status is read from Exercita. Missing or deleted tasks show as unavailable.

The teacher backend accepts `POST /api/homework/analysis-exercises/{student}/{subject}/{report}/{version}/{file}` with title and instructions. It derives the teacher from claims and verifies assigned subject and learner access. Only this backend can use its teacher credential to reserve and confirm the Studia link. There is one homework ID per attachment, even after a timeout. A retry checks that ID in Exercita. If present, the learner, subject, task type and original PDF route must match. Otherwise creation requires a definitive not-found response and uses the reserved ID. Never substitute another report revision. If publication is interrupted, use 继续布置 on this exact file.

Exercita stores one ordinary HTTPS link to the revision file path with subject and `exercise=1`. The shared homework component recognizes the exercise route for the selected learner and fetches it through its own portal with the current session. Never send credentials to the stored host. Other links keep their existing behavior. The original exercise survives edits. Answers, teacher-only exercises and reports have no assignment action.

Deploy Studia with the LinkExerciseHomework migration first, then the student portal and finally the teacher portal. The existing portal credentials are sufficient. No Exercita change is required. Keep the student download support and mapping data available if new assignments are disabled. See [ADR-0044](../../../../docs/adr/0044-assign-analysis-exercises.md).

## Verification

Run `node --test tests/frontend/analysis-homework.browser.cjs` after building both portals. It covers explicit confirmation, protected downloads, ordinary external links and opening reviewed work from the original report.

Run both portal backend test suites. Build both portal frontends and run `node --test tests/frontend/analysis-archive.browser.cjs` with Playwright and Chromium available. The browser fixture uses synthetic records. For rollout, verify a real account mapping and staff subject restriction with test data, then check both an old revision and a denied download. See [ADR-0043](../../../../docs/adr/0043-learning-analysis-archive.md).
