# Clean worksheet print test deployment — 2026-12-10

Deployed the authorized clean-print candidate to the two existing Portal APIs and two Webs on zhf@192.168.1.8. The maintainer explicitly approved the expanded scope with “部署” after the API/configuration changes and local-package exception were presented. Test interruption was permitted; previous containers were retained stopped. No production, registry publication, tag push, Gitee delivery, migration or manual business-data write was performed.

## Artifact and source

- Fixed package: candidate.tar.gz, 76,261,557 bytes; SHA-256 a8e7a458a824b85f71505ca01c335c9b635949550e11f5927150a82a0767702c.
- Architecture: linux/amd64. Four images were assembled from this exact package over their previous local base images; base filesystem layers were checked.
- API source: bb12ce263a0f63a8d88f7c2dec1ceb75b24e55d9, based on the running release's f58237445375b7cbee7310ab8c1a8a03c1bda3ad. This avoids deploying the older frontend branch's complete backend.
- Web source: c3e12edd3662acb142d5dd9b9f134eec91a72ceb. The same API feature is integrated into the main working tree at 4d627dd75ff26712161a16618288502c3ea08fe0.
- This is an explicitly approved local-package exception. There is no published RC or registry manifest digest; Docker image IDs below identify the actual local images.
- Remote release directory: $HOME/docker/ruoyu/releases/worksheet-clean-print-20261210T054644Z. Owner-only state, configuration backups, operation logs and the rollback script remain there.
- Final runtime readback: 2026-12-10T05:52:46.436692+00:00.

## Running images

| Service / endpoint | Image | Image ID | Container ID |
|---|---|---|---|
| ruoyu-user-api / http://192.168.1.8:5003 | ruoyu.user.api:20261210d | sha256:97d89e07e455d62fc2311d57ce40dedc0206af57966bd12bcf7c1b7a829ef51d | d1976ae527f4651236e15831a21bc57be6008632aef187a045eedee9fb0ebba3 |
| ruoyu-teacher-api / http://192.168.1.8:5004 | ruoyu.teacher.api:20261210d | sha256:088685cd7a96a27c67ee57b465e4e1b8f3c47b07e22f011bd9d8c648dfc05139 | 00f91c59081925885bbf1a9442a541b580673862173e1e5f892c4e13feb3998e |
| ruoyu-teacher-web / http://192.168.1.8:8002/teacher/ | ruoyu.teacher.web:20261210d | sha256:06801cc40d3fe095a6bd39da8f3acf63fa38725ab9322060986a3dc858147875 | ca6dc56b5e3b341c647ac01ffe22059bab0c35a9096cacd044ad86faf895bd14 |
| ruoyu-user-web / http://192.168.1.8:8001/ | ruoyu.user.web:20261210d | sha256:fbf3adfa5c944eb3fddbe44dd0951de2d9b1bee47965856087a4dd3d78f38153 | e0aaf2193a4090b9836a7dd1dd1685934b72994a1778afb8074a5140f37e733e |

## Configuration and data

Preserved the existing API appsettings bytes, environment, ports, mounts, network membership, entrypoints and runtime HostConfig. Only the three WorksheetPrint environment settings were added. BaseUrl and ApiKey come from the existing AI Tutor LLM_BASE_URL / LLM_API_KEY secret references; Model is gpt-image-2. Values are held only in the release directory's worksheet-print.env (mode 0600), referenced by the two startup scripts. No credential value is recorded here or in browser assets.

Updated existing startup image references. Student Web /api/ and /teacher/, and Teacher Web /teacher/api/ and /api/, now use a 210-second read timeout for the 180-second image-processing deadline. Existing proxy origins and other configuration were retained. Root-owned files were updated using the existing passwordless sudo access without changing ownership/modes.

| Proxy | Previous config SHA-256 | Current config SHA-256 |
|---|---|---|
| ruoyu-teacher-web | fc03f35147785d814c090b3ad99a6cd582b463836b2bac8eefc27148bce86fd4 | eb18227d9f3cdb5e3118802e03e458bb528d84f13a29a3b0e8aa591e186cfcc4 |
| ruoyu-user-web | da9bdb2a3ffaf62d25fa68d515d24a48ddc0bd9c7a36ae712f123a9f93f8507d | 182a06f92b6f7a28009a0b8314fc77fd7972350e3bfc813069e1ae9ff2a1975d |

No new migration or storage update was introduced. The cleanup endpoint produces transient PNGs. Live verification independently reread original source images before and after processing and confirmed byte equality. Emenda, AI Tutor and all other previously running container identities remained unchanged.

## Verification

- Candidate checks: 12 frontend tests, 18 student API tests and 24 teacher API tests passed; both Web builds and both linux-x64 API publishes passed. Provider probes and two Portal fixture PDF checks passed.
- Preflight: package checksum, base images/architecture, image filesystem ancestry, mounted Nginx syntax, Web asset readability and .NET runtimes checked before switching.
- Both deployed APIs passed /health. Anonymous POST requests to the new image-print route returned 401. Existing appsettings hashes and runtime settings matched the captured originals apart from the approved new settings.
- Both deployed Web entry points and all entry JS/CSS assets matched the fixed package. The actual entry scripts are index-DEQXOcue.js (student) and index-KBIJJf8O.js (teacher).
- Actual browser login and printing used existing test accounts, without API/image mocks or candidate asset substitution. Each Portal processed two questions through two real authenticated cleanup POSTs, all HTTP 200 PNG/no-store, and produced one white A4 PDF with two decoded images.
- Visually checked both resulting PDFs: the previous student answers were removed and the question text remained. Original image bytes were unchanged in both Portal checks.
- Evidence on the operator workstation: /tmp/ruoyu-clean-print-live-20261210/result.json, deployment.json, live-clean-user.pdf and live-clean-teacher.pdf, with page screenshots and returned PNGs.

Acceptance is scoped to the existing test account's two arithmetic questions. Geometry preservation was checked in the earlier provider/candidate sample; the user's exact photographed geometry problem was not replayed against a business record. Generative editing can alter wording or diagram labels, so print-preview review remains necessary. No broad application acceptance or full integration suite is claimed.

## Recovery

| Service | Previous image | Previous image ID | Stopped recovery container |
|---|---|---|---|
| ruoyu-user-api | ruoyu.user.api:20261209c | sha256:ace5568a8b6fb731e9c47e3895fec58dbe5e11d1bb1ca8f506992b9b7423f179 | ruoyu-user-api-before-cleanprint-20261210T054644Z |
| ruoyu-teacher-api | ruoyu.teacher.api:20261209c | sha256:6ae800b51848be00807d264033305ad4a984b2a63bb03876b8b3ae59bb5cd357 | ruoyu-teacher-api-before-cleanprint-20261210T054644Z |
| ruoyu-teacher-web | ruoyu.teacher.web:20261210c | sha256:4dc28b49b6d0fdf2fdebb522e2edd7f25dc73ff2a1618bd014fb31e4315e7599 | ruoyu-teacher-web-before-cleanprint-20261210T054644Z |
| ruoyu-user-web | ruoyu.user.web:20261210c | sha256:dd9dbc2d4e89ed963893ece0c0d987c38cc6b372bd9aa41963de09ee24e4190f | ruoyu-user-web-before-cleanprint-20261210T054644Z |

On the test server, run the retained script to restore previous startup files, proxy bytes and all four previous containers:

```sh
python3 "$HOME/docker/ruoyu/releases/worksheet-clean-print-20261210T054644Z/deploy.py" --rollback
```

The rollback path was prepared and recovery container identities/stopped state were verified; rollback was not exercised after this successful deployment. No schema rollback is needed for this additive code change. Retain previous images for the recovery window. Keep the active owner-only release directory while startup scripts reference its worksheet-print.env; update that secret reference before any later release-directory cleanup.
