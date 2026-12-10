# Reflowed worksheet printing

Both Portal BFFs expose authenticated `POST /api/mistake/{id}/images/{index}/print-figures?studentId=...&size=medium`. The image action checks account, student, item and applicable subject scope before reading the indexed crop from Emenda. GET continues to return the original bytes. POST returns `204` only for an explicitly text-only crop, or `200 image/png` containing the selected regions from the original image in reading order. Both responses are `Cache-Control: no-store`. The retired `/print` and `/print-figure` routes are not aliases. No source image, mistake, database record or object-store object is updated.

## Server configuration

Set `WorksheetPrint:BaseUrl`, `WorksheetPrint:ApiKey` and `WorksheetPrint:VisionModel` in both API services. Use a server-side secret reference for the key. The endpoint must support OpenAI-compatible `/chat/completions`, base64 image input and JSON-object output. The previous `WorksheetPrint:Model` image-edit setting does not configure the locator. Verify the chosen model on real text-only, geometric and marked-up questions before rollout. No new package or database migration is required.

The existing bounded image decoder accepts single-frame PNG/JPEG/WebP up to 10 MiB and 16 million pixels. The locator returns at most eight disjoint rectangles in displayed-image coordinates. The BFF rejects invalid coordinates, overlaps, whole-source coverage and explicit uncertainty rather than printing an incomplete or duplicate question. It crops the corresponding pixels without resizing or redrawing and limits the result to 16 MiB and 16 million pixels. It does not follow redirects or provider-returned URLs. Each API process permits two concurrent operations with a 180-second deadline and no automatic retries. Unconfigured service returns 503; malformed or failed upstream output returns 502; uncertain or unsafe crops return 422; timeout returns 504.

## Accuracy and verification

Both Portals typeset the saved question text and choices in reading order, replace the original leading question number, and place any extracted figures below the text. When the list omits the transcription, the UI loads it from the authenticated mistake detail. Missing or unreadable text, a missing figure for an explicit figure reference, and image preparation errors block printing; the original crop is never used as a fallback. Historical answers, answer keys and explanations are excluded.

The model locates figures but does not generate or alter their pixels. Its boxes can still miss labels, select adjacent text, or fail to recognize a figure; check wording and figures in preview. A blank PNG is treated as an invalid response, not as evidence that a figure was unnecessary. The deployment below verified only the earlier whole-image cleanup.

## Candidate provenance (2026-12-10)

The API candidate starts at f58237445375b7cbee7310ab8c1a8a03c1bda3ad, the source recorded by the running 20261209c release. Only the print endpoint, provider client, DI registration, tests and this document are added in the isolated fix/worksheet-print-copy-api worktree. This avoids rolling the current APIs back to the older frontend working branch. The Web candidate is based on the already deployed print-fix source 72e74eef.

The maintainer explicitly approved the expanded test deployment on 2026-12-10. Both APIs and both Webs now run 20261210d under the approved fixed-package exception, with server-side model configuration and 210-second proxy read timeouts. Actual test-account browser printing passed on both Portals, and original image bytes remained unchanged. Previous containers/configuration are retained for rollback; see the [deployment record](../../../../docs/deploy-test/2026-12-10-clean-worksheet-print.md) for exact artifact identities, recovery and acceptance limits.
