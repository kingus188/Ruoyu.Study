# Reflowed worksheet printing

Both Portal BFFs expose authenticated `POST /api/mistake/{id}/images/{index}/print-figure?studentId=...&size=medium`. The image action checks account, student, item and applicable subject scope before reading the indexed crop from Emenda. GET continues to return the original bytes. The POST returns a transient `image/png` with `Cache-Control: no-store`: only the necessary printed figures and labels, or a white PNG for a crop without figures. The prior `/print` route is not an alias: the two routes have different output contracts. No source image, mistake, database record or object-store object is updated.

## Server configuration

Set WorksheetPrint:BaseUrl, WorksheetPrint:ApiKey and WorksheetPrint:Model in both API services (WorksheetPrint__... environment variables). Use a server-side secret reference for the key; never put these credentials into browser assets or Git. The verified provider supports OpenAI-compatible /images/edits with model gpt-image-2, multipart image, quality=high, size=auto and output_format=png. No new dependency or database migration is required.

The client accepts PNG/JPEG/WebP input up to 16 MiB and only a single base64 PNG output up to 16 MiB / 32 million pixels. It does not follow redirects or provider-returned URLs. Each API process permits two concurrent edits, rejects excess calls with 429, applies a 180-second deadline and does not retry paid requests automatically. Unconfigured service returns 503; upstream/invalid output returns 502; timeout returns 504. The UI blocks printing on failure and lets the user retry or deselect the affected question.

## Accuracy and verification

Both Portals typeset the saved question text and choices in reading order, replace the original leading question number, and place any extracted figures below the text. When the list omits the transcription, the UI loads it from the authenticated mistake detail. Missing or unreadable text, a missing figure for an explicit figure reference, and image preparation errors block printing; the original crop is never used as a fallback. Historical answers, answer keys and explanations are excluded.

Figure extraction uses generative image editing, not lossless cropping. Check the original wording, figures and labels in browser print preview. The figure reference check recognizes common cues; it does not prove that every figure or label was preserved. The deployment below verified the previous whole-image cleanup only, not the reflowed worksheet.

## Candidate provenance (2026-12-10)

The API candidate starts at f58237445375b7cbee7310ab8c1a8a03c1bda3ad, the source recorded by the running 20261209c release. Only the print endpoint, provider client, DI registration, tests and this document are added in the isolated fix/worksheet-print-copy-api worktree. This avoids rolling the current APIs back to the older frontend working branch. The Web candidate is based on the already deployed print-fix source 72e74eef.

The maintainer explicitly approved the expanded test deployment on 2026-12-10. Both APIs and both Webs now run 20261210d under the approved fixed-package exception, with server-side model configuration and 210-second proxy read timeouts. Actual test-account browser printing passed on both Portals, and original image bytes remained unchanged. Previous containers/configuration are retained for rollback; see the [deployment record](../../../../docs/deploy-test/2026-12-10-clean-worksheet-print.md) for exact artifact identities, recovery and acceptance limits.
