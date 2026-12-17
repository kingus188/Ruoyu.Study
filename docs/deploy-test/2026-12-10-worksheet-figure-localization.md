# Worksheet figure localization test deployment (2026-12-10)

## Scope and identity

The maintainer requested deployment and verification on `192.168.1.8`. Only the existing User Portal API/Web and Teacher Portal API/Web were replaced. This is a host-specific fixed-package test deployment, not a published GitHub RC or production release. No registry artifact was published, and no database migration, manual business-data write, credential rotation or unrelated service replacement was performed.

The server had independently advanced to `20261210f`, built from `172973eeb85ddfb687d0cfe721a37f1a722ebd27`, before this deployment. The candidate is the committed source `906428eb0e433645f0cf23e8e11faf56a683b848`, delivered in Gitee master `2de6bc43eb257c4f97de53212dfbdc7c4e558177`. Only worksheet-print files differ from the server's source baseline; unrelated later navigation changes were not deployed.

- Platform: `linux/amd64`.
- Fixed package SHA-256: `3337cbdbe7463907d6f6903bf48228c7e24eac2c4464f1f1b757d40be91eecd4`.
- Server artifact/recovery directory: `$HOME/docker/ruoyu/releases/worksheet-locate-20261210T123940Z` for the SSH deployment account.
- Package entries contain Linux API publishes and both compiled Webs. API appsettings were excluded so existing configuration remains intact.

| Service | Endpoint | Running image | Docker image/config ID |
|---|---|---|---|
| User API | `http://192.168.1.8:5003/health` | `ruoyu.user.api:20261210h` | `sha256:f236a3868ad502cd788331f855ce464a9d438923f0eddea74c27e289a0da7c6b` |
| Teacher API | `http://192.168.1.8:5004/health` | `ruoyu.teacher.api:20261210h` | `sha256:0cf7ca0c00738934aca2ea548008241948345fc840daad97a43cb6009b76ab29` |
| User Web | `http://192.168.1.8:8001/` | `ruoyu.user.web:20261210h` | `sha256:89656c468ceb64f64c5ab23560d5e1ba482377132d0363d456ffddc77f2aa458` |
| Teacher Web | `http://192.168.1.8:8002/teacher/` | `ruoyu.teacher.web:20261210h` | `sha256:5f444e7e9dc6dcfeea070b1b86bcabb8e55274eb3a091f607c0a7fcc3d280ff4` |

These are Docker image/config IDs, not registry manifest digests. The package checksum is the artifact identity for this test exception.

## Configuration and compatibility

Both API startup scripts now set `WorksheetPrint__VisionModel=gpt-5.6-terra`, selected from the existing provider's model directory and verified with the actual locator client. Existing `WorksheetPrint__BaseUrl` and `WorksheetPrint__ApiKey` remain in their server-owned environment-file reference; no secret values are recorded here. The previous image-edit model setting is not used by localization.

The coordinated four-service update moves the UI and APIs to `POST /api/mistake/{id}/images/{index}/print-figures`. Its explicit no-figure result is `204`; actual figures return original-pixel PNG crops; uncertainty returns `422`. Both response kinds are `no-store`. See [the print contract](../../src/ruoyu.common/docs/bff-shared/WorksheetPrint.md).

Deployment checks verified API health, anonymous print requests returning `401`, served Web entry/asset bytes matching the package, unchanged API appsettings and Nginx configurations, and unchanged identities of unrelated running containers. Existing runtime settings were preserved except for the new vision-model environment variable.

## Verification

Checks on the exported committed source:

- `dotnet test src/user_portal/backend/Tests/WebApi.Tests.csproj -m:2 --filter "FullyQualifiedName~WorksheetPrintImageClientTests|FullyQualifiedName~MistakeImageBoundaryTests"`: 28 passed.
- Teacher equivalent with `TeacherWebApi.Tests.csproj` and `SharedMistakeStaffAuthorizationTests`: 33 passed.
- `dotnet test src/ruoyu.common/test/Ruoyu.Study.Common.Tests/Ruoyu.Study.Common.Tests.csproj --filter FullyQualifiedName~QuestionCropTests`: 8 passed after refreshing restore state from the canonical working directory.
- `node --test tests/frontend/mistake-worksheet-print.test.cjs tests/frontend/conversation-images.test.cjs`: 17 passed.
- Both `npm run build` and both `dotnet publish -c Release -r linux-x64 --self-contained false` commands succeeded.

An isolated, portless, automatically removed container used the candidate's actual client assemblies and the configured provider before rollout. The synthetic arithmetic sample returned no figures; the clean geometric sample retained A/B/C, both dimension labels and the right-angle symbol; the marked-up sample returned `422`. The returned clean crop was compared pixel-for-pixel with its source rectangle; all diagram ink was retained and the surrounding question text was excluded. This is real-model verification on synthetic inputs, not real-user geometry acceptance.

After rollout, real Chrome sessions signed into both existing test accounts and exercised the deployed UI, deployed API and real provider:

| Portal | Real arithmetic questions | Authenticated `204` responses | Rendered figures | PDF pages | Original bytes unchanged |
|---|---:|---:|---:|---:|---|
| Student | 2 | 2 | 0 | 1 | Yes |
| Teacher | 2 | 2 | 0 | 1 | Yes |

Both PDFs contain each question's selectable text exactly once, consecutive replacement question numbers, a white A4 page, the answer area and the correct page counter. Both first-page renders were visually inspected. The original protected image bytes were read before and after printing and remained identical.

Local evidence: `/tmp/ruoyu-locate-live-906428eb/acceptance.json`, `student-arithmetic.pdf`, `teacher-arithmetic.pdf`; artifact and model evidence: `/tmp/ruoyu-worksheet-locate-release-906428eb/`. A copy of acceptance evidence is retained in the server release directory.

## Limits and recovery

The test accounts contain no geometric questions. Real geometric and handwritten user-question acceptance remains unverified; no business records were fabricated to fill that gap. Model localization remains fallible, so users must check labels in preview. Unsafe or inseparable marked regions block printing rather than being reconstructed.

The build also reports an existing `NU1903` advisory for transitive `Microsoft.Bcl.Cryptography` 10.0.2 (`GHSA-jhxf-6qff-p2jg`). It was not introduced or resolved by the worksheet slice; this test deployment is not a security clearance or production promotion.

All four prior `20261210f` containers are retained stopped, with original startup scripts in the release directory. No parallel Portal instance is serving. The retained deployment script can restore those exact containers and scripts, including removal of the added vision-model startup setting:

```sh
python3 "$HOME/docker/ruoyu/releases/worksheet-locate-20261210T123940Z/deploy.py" --rollback
```

The rollback operation has not been invoked for this arithmetic-verified candidate. Preserve the release directory and previous containers throughout the recovery window. The geometry findings below do not constitute geometry acceptance.

## Extended geometry verification (2026-12-10)

The maintainer explicitly selected isolated verification only. Both test accounts still contain two arithmetic records and no geometry records. No questions were uploaded, confirmed, edited or deleted. The four live `20261210h` services remained unchanged.

Five synthetic geometry cases were run once through the actual deployed User API image's client assemblies and `gpt-5.6-terra`, in a disposable portless container. Independent required-ink and excluded-answer masks checked the chosen regions. Every produced PNG was also compared against the exact original-pixel crop or vertical crop concatenation. No failed model call was retried to obtain a favorable result.

| Case | Observed result | Acceptance |
|---|---|---|
| Circle with shaded sector, point names, radius and angle | All 35,410 required pixels retained; no question text included; crop pixels identical | Pixel fidelity passed |
| Two side-by-side labeled triangles | Model returned `[[50,220,480,535],[590,220,1025,535]]`; `1025` exceeds the normalized `0..1000` contract, so the client returned `502` | Correctly blocked, but usable two-diagram output failed |
| Four graphical choices A/B/C/D | Four crops retained all choice/diagram pixels in reading order; exact original pixels | Pixel fidelity passed; print sizing needs improvement |
| Triangle with a separate answer below the figure | Model returned `[[191,177,636,479]]`; accepted crop omitted 2,121 of 4,146 required pixels, including A/B, 8 cm, the base and right-angle marker | Failed: incomplete crop accepted as success |
| Answer strokes crossing the triangle | Client returned `422` | Correctly blocked |

The accepted incomplete crop proves that valid coordinates and a nonblank image do not establish semantic completeness. Original-pixel cropping avoids redrawing but does not prevent the model from choosing a wrong rectangle. Whole-question fallback, silently clipping out-of-range boxes, or retrying until a call happens to pass would not resolve this failure.

For both deployed Webs, separate Chrome sessions replayed the captured model/client outcomes into isolated browser-only records. These were controlled response fixtures, not server-side mistake records and not complete geometry upload/recognition/confirmation/API acceptance. The successful circle and graphical-choice outputs produced one-page A4 PDFs with selectable question text, consecutive numbers, image bytes matching the model-client output, an answer area and page counters. Both `502` and `422` blocked printing. Both portals nevertheless printed the incomplete `200 image/png` triangle crop, reproducing the missing-completeness-check defect end to end within the isolated replay.

The four graphical choices are concatenated into one 293 by 782 pixel strip. Its displayed size was approximately 99 by 265 CSS pixels: the combined strip is limited to 70 mm height. PDF inspection showed much smaller option letters and figures than the ordinary question text. Pixel retention alone therefore does not establish readable multi-figure print layout.

Evidence is retained at `/tmp/ruoyu-geometry-verification-20261210/`: `pixel-verification.json`, `evidence/fixtures/*-model.json`, source masks/crops, `browser/results.json`, both `*-geometry.pdf` files and both `*-incomplete-crop.pdf` files. The server evidence directory is `$HOME/docker/ruoyu/releases/geometry-verification-20261210`. The running release must not be described as geometry-accepted until incomplete crops are detected and blocked, valid multi-diagram localization succeeds, and multi-figure print readability is verified.

## Teacher text-only review correction (2026-12-11)

The maintainer authorized committing, pushing and validating the correction on `192.168.1.8`, under the same fixed-package exception for the two Portal APIs and two Webs. No registry publication, database migration, question upload or business-record mutation was performed.

### Candidate and recovery

- Correction commit: `19ba0e2c4795987bed37cce2402ab84240b3146e`.
- Verified Gitee delivery head: `eec142582589986146262635f52ee060da95a205`, including concurrent upstream changes without force-pushing.
- Fixed source: deployed baseline `906428eb0e433645f0cf23e8e11faf56a683b848` plus the committed worksheet delta through `19ba0e2c`; unrelated upstream changes are not in the deployed package.
- Package SHA-256: `a3f8f9a721ec0230d51a796c0bcd32adb12de1b901ba0f1444f3282f928040ce` (33,346,783 bytes).
- Release directory: `$HOME/docker/ruoyu/releases/worksheet-teacher-422-20261211T013819Z`.
- All four active Portal image tags: `20261211a`. The exact preceding `20261210h` containers and startup scripts remain available for rollback.
- Model remains `gpt-5.6-terra`; provider references, appsettings, runtime settings and Nginx configuration were preserved.

Text-only review now checks whether required figures are absent, without rejecting the excluded original image merely because it contains a student's printed or handwritten answer. Figures still require a separate completeness and contamination review. Uncertainty still blocks printing with `422`; logs contain only a fixed reason code and status, not image content, statements or credentials. The historical teacher failure had no captured model payload, so its exact triggering stage remains unproven.

### Verification and acceptance

Both the integrated source and fixed source passed targeted student tests (36), teacher tests (38), shared print-status boundary tests (3) and question-crop tests (8). The fixed source passed 29 frontend tests, both frontend builds and both Linux API publishes. After an additional concurrent upstream frontend merge, worksheet, conversation-image and detail-drawer tests, both frontend builds and documentation checks passed again.

Deployment verified API health, anonymous print requests returning `401`, exact served Web asset bytes, unchanged configuration and unchanged unrelated running containers. Real Chrome sessions then exercised both deployed APIs and the configured provider:

| Portal | Real arithmetic questions | Print responses | PDF pages | Original bytes unchanged |
|---|---:|---|---:|---|
| Student | 2 | `204`, `204` | 1 | Yes |
| Teacher | 2 | `204`, `204` | 1 | Yes |

Both PDFs contain selectable question text once per question, replacement numbering, a white A4 page, an answer area and page counters. No figure or student-answer image is printed for these arithmetic questions.

A disposable portless container used the exact deployed User API image assemblies with the Teacher API's provider settings; only the diagnostic entry assembly was injected. All 14 checks passed: four real arithmetic inputs, two additional teacher-input trials and synthetic arithmetic returned `204`; sector, two-diagram, four-choice and detached-answer samples returned independent crops with zero missing required pixels, zero excluded-answer core pixels and exact source-pixel equality. Overlapping handwriting returned `422 locator_uncertain`; deliberately supplied missing-figure and historically clipped regions returned `422 review_uncertain` in the real reviewer. These two deliberate locator substitutions test rejection, not successful localization.

Both deployed Webs also passed browser-only replay of those captured four-choice crops: one A4 page, two rows of two, native widths 303/300/303/270 CSS pixels, unchanged crop bytes/order, and printing blocked for `422` and `502`. The first replay probe read layout after PDF generation had fired `afterprint` and removed the print DOM; moving observation before PDF generation corrected that probe lifecycle error without changing product code or weakening assertions.

Local evidence is retained in `/tmp/ruoyu-teacher-422-release-19ba0e2c/`, including `deployment-result.json`, `live/acceptance.json`, `live/replay.json`, PDFs and `model/pixel-verification.json`; acceptance evidence is archived in the server release directory. Real-user geometry acceptance remains unverified because the test accounts contain no geometry records. The existing `Microsoft.Bcl.Cryptography` advisory noted above remains unresolved. This is shared-test acceptance, not production approval.

Rollback was not required for this candidate. The retained command restores the exact preceding containers and scripts:

```sh
python3 "$HOME/docker/ruoyu/releases/worksheet-teacher-422-20261211T013819Z/deploy.py" --rollback
```

## Independent figure evidence candidate: rejected and rolled back (2026-12-11)

**Release status: not accepted.** The candidate was installed on the two Portal APIs, failed the first real geometry-print check, and was rolled back. The running Portal version remains `20261211a`; this record is not evidence that the new figure-evidence implementation is ready for promotion.

### Candidate and scope

- Committed fix: `2119ace9b638b543a320e6e4802dd8843068174f`, delivered to Gitee `master`.
- Destination: the previously authorized fixed-print-package test exception at `192.168.1.8`, not a registry RC release.
- Source: the preceding exact deployment source based on `906428eb0e433645f0cf23e8e11faf56a683b848`, its existing `19ba0e2c4795987bed37cce2402ab84240b3146e` print patch, and the six committed repair files. Unrelated current-master changes were not published.
- Package SHA-256: `d05b6a4017161902f0344428517e72f58c49c7209cac16392f2931f03c658131` (341,479 bytes, `linux/amd64`). The application payload contains only the two APIs' `Ruoyu.Study.MistakeBff.HttpClients.dll` and `.pdb`; dependency manifests and runtime configuration match the preceding package.
- Installed candidates: `ruoyu.user.api:20261211b` and `ruoyu.teacher.api:20261211b`. Both Web containers, runtime configuration, model selection, and business data were outside the change scope.

### Checks and live acceptance

- Fixed-source focused tests passed: student 112, teacher 114, and shared review 106. Both `linux-x64` publishes passed. The existing `Microsoft.Bcl.Cryptography` 10.0.2 `NU1903` warning remains unresolved.
- Deployment checks passed for image identity, application assembly bytes, unchanged configuration, health, and anonymous print authorization. These checks did not establish print usability.
- Acceptance reused the public HKEAA geometry problem already uploaded, recognized, and confirmed through the real UI. There was no new upload, manual transcription, response replay, or business-data write.
- The first student print-preparation request returned `422`. The candidate logged `review_clipped_content` at `2026-12-11T03:43:10.724974913Z`; the UI displayed the figure-preparation error, with zero print invocations and no printable root or PDF.
- The failed live model payload was not retained. The exact rejected coordinate or label cannot be established from the fixed reason code alone; the earlier isolated success does not prove reliable live acceptance.
- Acceptance stopped at that first failure, without retry. The other five planned portal/sample combinations and this candidate's successful-output pixel/PDF checks were not run. This release has no passing real geometry-print verdict.
- The five notebook records, including the two pre-existing arithmetic problems, were unchanged. Protected original and medium-image hashes were unchanged.

### Recovery and retained evidence

- Both original API containers and their exact startup scripts were restored, not recreated. All four Portal container/image identities match the pre-release baseline, and the rejected candidate containers are stopped.
- Post-recovery checks passed: both API health endpoints returned `200`, and anonymous print requests returned `401`. Both Web containers were unchanged.
- The release and recovery record is retained under `$HOME/docker/ruoyu/releases/worksheet-figure-evidence-2119ace9` on the test host. Its `rolled-back.json` records the completed recovery; do not rerun the earlier release's rollback procedure for this candidate.
- `acceptance-evidence.tar.gz` in that directory contains the failed browser result, rejection log, package metadata, and verified recovery record. SHA-256: `5969ad9260f973503fb351d78986426075df1a7922baf6b947b91c31feaa0426`.
- Local evidence is retained under `/tmp/ruoyu-figure-evidence-release-2119ace9`, including `verification.json` and `acceptance/student-clean/result.json`. No student data was deleted to make the result appear clean.

The fix remains committed, but promotion requires a new reviewed candidate with successful real geometry-print acceptance. Do not bypass the refusal or retry until a favorable model response appears.

## Label-clearance candidate: acceptance incomplete, rolled back (2026-12-11)

**Release status: not accepted.** Both real clean-geometry print checks passed, but the final contaminated-image case could not complete its read-only prerequisites. The candidate was therefore rolled back. The two APIs again run `20261211a`; this is not a successful rollout of `20261211c`.

### Source, package, and installation

- Repair commit: `3dba91c9bf543140b1d0b1a87e16eb604dac2704`. Concurrent upstream changes were merged without conflict and delivered to Gitee `master` in `a1f6233d`; those unrelated changes were excluded from the deployment package.
- Scope remained the existing `192.168.1.8` fixed-package exception: two Portal APIs only, with no Web, configuration, model, dependency-manifest, or business-data changes.
- The package reused the exact DLL from the preceding successful three-sample isolated verification; it was not rebuilt from current `master`. Portable-PDB source checks verified the two authorized product-file changes against the preceding fixed source, with the remaining HttpClients and Common source documents unchanged. All 20 direct assembly-reference identities were unchanged.
- Package: 350,409 bytes, `linux/amd64`, SHA-256 `f591a3bbcb82023356356972dc7f5aa6c56e810fdaac2e90a880471e93cf147e`. Its only application payload was the two copies of `Ruoyu.Study.MistakeBff.HttpClients.dll` and the paired PDB. DLL SHA-256: `47ba412a862e334ab09ad33572a6bb2ef182f4a7f6158021ca6df712e99cdee5`.
- Provenance records the standalone build's IdentityModel restore metadata at 8.19.2 versus 8.23.0 in the retained publication manifests. No dependency manifest or dependency assembly was replaced; those manifests are not claimed to be byte-identical to the standalone build's metadata.
- The temporary API images were `ruoyu.user.api:20261211c` (`sha256:f12823f117840d3150f7af7cec35b504ca1d2aacc4de3984d884c209f92008d1`) and `ruoyu.teacher.api:20261211c` (`sha256:1a6c8e9a5d96909c821ae9bb1710fba38854287369e045dd8810d461d17feec0`).
- SSH disconnected after the remote deployment transaction completed. Read-only recovery of its receipt and independent runtime checks verified the installation, assembly bytes, startup scripts, unchanged configuration, health `200`, and anonymous print `401`. Deployment was not repeated.

### Checks and real browser results

- After upstream integration, focused `dotnet test --no-restore --nologo` checks passed: student 116, teacher 116, and shared review 110. The filters covered `WorksheetPrintImageClientTests` and the corresponding Portal/image-authorization or review-controller callers. The documentation check passed for 253 Markdown files. The existing `Microsoft.Bcl.Cryptography` 10.0.2 `NU1903` warning remains unresolved.
- Acceptance reused the three already-uploaded, recognized, and confirmed public HKEAA records. No new question was uploaded or manually transcribed, and no response was replayed.

| Portal | Existing sample | Actual print request | Result |
| --- | --- | --- | --- |
| Student | Clean geometry | `200` | One A4 PDF; complete selectable stem once, one renumbered question, independent figure, and answer space |
| Teacher | Clean geometry | `200` | Same checks passed |
| Student | Triangle with notes | `422` | Actual error UI; no print or PDF |
| Student | Triangle with working | `422` | Actual error UI; no print or PDF |
| Teacher | Triangle with notes | `422` | Actual error UI; no print or PDF |
| Teacher | Triangle with working | Not sent | Read-only image preflight failed; a bounded completion attempt then failed while reading credentials over SSH |

- Both successful PNGs were exact, unscaled source rectangles. Each retained all 23 S-glyph pixels and all 1,389 checked diagram-foreground pixels. The two one-page PDFs were visually inspected; the real prepared DOM was captured before PDF generation.
- There were exactly five actual print requests, with no repeated model request. The initial failed schedule and the separate attempt to complete the unattempted last case remain preserved; neither is relabeled as passing. The last case has no live refusal verdict and no completed before/after image check.
- All five completed cases preserved the protected original/medium hashes and the five notebook records, including the two pre-existing arithmetic problems. No business-data write was observed.
- SSH also reported `No route to host` and an unresponsive server during this release. The generic browser preflight error does not independently establish its underlying cause. The clean-print fix is demonstrated by the two successful cases, but that is not a substitute for complete release acceptance.

### Recovery and evidence

- The initial rollback connection failed before changing either API; read-only inspection established that both candidates still ran and no recovery process remained. A guarded detached invocation then completed the same bounded rollback independently of the SSH session.
- Both original API container identities and exact startup scripts were restored. Independent post-recovery checks verified `20261211a`, health `200`, anonymous print `401`, unchanged configuration, and stopped candidate containers. Both Web container/image identities remained unchanged.
- The test-host release directory is `$HOME/docker/ruoyu/releases/worksheet-label-clearance-3dba91c9`. Its `rolled-back.json` records completed recovery; do not rerun this candidate's rollback procedure.
- `acceptance-evidence.tar.gz` in that directory contains the original and completion receipts, both successful PDFs, pixel proofs, focused-check logs, sanitized deployment/recovery records, and the temporary verification tools. Local and remote SHA-256 match: `c48ed47a941b3bff7eb7ac39ddb53a29a5bb7234b4ce7a1c948d5801f1540a1b` (3,160,461 bytes).
- Local evidence remains under `/tmp/ruoyu-label-clearance-release-3dba91c9`, including `verification.json`. Its outcome is `acceptance-incomplete-and-rolled-back`, not a product refusal or successful deployment.

The repair remains committed. Promotion still requires complete live acceptance; neither the successful subset nor an unavailable prerequisite is counted as a passing release.

## Label-clearance candidate: complete acceptance and active (2026-12-11)

The resumed test deployment is **accepted and active** on `192.168.1.8`. This supersedes the incomplete-acceptance outcome above without changing its historical evidence.

- Scope remains the two API services only. The exact retained `20261211c` candidate containers and image IDs recorded above were reactivated; no product rebuild, Web rollout, configuration change, dependency replacement, or business-data write occurred.
- Source remains `3dba91c9bf543140b1d0b1a87e16eb604dac2704`; fixed-package SHA-256 remains `f591a3bbcb82023356356972dc7f5aa6c56e810fdaac2e90a880471e93cf147e`.
- Historical SSH/original-image transport failures remain unexplained. Available Nginx entries returned `200`, but the old client did not retain enough low-level error detail to establish why reading failed. Current preflight passed 21 TCP connections and all 12 protected medium/original image reads across both portals. These observations do not prove that an intermittent network fault has been repaired.
- A new detached, guarded transaction resumed the exact stopped candidates independently of the SSH connection. Independent post-acceptance checks verified both running candidate identities, assembly/configuration/runtime hashes, startup pins, health `200`, and anonymous print `401`. Both Web identities remained unchanged.

### Complete live acceptance

| Portal | Clean geometry | Light handwriting | Heavy handwriting |
| --- | --- | --- | --- |
| Student | `200`; one complete A4 PDF | `422`; no print/PDF | `422`; no print/PDF |
| Teacher | `200`; one complete A4 PDF | `422`; no print/PDF | `422`; no print/PDF |

- All six cases used actual login, selection, and print preparation through the unchanged UI, with exactly one preparation request per case and no retries, mocks, or response replay. The previously unattempted teacher heavy-handwriting case now passed its expected rejection check.
- Both PDFs were visually inspected: selectable question text appears once, with new numbering, a separate source-pixel figure, and answer space. The student crop is `[152,176,455,353]` (`303×177`); the teacher crop is `[151,175,456,355]` (`305×180`) in the unchanged `549×800` medium source. Both preserve all 23 S-label ink pixels and all 1,389 known diagram foreground pixels exactly, without resampling.
- The five notebook records, including the original two, and every protected original/medium image remained unchanged before and after each case. No additional questions were uploaded or confirmed.

### Active release and recovery evidence

- The active transaction directory is `$HOME/docker/ruoyu/releases/worksheet-label-clearance-resume-20261211`. The previous `20261211a` API containers remain stopped and retained with their original startup snapshots. If recovery is authorized, use this directory's `resume.py --rollback`, not either older completed rollback transaction.
- `acceptance-evidence.tar.gz` in that directory contains all six receipts, both PDFs, exact pixel proofs, preflight and diagnostic evidence, secret-free runtime inspection, and the verification/recovery tools. Local and remote SHA-256 match: `05f5b90a6156d001891d4515a8081e3532acf749ceca4c84c0e8ffc9c2c4bb77` (4,355,771 bytes; 191 members).
- Local evidence remains under `/tmp/ruoyu-clearance-resume-20261211`. Its `verification.json` records `accepted-and-deployed`, `candidateAccepted: true`, six actual preparation requests, and zero business-data writes.

## Private Portal RC: accepted and active (2026-12-16)

All four Portal services on `192.168.1.8` are **accepted and active** at `v0.1.0-rc.1`, from product source `39590946bf41d4d39cab9a60b47454db9bdd6ae7`. This replaces the four `20261215` Portal services and supersedes the active-release record above. Provider services, model settings, protected configuration, and business data were not changed.

### Published artifacts

- The private repository is `kingus188/Ruoyu.Study`. [Build run 49730469489](https://github.com/kingus188/Ruoyu.Study/actions/runs/49730469489) produced the four images once. [Publication run 49735869600](https://github.com/kingus188/Ruoyu.Study/actions/runs/49735869600), using automation commit `4d06585f1842c9b3cf9dee4f1cb2c68357e4eeb3`, published those retained artifacts without rebuilding or overwriting an RC tag. No `latest` tag was published.
- The CI upload receipt remains distinct from the final publication receipt. All four package visibility, repository association, and tagged digest checks passed using the existing operator credentials before deployment. Raw registry manifest/configuration hashes, source labels, and `linux/amd64` platform were independently verified.
- Final `release.json` SHA-256: `10a35223655d3f16c0aa7fccc4e45d39c9b17d5345debe20619f4f93d9212216`. The receipt retains the original build and publication provenance; the automation commit is not the product source.

| Service | Immutable image |
| --- | --- |
| Student API | `ghcr.io/kingus188/ruoyu-study-user-api@sha256:4cb58fc7be1fd8ccc84723ce72838729da136eb85a96547f7f2289122854660e` |
| Student Web | `ghcr.io/kingus188/ruoyu-study-user-web@sha256:e1e70ed32a3f3a27199aed7b8c3dde21dc0a76acb6c2ff1969af584bf6d5b585` |
| Teacher API | `ghcr.io/kingus188/ruoyu-study-teacher-api@sha256:fd6acdc526491feb2cb8143e312142ce4af8bf0e2e9dbc41bdfa2d47b13f211e` |
| Teacher Web | `ghcr.io/kingus188/ruoyu-study-teacher-web@sha256:9e9e39b6adf1fb26217f268078115a3a50d1476dff428b125743913380248777` |

### Live acceptance and invariants

| Portal | Clean geometry | Light handwriting | Heavy handwriting |
| --- | --- | --- | --- |
| Student | `200`; one complete A4 PDF | `422`; no print/PDF | `422`; no print/PDF |
| Teacher | `200`; one complete A4 PDF | `422`; no print/PDF | `422`; no print/PDF |

- Each case made exactly one actual UI preparation request, without retries, mocks, or response replay. Both PDFs were visually inspected. Selectable question text appears once with new numbering, one separate source-pixel figure, and answer space.
- The student crop is `[152,175,454,354]` (`302×179`); the teacher crop is `[152,175,455,353]` (`303×178`) in the unchanged `549×800` medium source. Both retain all 23 S-label ink pixels and all 1,389 known diagram foreground pixels exactly. Each rendered image matches the API PNG bytes.
- All five notebook records and every protected original/medium image remained unchanged. No question was uploaded, edited, or confirmed. Read-only before/after schema checks matched all five migration entries, three tables, 16 columns, and seven indexes; no migration or repair was required.
- Independent final verification matched the four running containers to their immutable images, configuration hashes, startup pins, and health/version responses. All four prior containers are stopped and retained. The other 59 containers were unchanged.
- Student Web build ID: `c3611a86-d054-404a-ba44-baf2360fb345`; Teacher Web build ID: `422e5133-8c37-4787-9538-62755f39bcb4`. Both match the original CI artifacts.

### Evidence and recovery

- The active transaction directory is `$HOME/docker/ruoyu/releases/portal-rc-v0.1.0-rc.1-20261216-final`. Its `acceptance-verification.json` records `candidateAccepted: true` and contains the exact running and rollback container identities. Earlier failed or completed transaction directories must not be replayed.
- Local evidence is under `/tmp/ruoyu-portal-rc-20261216`. If recovery is authorized, use the retained detached operator: `python3 -B /tmp/ruoyu-portal-rc-20261216/operator-final/transport.py rollback`. An uncertain transport outcome requires `inspect`, not another dispatch. Recovery uses the four retained `20261215` containers and their original startup snapshots.
- `accepted-release-evidence.tar.gz` is retained locally and in the active remote transaction directory. SHA-256 matches on both hosts: `f394e1afb3bf24ad07780130921af5d4284ed39fbdd39dddbae36b01af2c2bd4` (9,556,288 bytes; 127 members). It contains publication proofs, all six actual acceptance receipts, both PDFs, pixel evidence, schema/runtime checks, and the verification/recovery tools; no credentials or private runtime snapshots are included.

