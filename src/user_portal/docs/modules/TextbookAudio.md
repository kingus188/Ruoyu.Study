# Student textbook audio

The authenticated User Portal BFF exposes the Student [textbook audio contract](../../../services/ruoyu.student/docs/modules/TextbookAudio.md) at the same `/api/textbook-audio` paths. That document owns the route fields, pagination, upstream mappings and link lifetime. Existing `/api/vocabulary/catalog/books` and book-unit browsing can supply selection without creating a vocabulary plan; audio-only units are valid. The browser player is a separate consumer.

Every request requires authentication and one valid nonempty GUID `studentId`. The BFF resolves the authenticated account's current linked students and forwards only the verified canonical GUID. A removed/unlinked student is rejected on the next request, even after an earlier success. Invalid or repeated studentId/page/size and blank IDs return stable 400 `TEXTBOOK_AUDIO_INVALID_REQUEST` before authorization lookup or Student HTTP. Missing login returns 401; failed linkage returns 403 `STUDENT_FORBIDDEN`; neither sends an audio request to Student.

The textbook-specific HTTP client uses existing `StudentService:Url`, a five-second send/read deadline, no cookies or redirects, and no user JWT, Identity app secret, original query string or request body. It individually encodes trimmed opaque IDs and sends only canonical studentId plus validated list pagination. Student DTOs are independently validated and rebuilt from the exact list/playback field whitelist. Unknown fields are discarded. Malformed responses and network/read/timeout failures are safe 503 `TEXTBOOK_AUDIO_UNAVAILABLE`; caller cancellation propagates and stops further I/O.

BFF errors use `{success:false,errorCode,message}`. Student 400/404/422/429/503 remain distinct with their `TEXTBOOK_AUDIO_*` code and fixed message; positive bounded Retry-After is preserved on 429. It never copies Student/provider messages or internal positions. All textbook responses are `no-store` from middleware before authentication, including 401/403, framework/routing/validation errors, quota refusals and successful playback.

The playback URL is returned only to the authorized current browser player and is neither logged nor stored. Browser media comes directly from the public object endpoint; BFF/Student never download MP3 bytes. HTTPS reachability, refresh on demand and expiry handling belong to the consumer. A signed URL already held by a browser can remain usable until expiry after linkage/content changes; this API cannot revoke it immediately. No learning record, database table, configuration key or dependency is added. Rollback removes the additive route/UI and preserves existing learning data and recordings. Question pronunciation, its answer gate and existing vocabulary errors remain unchanged.

## Browser directory and player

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
exercises the actual admin upload and User login/player chain with genuine
identity, private S3, HTTPS, wall-clock expiry and owned storage faults. Select
`tests/e2e/run.sh 05-textbook-audio.py` explicitly with its private owned inputs;
report physical devices and viewport emulation separately.

`backend/Tests/TextbookAudioBoundaryTests.cs` uses the actual User Portal Program with fake Student HTTP, capturing outgoing paths/credentials and logs. It verifies authentication and per-request linkage, canonical ID injection, no-plan/empty catalogs, paging, whitelist projections, safe status/errors, strict URL/UTC validation, cancellation during send/read and no-store on authentication/framework failures. This proves the BFF boundary, not real storage, identity deployment or physical-device playback.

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
