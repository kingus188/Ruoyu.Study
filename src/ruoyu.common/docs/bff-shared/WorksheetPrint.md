# Worksheet print image copies

Both Portal BFFs expose authenticated POST /api/mistake/{id}/images/{index}/print?studentId=...&size=medium. The existing image action performs the same account/student/item/subject checks before reading the selected source from Emenda. GET keeps returning the original bytes. POST calls WorksheetPrintImageClient and returns a transient image/png with Cache-Control: no-store. No source image, mistake, database record or object-store object is updated.

## Server configuration

Set WorksheetPrint:BaseUrl, WorksheetPrint:ApiKey and WorksheetPrint:Model in both API services (WorksheetPrint__... environment variables). Use a server-side secret reference for the key; never put these credentials into browser assets or Git. The verified provider supports OpenAI-compatible /images/edits with model gpt-image-2, multipart image, quality=high, size=auto and output_format=png. No new dependency or database migration is required.

The client accepts PNG/JPEG/WebP input up to 16 MiB and only a single base64 PNG output up to 16 MiB / 32 million pixels. It does not follow redirects or provider-returned URLs. Each API process permits two concurrent edits, rejects excess calls with 429, applies a 180-second deadline and does not retry paid requests automatically. Unconfigured service returns 503; upstream/invalid output returns 502; timeout returns 504. The UI blocks printing on failure and lets the user retry or deselect the affected question.

## Accuracy and verification

The editing prompt removes prior student working, answers, scores and correction marks while preserving printed conditions, necessary diagrams, labels and dimensions. Generative image editing cannot guarantee mathematical fidelity for every image; print preview requires user review. No historical answer or answer-key field is included by the worksheet template.

Checks: provider contract/output validation tests in shared WorksheetPrintImageClientTests; real-Program student tests for authentication, ownership, successful cleaned bytes, original-image preservation and access revocation; teacher staff authorization tests include the new POST route. Real gateway probes removed blue working and red marks from a geometry sample while preserving A/B/C, 6 cm, 8 cm and the right-angle marker, and removed the historical answer from a test-account arithmetic image. Browser fixture tests used those exact returned PNGs in both built Portals, verified white A4 output and failure blocking.

## Candidate provenance (2026-12-10)

The API candidate starts at f58237445375b7cbee7310ab8c1a8a03c1bda3ad, the source recorded by the running 20261209c release. Only the print endpoint, provider client, DI registration, tests and this document are added in the isolated fix/worksheet-print-copy-api worktree. This avoids rolling the current APIs back to the older frontend working branch. The Web candidate is based on the already deployed print-fix source 72e74eef.

The maintainer explicitly approved the expanded test deployment on 2026-12-10. Both APIs and both Webs now run 20261210d under the approved fixed-package exception, with server-side model configuration and 210-second proxy read timeouts. Actual test-account browser printing passed on both Portals, and original image bytes remained unchanged. Previous containers/configuration are retained for rollback; see the [deployment record](../../../../docs/deploy-test/2026-12-10-clean-worksheet-print.md) for exact artifact identities, recovery and acceptance limits.
