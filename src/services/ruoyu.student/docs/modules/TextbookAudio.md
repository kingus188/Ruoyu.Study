# Textbook audio read adapter

Student consumes Lexarbor's public textbook recording catalog and short-lived playback links. Lexarbor owns the books, units, tracks, publication and objects. These read-only routes need no vocabulary plan, words or meanings and create no Student, question, attempt, memory card, plan-day, check-in or Homework records. Existing book/unit browsing remains under `/api/vocabulary/catalog`; textbook recordings are independent of question pronunciation and its answer gate.

## Trusted internal requests

Student remains an internal trusted-consumer service under [ADR-0019](../../../../../docs/adr/0019-vocabulary-learning-context.md). The [User Portal boundary](../../../../user_portal/docs/modules/TextbookAudio.md) authenticates the account and checks its student linkage on every request. Restrict direct Student and Lexarbor access to the trusted network.

| GET path | Result data |
| --- | --- |
| `/api/textbook-audio/books/{bookId}/units/{unitId}/tracks?studentId=...&page=1&size=20` | `items,totalCount,totalPage` |
| `/api/textbook-audio/books/{bookId}/units/{unitId}/tracks/{trackId}/playback?studentId=...` | `trackId,url,expiresAt` |

IDs are trimmed, nonempty opaque strings, individually encoded as path segments. Exactly one nonempty GUID `studentId` is required. Omitted page/size default to 1/20; page must be at least 1 and size 1–100. Repeated values, including case variants, nondecimal/overflowing paging, and invalid IDs return 400 before Lexarbor is called. Playback validates any supplied page/size by the same rule. Unknown query values are discarded.

A track contains exactly `id,bookId,unitId,title,displayOrder,durationSeconds,version`. Required identities, title and version must be nonempty; ownership must match the requested book/unit, order must be a nonnegative integer, and duration a positive finite number. Required integer counts, page count and item count must agree with the requested page/size. A legal empty unit is a successful empty page; a page beyond the end is also empty. Unknown upstream fields, including internal object positions and playback URLs on lists, are discarded.

Playback contains exactly `trackId,url,expiresAt`: the requested track, an absolute HTTP(S) URL and an explicitly UTC ISO timestamp (`Z` or `+00:00`). Missing, null or wrongly typed fields fail safely. Student returns `{success:true,data}`; errors contain `{success:false,code,message}` with fixed English messages.

| HTTP | code | Meaning |
| --- | --- | --- |
| 400 | `TEXTBOOK_AUDIO_INVALID_REQUEST` | Invalid consumer input; zero Lexarbor calls |
| 404 | `TEXTBOOK_AUDIO_NOT_FOUND` | Missing book, missing/cross-book unit, or missing/cross-unit/hidden/fileless/unpublished track |
| 422 | `TEXTBOOK_AUDIO_BOOK_DISABLED` | Book disabled |
| 429 | `TEXTBOOK_AUDIO_RATE_LIMITED` | Public upstream budget exhausted; positive Retry-After within 86400 seconds is forwarded (HTTP date converted to seconds) |
| 503 | `TEXTBOOK_AUDIO_UNAVAILABLE` | Audio disabled, selected object missing/denied, upstream failure/unexpected status, invalid JSON/DTO/URL/UTC, timeout, network/read failure or missing configuration |

No raw upstream body, message, provider exception or storage location is exposed. Caller cancellation during HTTP send/body read propagates; it is not an empty success or a dependency error. A separate cookie-free, nonredirecting HTTP transport uses the existing `Lexarbor:BaseUrl` and five-second deadline, including body reading. Only anonymous GETs to `/api/vocabulary-books/{bookId}/units/{unitId}/audio-tracks` and its `/{trackId}/playback` suffix are sent; no studentId, user token, app secret or browser cookie goes to Lexarbor. Existing vocabulary transport and error mappings remain unchanged.

## Link lifetime, privacy and rollback

All textbook route responses, including authentication/routing/validation failures, carry `Cache-Control: no-store` from middleware registered before authentication. Signed links are passed only through Student and BFF to the authorized browser's current player. They must not be logged, persisted, cached in browser storage or sent to analytics. Student and BFF neither fetch media bytes nor provide an MP3 proxy. The browser needs a reachable HTTPS public storage endpoint on HTTPS pages and requests a fresh link on demand.

Lexarbor authorizes a captured snapshot. A replacement/hide/delete after that read can leave a previously issued link usable until expiry; new requests recheck upstream state. There is no immediate revocation, cross-request snapshot, byte-availability or device-support guarantee, listening history, schema change, migration, new configuration key or dependency. Rollback removes the additive routes/UI only and preserves stored recordings and learning data. Verify the deployed Lexarbor version supports the [public contract](https://github.com/philfanzhou/Lexarbor/blob/main/docs/api/TextbookAudio.md#public-track-list-and-playback) before rollout; real media/deployment acceptance is separate from HTTP fixture coverage.

## Verification

The [real deployment case](../../../../../docs/deploy-test/TextbookAudio.md)
uses genuine SignaCore, Lexarbor, private S3, HTTPS and the current Student/BFF
routes. Run it explicitly through `tests/e2e/run.sh 05-textbook-audio.py` with
owned inputs; its browser/storage evidence is separate from these HTTP fixtures.

`src/Tests/Vocabulary/TextbookAudioHttpTests.cs` runs the real mapped Student HTTP routes with a fake Lexarbor transport and no learning/database registrations, covering metadata/playback projection, empty/audio-only units, pagination, IDs, status mapping, malformed fields, cancellation and privacy. Existing vocabulary audio, new-word, scoring and statistics suites remain the regression boundary.

From `src/services/ruoyu.student/src`: `dotnet build Ruoyu.Study.Student.sln --configuration Release` and `dotnet test Ruoyu.Study.Student.sln --configuration Release`. Also run the repository quick check documented in `AGENTS.md` with fresh required provider fixtures. Never treat unavailable fixture coverage as passed.
