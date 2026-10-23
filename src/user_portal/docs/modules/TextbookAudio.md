# Student textbook audio

The authenticated User Portal BFF exposes the Student [textbook audio contract](../../../services/ruoyu.student/docs/modules/TextbookAudio.md) at the same `/api/textbook-audio` paths. That document owns the route fields, ordering, Doctheca mappings, link lifetime and deployment requirements ([ADR-0021](../../../../docs/adr/0021-textbook-audio-from-doctheca.md)).

| GET path | Access |
| --- | --- |
| `/api/textbook-audio/documents?studentId=` | Bearer + student linkage |
| `/api/textbook-audio/documents/{documentId}/structure?studentId=` | Bearer + student linkage |
| `/api/textbook-audio/nodes/{nodeId}/audio?studentId=` | Bearer + student linkage |
| `/api/textbook-audio/nodes/{nodeId}/audio/{audioId}/playback?studentId=` | Bearer + student linkage |
| `/api/textbook-audio/nodes/{nodeId}/audio/{audioId}/content?token=` | Anonymous; the token is the capability |

Every JSON request requires authentication and one valid nonempty GUID `studentId`. The BFF resolves the authenticated account's current linked students and forwards only the verified canonical GUID. A removed/unlinked student is rejected on the next request, even after an earlier success. Invalid or repeated studentId and non-canonical IDs return stable 400 `TEXTBOOK_AUDIO_INVALID_REQUEST` before authorization lookup or Student HTTP. Missing login returns 401; failed linkage returns 403 `STUDENT_FORBIDDEN`; neither sends an audio request to Student.

The content route is anonymous because a media element cannot send the Portal bearer token. Authorization happens when the playback link is issued; the short-lived Doctheca token in that link is rechecked by Doctheca on every byte request. The route accepts only canonical node/audio IDs and exactly one token: a missing or repeated token is 400, and an empty, oversized or non-base64url token is 404, both without calling Student. It accepts no studentId, address or storage location; other query values are discarded.

JSON reads use the textbook-specific client on `StudentService:Url` with a five-second send/read deadline, no cookies or redirects, and no user JWT, Identity app secret, original query string or request body. Student DTOs are independently validated and rebuilt from the exact field whitelists, including nested structure nodes up to Doctheca's 50 levels. A playback `url` must be exactly this Portal's same-origin content path for the requested node and audio with one valid token, and `expiresAt` an explicit UTC timestamp. Unknown fields are discarded. Malformed responses and network/read/timeout failures are safe 503 `TEXTBOOK_AUDIO_UNAVAILABLE`; caller cancellation propagates and stops further I/O.

Byte requests use a separate client that waits up to 45 seconds for response headers and has HttpClient request logging removed because its URL carries the token. Only one well-formed single `Range` is forwarded. 200/206 must carry an allowed audio type and are relayed with type, length, `Content-Range` and `Accept-Ranges`; 416 is relayed without a body. A failure after bytes start aborts the connection instead of appending JSON. The BFF never caches, transcodes or persists bytes.

BFF errors use `{success:false,errorCode,message}`. Student 400/404 keep their `TEXTBOOK_AUDIO_*` code and fixed message; every other Student status becomes 503. It never copies Student/provider messages, storage details or tokens. All textbook responses carry `Cache-Control: no-store`, `X-Content-Type-Options: nosniff` and `Referrer-Policy: no-referrer` from middleware before authentication, including 401/403, framework/routing/validation errors and successful bytes. Keep framework request diagnostics at Warning or higher and keep content query strings out of reverse-proxy access logs.

A link already held by a browser can remain usable until its Doctheca expiry after linkage changes; content changes are refused on the next byte request. No learning record, database table or dependency is added. Rollback removes the routes and preserves existing learning data. Question pronunciation, its answer gate and existing vocabulary errors remain unchanged.

## Browser directory and player

> **Migration pending.** The browser player below still calls the removed `books/{bookId}/units/{unitId}/tracks` routes, so the “教材录音” section is unavailable until the frontend migrates to the routes above (ADR-0021). It was already unavailable after Lexarbor#323. The behavior below describes the existing player, which the migration keeps (renewal, release, controls), moving the entry to the “听课文” daily module.

The existing main pages remain in place. 背单词 on the “日常” page has four local sections:
“今日 / 计划 / 统计 / 教材录音”. `TextbookAudio` and `useTextbookAudio` read
the book/unit catalog directly through `useAuth.apiFetch`, without loading or
creating a vocabulary plan. Units with zero words are selectable. Books and
units require an explicit choice; the track list uses pages of 20 and retains
the server's order and counts. Loading, empty content and request failures are
separate states. Missing/hidden content (404), disabled books (422), quota
refusals (429), authorization failures and temporary dependency failures offer
selection or retry, without treating an error as an empty directory.

Only clicking a track obtains a playback link. The native `HTMLAudioElement`
provides play, pause, stop, seek, speeds 0.75/1/1.25/1.5/2 (default 1) and
single-track loop (default off). Explicit previous/next follows directory
order across pages, without wrapping. Neither entering nor ending a track
starts another track. Metadata supplies the actual duration when available;
before that, the directory duration is shown. Controls use native labeled
buttons, selects, checkbox and range input, with visible keyboard focus and
wrapping mobile layout.

The current playback attempt can renew once when a link is already expired
or the native player reports a network error. A renewed link must identify
the selected track, have an absolute HTTP(S) URL and a future UTC expiry.
The latest seek position, speed, loop and paused/playing intent are restored
after the replacement's metadata arrives. Pause and seek while a link is
pending remain effective; stop cancels it. Browser play refusal is visible
and needs another click, without renewal or a false playing state. Other
media failures remain visible and retryable; a new explicit track click
starts a new attempt. There is no background retry or automatic playlist.

Book/unit/page/track changes, student changes, logout and unmount invalidate
owned requests and callbacks before aborting requests and detaching media
handlers, pausing, clearing `src` and loading the empty player. Late HTTP,
JSON, metadata, media-error and play-promise completions cannot restore an
old player. Only one player is active. Selection, progress and signed links
stay in page memory, with no storage, console or analytics writes. The native
media request is separate from authenticated `apiFetch`; it has no Portal
Bearer header and uses anonymous cross-origin mode. The public media origin
must allow browser CORS and be reachable from the user's device; HTTPS pages
need HTTPS media. Real origin/identity/storage and device acceptance remain
deployment checks, including the existing expiry/revocation limits above.

## Verification

The [real deployment case](../../../../docs/deploy-test/TextbookAudio.md)
(`tests/e2e/run.sh 05-textbook-audio.py`) still targets the removed Lexarbor
upload and catalog contract. It is rewritten together with the frontend
migration; until then real Doctheca, storage, identity and device playback are
unverified.

`backend/Tests/TextbookAudioBoundaryTests.cs` uses the actual User Portal Program with fake Student HTTP, capturing outgoing paths/ranges/credentials and logs. It verifies authentication and per-request linkage on every JSON route, canonical ID injection, whitelist projections including a 50-level tree, strict playback-link/UTC validation, safe status/errors, deadlines and cancellation, the anonymous token-only content route, single-range forwarding, 416, non-audio refusal, post-start abort, private headers on every outcome and the absence of tokens in logs. This proves the BFF boundary, not real storage, identity deployment or physical-device playback.

From `src/user_portal/backend`: `dotnet build UserPortal.sln --configuration Release` and `dotnet test UserPortal.sln --configuration Release`. Run the repository quick check with fresh required provider fixtures as described in `AGENTS.md`.

For the frontend, run `npm ci` and `npm run build` in `frontend/`, then
`node --test tests/frontend/textbook-audio.test.cjs` from the repository root.
The focused tests execute the production composable and compile/render the
actual Vue component with controlled HTTP and Audio substitutes. They cover
the selection/player event model, cross-page order, one renewal, latest
intent/seek, stale responses/events, failures, labels and media release.
Keep existing vocabulary-learning and login regressions passing.

With the existing external Playwright runtime available,
`node tests/frontend/textbook-audio.browser.cjs` serves the actual production
build on a dynamic loopback port and runs native Chromium media and mobile/
desktop viewport checks. The generated tone's provenance is in
`tests/frontend/fixtures/textbook-audio/README.md`. Set
`TEXTBOOK_AUDIO_SCREENSHOT_DIR` to retain rendered screenshots. The standalone
fixture and controls are described in the [frontend testing entry](../../../../tests/frontend/README.md#textbook-audio).
These controlled responses and real MP3 decoding/playback do not establish
real SignaCore/Lexarbor/private storage, physical phone, Safari or iOS support.
