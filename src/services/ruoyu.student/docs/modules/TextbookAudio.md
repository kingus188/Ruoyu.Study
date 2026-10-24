# Textbook audio read adapter

Student consumes Doctheca's internal read API for textbook recordings ([ADR-0021](../../../../../docs/adr/0021-textbook-audio-from-doctheca.md)). Doctheca owns documents, structure trees, audio files, node links and objects. These read-only routes need no vocabulary plan and create no Student, question, attempt, memory card, plan-day, check-in or Homework records. Lexarbor no longer provides textbook recordings (Lexarbor#323); word pronunciation is unchanged.

## Trusted internal requests

Student is an internal trusted-consumer service under [ADR-0019](../../../../../docs/adr/0019-vocabulary-learning-context.md). The [User Portal boundary](../../../../user_portal/docs/modules/TextbookAudio.md) authenticates the account and checks its student linkage on every JSON request. Restrict direct Student and Doctheca access to the trusted network.

| GET path | Doctheca call | Result data |
| --- | --- | --- |
| `/api/textbook-audio/documents?studentId=` | `/internal/v1/documents?hasAudio=true&pageSize=100[&pageToken=]` | `items[]: id,title,subject,grade,audioCount` |
| `/api/textbook-audio/documents/{documentId}/structure?studentId=` | `/internal/v1/documents/{id}/structure` | `documentId,nodes[]: id,levelName,name,path,audioCount,children` |
| `/api/textbook-audio/nodes/{nodeId}/audio?studentId=` | `/internal/v1/structure-nodes/{nodeId}/audio` | `nodeId,items[]: id,fileName,contentType,sizeBytes` |
| `/api/textbook-audio/nodes/{nodeId}/audio/{audioId}/playback?studentId=` | same node audio list | `audioId,url,expiresAt` |
| `/api/textbook-audio/nodes/{nodeId}/audio/{audioId}/content?token=` | `/internal/v1/structure-nodes/{nodeId}/audio/{audioId}/content?token=` | audio bytes (200/206/416) |

IDs are canonical hyphenated nonempty GUIDs (`D` format, any hex case); responses use lowercase. The four JSON routes require exactly one nonempty GUID `studentId`; repeated (including case variants) or invalid values and invalid IDs return 400 before Doctheca is called. Unknown query values are discarded.

- **Documents.** Student follows Doctheca's cursor pages (at most 20 pages of 100) and returns the complete list ordered by title (ordinal), then ID. A document whose `audioCount` is 0 is omitted. More pages, an empty/oversized token or malformed items fail with 503.
- **Structure.** Only nodes with direct audio and their ancestors are returned; `audioCount` counts audio linked directly to that node. Trees up to Doctheca's 50 nested levels are supported. Sequence, page and level-ID fields are discarded.
- **Node audio.** Items keep Doctheca's order. Content types are limited to `audio/mpeg`, `audio/mp4`, `audio/wav`, `audio/ogg` and `audio/flac`; size must be positive. Playback links are never returned by this route.
- **Playback.** Each call re-reads the node audio list, so every click receives a fresh Doctheca token. Student accepts only Doctheca's documented root-relative link `{PathBase}/internal/v1/structure-nodes/{nodeId}/audio/{audioId}/content?token=<base64url>` for exactly the requested node and audio, with a single token parameter of at most 2048 characters; anything else is 503. The returned `url` is rewritten to the content route above (`/api/textbook-audio/nodes/.../content?token=...`), which the Portal serves at the same path. `expiresAt` must be an explicit UTC timestamp. Audio outside the node is 404.
- **Content.** No studentId exists because a media element cannot add one; the token is the playback capability and Doctheca rechecks expiry and current node membership on every request. A missing or repeated token is 400; an empty, oversized or non-base64url token is 404 without calling Doctheca. Only one well-formed single `Range` (`bytes=a-`, `bytes=a-b`, `bytes=-n`) is forwarded; other range values are ignored. 200/206 must carry an allowed audio type and are relayed with `Content-Type`, `Content-Length`, `Content-Range` and `Accept-Ranges: bytes`; 416 is relayed with its `Content-Range` and no body. A failure after bytes start aborts the connection and never appends JSON. Student does not cache, transcode or persist bytes.

Responses are `{success:true,data}`; errors are `{success:false,code,message}` with fixed English messages.

| HTTP | code | Meaning |
| --- | --- | --- |
| 400 | `TEXTBOOK_AUDIO_INVALID_REQUEST` | Invalid consumer input; zero Doctheca calls |
| 404 | `TEXTBOOK_AUDIO_NOT_FOUND` | Doctheca `DOCTHECA_INTERNAL_{DOCUMENT,STRUCTURE,NODE,RESOURCE,AUDIO}_NOT_FOUND`, audio outside the node, or an invalid token |
| 503 | `TEXTBOOK_AUDIO_UNAVAILABLE` | Missing/invalid `Doctheca:BaseUrl`; internal API disabled (`DOCTHECA_INTERNAL_NOT_FOUND`) or any other 404; audio unavailable; upstream 400/5xx/unexpected status; invalid JSON, fields, link, media type or UTC; page limit; timeout; network/read failure |

No raw upstream body, message, provider exception, token or storage location is exposed. Caller cancellation propagates; it is not an empty success or a dependency error.

## Transport, link lifetime and privacy

`Doctheca:BaseUrl` (Consul/environment/appsettings, empty default) is the Doctheca base address including any PathBase. Two cookie-free, nonredirecting transports send only anonymous GETs; no studentId, user token, app secret or browser cookie reaches Doctheca. JSON reads have a five-second deadline that includes the body. Byte requests wait up to 40 seconds for response headers (Doctheca bounds its own storage read at 30 seconds); the body is then bounded by the caller. The byte transport has HttpClient request logging removed because its URL carries the token.

All textbook responses, including validation and routing failures, carry `Cache-Control: no-store`, `X-Content-Type-Options: nosniff` and `Referrer-Policy: no-referrer` from middleware registered before authentication. Tokens and links must not be logged, persisted, cached in browser storage or sent to analytics: keep framework request diagnostics (`Microsoft.AspNetCore`) at Warning or higher and keep `/api/textbook-audio/*/content` query strings out of reverse-proxy access logs.

Doctheca tokens are process-local: a Doctheca restart invalidates them early and they are not shared across instances. Their lifetime is Doctheca's `DocumentAudio:PlaybackLinkSeconds` (default 300; 1800 is recommended for long recordings). A deletion or unlink after a request's final admission can let that one stream finish; the next request is refused. There is no listening history, schema change, migration or dependency. Rollback removes the routes only and preserves learning data; the previous Lexarbor routes cannot return because Lexarbor removed them.

## Deployment requirements

Use Doctheca v0.1.2 or later (it includes the `hasAudio` filter and `audioCount` fields from Doctheca#122). Its internal API is always on and audio works whenever internal S3 settings are complete; the former `InternalApi:Enabled` and `DocumentAudio:Enabled` switches were removed in Doctheca#127. Block `/internal/*` at public ingress so only the internal network reaches it. Books built from a structure without source text (Doctheca#128) are listed and played like any other document; their tree nodes carry null range and page fields, which Student does not read.

## Verification

`src/Tests/Vocabulary/TextbookAudioHttpTests.cs` runs the real mapped Student routes and the production `AddTextbookAudio` registrations with a fake Doctheca transport and no learning/database services. It covers document paging, ordering and limits; structure pruning and 50-level depth; whitelists; link-form validation and rewriting; IDs, studentId and token validation; status/error mapping; malformed fields; missing configuration; byte relay, single-range forwarding, 416, non-audio refusal and post-start abort; timeouts; cancellation; and the absence of tokens in logs.

From `src/services/ruoyu.student/src`: `dotnet build Ruoyu.Study.Student.sln --configuration Release` and `dotnet test Ruoyu.Study.Student.sln --configuration Release` (database tests need `STUDENT_SCAN_TEST_CONNECTION`). The real-deployment case in [deploy-test/TextbookAudio.md](../../../../../docs/deploy-test/TextbookAudio.md) imports owned recordings through the Doctheca administrator API and plays them through the real chain; it is run explicitly and its results are reported separately.
