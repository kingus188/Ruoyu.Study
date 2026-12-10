# Worksheet print image and layout fix — 2026-12-10

**Result: deployed and verified through both real Portal entry points.** User Web and Teacher Web on `zhf@192.168.1.8` run `20261210c`. API services, authentication configuration, business records and object storage were not modified.

## Scope and authorization

The reported print output contained broken images, excessive estimated pages and inconsistent page backgrounds. The user authorized automated browser checks, then explicitly approved committing this fix and deploying the verified local frontend package to the two test Web containers as an exception to the published-RC requirement. No RC registry artifact was published, no production deployment occurred, and no source was pushed to Gitee. This exception does not establish a new default release workflow.

The source candidate is local commit `0db610bef1dd3341f9ec9c66fb51130b088afa5e` in the existing Ruoyu.Study working tree. It preserves the existing local commits and unrelated `.pi/` directory. The independent `Ruoyu.Study-worksheet-print` feature branch was not modified or deployed.

## Fix

- Protected question images are read using the authenticated Portal fetcher, validated, decoded and converted to temporary blob URLs before printing. Teacher-relative image links use the same authenticated path. Failed reads and corrupt images stop printing with a question-specific message and preserve the selection for retry or deselection.
- At most four protected image reads run concurrently. The preparation timeout is bounded. Unmount aborts owned reads; temporary URLs are revoked after printing or cancellation.
- The print document is teleported outside the Portal layout. Print-only CSS removes application layout constraints and theme backgrounds, sets A4 with 14 mm margins and white backgrounds, and uses actual browser page counters.
- Grade/subject groups flow by rendered content size instead of the former character/image-count page estimate. Long questions can continue onto another page. Numbering follows print order. Existing marks and answers embedded in stored source images remain visible.

## Artifacts and running identities

| Field | Evidence |
|---|---|
| Package | `web-candidate.tar.gz`, 31,371,056 bytes |
| Package SHA-256 | `790c77befa975f9174c8a5673eb619d2dafa45357b676720525459f6adce0d12` |
| Test release directory | `~/docker/ruoyu/releases/worksheet-print-fix-20261210T034915Z/` |
| User Web | `ruoyu.user.web:20261210c`, image ID `sha256:dd9dbc2d4e89ed963893ece0c0d987c38cc6b372bd9aa41963de09ee24e4190f` |
| User container / entry | `82f0e88b7680d169ff079f0621bfdbe3ec509707de5f411bef1e66f004abab37`, `http://192.168.1.8:8001/` |
| Teacher Web | `ruoyu.teacher.web:20261210c`, image ID `sha256:4dc28b49b6d0fdf2fdebb522e2edd7f25dc73ff2a1618bd014fb31e4315e7599` |
| Teacher container / entry | `74b669b5a475c4373daf3b76c68376a78dc0ee1d1e29f8372981df4f67c1020f`, `http://192.168.1.8:8002/teacher/` |

The package was checksummed before extraction. Both images package the exact verified frontend bytes on the existing Nginx base images. Both running images carry the candidate revision and package checksum labels. Startup scripts pin the new image tags. Served HTML and every referenced entry script, preload script and stylesheet matched the package bytes: five User Web and four Teacher Web checks. Environment values, commands, entry points, users, working directories, bind mounts, port bindings, networks and restart policies matched the previous containers. All unrelated running container IDs were unchanged. Both new containers were running with zero restarts at final readback.

## Verification

- `node --test tests/frontend/mistake-worksheet-print.test.cjs tests/frontend/conversation-images.test.cjs`: **11 passed**. Coverage includes authenticated reads, rejected images, decode failures, teacher-relative links, URL cleanup, grouped numbering and cancellation.
- Both Portal `npm run build` commands passed, including TypeScript checks. `git diff --check` passed before committing.
- Synthetic browser tests exercised the real builds for both Portals using 15 questions, 18 authenticated image reads, two grade groups, and a long question spanning pages. Each produced nine A4 pages. All selected question markers and all 100 sentences of the long question were retained after excluding generated page counters from PDF text extraction. Every page had a white background; rendered first/last pages were inspected. Failed image requests blocked printing and left the selection editable.
- Before deployment, a locally served candidate using the real test Teacher BFF successfully printed the test account's two confirmed questions and two images. This was candidate verification, not deployment acceptance.
- **After deployment, local asset overrides were removed.** Real Teacher and Student test logins each opened the actual deployed print interface, read the same two confirmed questions and two authenticated images, and generated a one-page A4 PDF with white backgrounds and no failed question-image responses. Rendered deployed output was inspected.
- The automated browser intercepted `window.print` to keep the prepared document available, then generated and inspected PDFs using Chromium's print engine. It did not operate a physical printer or save through the native OS print dialog.
- Teacher Portal logged an enum-options warning and two unrelated HTTP 404 responses during browser verification. They did not block the tested list, image or print flows and remain outside this fix.

Local verification outputs are under `/tmp/ruoyu-print-verification-20261210/`, including `fixture-user.pdf`, `fixture-teacher.pdf`, `live-user-deployed.pdf`, `live-teacher-deployed.pdf` and rendered first/last-page PNGs. They are verification artifacts, not new business records. The user's original full 51-page selection was not available through the test account and was not individually rechecked.

## Recovery and operational notes

The first replacement attempt returned HTTP 403 for JavaScript because restrictive staging directory permissions had entered the image. The script automatically restored the original Teacher Web container; User Web had not switched. Both previous entry pages returned HTTP 200 after recovery. Staging permissions were corrected for public assets only, and Nginx-user readability checks were added before stopping either service. A subsequent preflight also corrected handling of User Web's absolute asset URLs; no service switched during that preflight failure.

The successful deployment retains stopped recovery containers:

- `ruoyu-user-web-before-printfix-20261210T034915Z`
- `ruoyu-teacher-web-before-printfix-20261210T034915Z`

Original startup scripts and container inspection files are in the owner-only release directory. To recover, stop and rename the affected new Web container, restore its saved startup script, rename the corresponding retained container to its original service name and start it. No schema restoration is needed because the change contains only static Web assets. Keep one running instance per service; never start the retained container alongside the replacement. The first failed candidate is also retained stopped for diagnosis.
