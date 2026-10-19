# AI Tutor adapter: JSON and incremental chat

The User Portal provides authenticated, stateless recognition, solving and incremental chat endpoints. The [conversation UI](./Conversation.md) calls direct chat with actual questions/photos and completed history. Recognition/solve remain optional. Record import, learning writes and durable history are separate work. This adapter owns no student or record data and does not change the existing ownership filter.

## Routes and trust boundary

| Portal POST | Fixed provider POST | Successful response |
| --- | --- | --- |
| `/api/ai-tutor/problems/recognize` | `api/v1/problems/recognize` | `{subject,question}` |
| `/api/ai-tutor/problems/solve` | `api/v1/problems/solve` | `{answer,steps,points}` |
| `/api/ai-tutor/tutoring/chat` | `api/v1/tutoring/chat` | Incremental UTF-8 `text/plain` |

All three require the existing Portal JWT signature, issuer, audience and lifetime validation. Any valid Portal JWT may call them; no additional role, student selection or `auth_method` is required. Authentication runs before application body reading or validation, even for malformed or application-oversized requests accepted by the host. A transport or gateway may reject an upload before the application receives it.

The fixed relative path is appended to the configured trusted base URL, preserving its path prefix. Caller query strings, route choices, unknown body fields, Authorization, cookies, Identity credentials and arbitrary headers are not forwarded. The dedicated client sends JSON content and operation-specific Accept headers, disables cookies, redirects, decompression and automatic retries, and retains normal HTTPS certificate validation. A redirect fails safely instead of reaching another destination. Model keys stay in AI Tutor.

Recognition and structured solve are optional. Direct chat does not call or require either JSON route. This adapter uses the published provider v0.1.2 plaintext solve and messages-only chat contracts; v0.1.1 is incompatible. See the [versioned API and migration guide](https://github.com/kingus188/ai-tutor/blob/008599465f1d39532ce8065ca335810dcc9c9a09/docs/api.md).

## Submitted fields

Names and image prefixes are case-sensitive. Unknown properties are discarded. Input must be unencoded UTF-8 `application/json`, with no charset or `charset=utf-8`. Unsupported media, charset or content encoding returns 415. Malformed UTF-8/JSON or an invalid object/field returns 400.

| Operation | Fields |
| --- | --- |
| Recognize | Optional `text` is ECMAScript-trimmed and limited to 2,000 Unicode code points. Exactly one nonempty normalized text/image is required. Whitespace-only text with a valid image forwards only the image. |
| Solve | Required `subject` is a string of at most 20 code points, may be empty and is not trimmed or restricted to an enum. Required `question` is ECMAScript-trimmed, nonempty and at most 4,000 code points. Optional original `image` is preserved. |
| Image | At most 6,000,000 code points and exact prefix `data:image/jpeg;base64,`, `data:image/png;base64,` or `data:image/webp;base64,`. Prefix validation does not decode base64 or prove valid image pixels. Ordinary URLs are rejected. |

Code-point limits match the provider's locked Zod semantics: a valid UTF-16 surrogate pair counts once, an unpaired unit counts once, and combining points count separately. ECMAScript trim includes U+FEFF and excludes U+0085. The adapter preserves lone surrogate escapes rather than substituting replacement characters. Provider reference: [v0.1.2 JSON contract](https://github.com/kingus188/ai-tutor/blob/008599465f1d39532ce8065ca335810dcc9c9a09/docs/api.md).

Every application request, including ignored fields and JSON syntax, must fit **8 MiB (8,388,608 UTF-8 bytes)**. Exactly that size is allowed. Known oversized lengths are rejected immediately; unknown-length readers observe at most the limit plus one byte. The projected serialized outbound JSON must also fit 8 MiB after escaping; otherwise the adapter returns 413 without contacting the provider. This may reject an otherwise valid large image string whose JSON escaping expands its size.

## JSON responses, cancellation and safe failures

The adapter uses `ResponseHeadersRead` and bounds every provider JSON body, including errors, to 8 MiB. This is a Portal resource/compatibility policy, not an additional per-field text limit. Declared oversize is rejected without reading the body; unknown/chunked input stops at the limit plus one byte. The complete body must be valid UTF-8 JSON with the supported JSON content type/charset and no content encoding. Success is sent only after the entire JSON is read and validated.

Recognition success requires string `subject` (empty is valid) and nonempty string `question`. Solve success requires exactly three projected string fields: `answer`, `steps`, `points`. Answer and steps must be nonblank under ECMAScript trim; validation preserves all original whitespace and characters in the returned values. Points may be empty. Steps remain a string, including long multiline text and Unicode. For example:

```json
{"answer":"x=2","steps":"Subtract 1 from both sides: x=2.","points":"Linear equations"}
```

Token-only, missing/wrong-type fields and blank answer/steps fail with safe 502; the provider's missing usable model output is `502 SOLVE_FAILED`. Only the declared response keys are returned; extra fields/headers never leak. No smaller field limit is applied beyond the complete 8 MiB body. All solution text is untrusted display text; clients must render it safely. The Portal does not decrypt, synthesize, log, persist or bind a solution to an account. Callers retain the original question/image and worked solution as needed. To continue in chat, submit them as ordinary user/assistant history with the original user images; no solution token is used. The Portal login JWT is still required.

Only the public envelope `{error:{code,message}}` with string fields is projected for these provider pairs:

| Status | Allowed code |
| --- | --- |
| 400 | `INVALID_REQUEST`, `REQUEST_CANCELLED` |
| 413 | `PAYLOAD_TOO_LARGE` |
| 422 | `PROBLEM_UNRECOGNIZED` (recognize only) |
| 502 | `LLM_UNAVAILABLE`; `SOLVE_FAILED` (solve only) |

Public messages remain text; clients must not interpret them as HTML. Other status/code pairs, redirects, HTML/gateway failures, malformed bodies or invalid success fields produce fixed safe 502 `AI_TUTOR_UPSTREAM_ERROR`. Connection/DNS/TLS/protocol failures also return that safe 502. Local invalid input uses 400 `INVALID_REQUEST`; oversize uses 413 `PAYLOAD_TOO_LARGE`; unsupported media uses 415 `UNSUPPORTED_MEDIA_TYPE`. Disabled configuration returns 503 `AI_TUTOR_UNAVAILABLE`. Internal exception text and response metadata are never serialized.

There is a **5-second connection budget** and **one 110-second total operation deadline**, beginning after authentication and before body reading. The same deadline covers body reading, validation, outbound upload/header waiting and bounded response reading. `HttpClient.Timeout` is infinite so it introduces no earlier 100-second cutoff. Application/connection timeout returns safe 504 `AI_TUTOR_TIMEOUT`. The dedicated AI Tutor User Web read/send waits are 175 seconds and the provider Next proxy wait is 180 seconds; operators must keep any outer gateway above 110 seconds, at least 175 seconds for the combined JSON/chat deployment. Models taking longer fail explicitly; universal model completion is not promised.

Caller cancellation takes precedence over timeout and wrapped transport failures: it cancels the owning operation and produces no replacement 502/504 or upstream-failure log. Requests, responses, streams and operation cancellation state are disposed on terminal paths. Concurrent operations have independent cancellation state. There is no automatic replay, retry, success fallback or warmup. Fake upstream tests prove this Portal boundary; model cancellation/cooperation requires separate full-chain verification.

All `/api/ai-tutor` responses have `Cache-Control: no-store` (chat also has `no-transform`), including failed JWTs, method mismatch, safe errors and allowed CORS preflight. The dedicated HTTP client removes default HTTP logging; adapter operational logs contain only fixed failure categories. Bodies, images, answers, steps, points, JWTs, arbitrary public messages and exception text are not logged.

## Optional configuration and deployment

`AiTutorService:Url` is a startup snapshot with the existing appsettings < Consul < environment < command-line precedence. Missing, blank or invalid values disable only this adapter; the Portal still starts. Accept an absolute HTTP(S) URL with a host and no user-info, query or fragment. A trailing slash is normalized and a path prefix is retained. A configured HTTP LAN endpoint is the operator's trust decision, not a network-name inference.

Both appsettings and the Consul seed contain an empty disabled entry. Set the trusted provider's **public web** URL, such as `http://<ai-tutor-host>:3010/` or `http://<ai-tutor-host>:3010/tutor/`. The provider base path must match its actual build. Do not expose its private backend port 8787. `start-api.sh` maps nonempty exported `AI_TUTOR_URL` to `AiTutorService__Url` using one shell argument; absent/empty input is omitted so it cannot erase a configured Consul URL. The existing `rebuild-and-test.sh` caller inherits that exported input and needs no change.

A seed edit does not update live Consul KV. Operators update `config/ruoyu/service-endpoints.json` or supply the environment override and restart the User API to load a new URL. No live KV/deployment action occurs as part of building this adapter. Rollout and rollback must use a compatible Portal/provider pair as described below; no schema/data migration is needed.

## Verification and operator smoke procedure

Run from the repository root:

```bash
dotnet build src/user_portal/backend/UserPortal.sln --configuration Release
dotnet test src/user_portal/backend/Tests/WebApi.Tests.csproj --configuration Release
python3 tests/deployment/test-ai-tutor-input.py
python3 tests/documentation/check_docs.py
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration
```

The quick check skips the User test project with `--skip-integration`, so run it explicitly as above. Run `npm run build` directly in all three frontend directories when the repository wrapper builds them. `AiTutorBoundaryTests` and `AiTutorLifecycleTests` use real Program/JWT validation, dynamic numeric-loopback HTTP, bounded fake streams, nonempty captured logs and synthetic canaries. They verify the three-string projection, unusable/missing/wrong-type fields, unchanged public errors, exact known/chunked 8 MiB response limits, preserved long multiline/Unicode/lone-surrogate/escaped-control strings, cancellation and cleanup. Inert deployment tests exercise the actual startup script and unchanged caller without starting Docker or changing live configuration.

For a LAN smoke check, record the operator-supplied compatible provider version/digest, public URL, any build-time base path, User API/Web versions and gateway budgets. Configure the optional URL, restart the User API, then use User Web's same-origin `/api/ai-tutor/problems/recognize` with a valid Portal Bearer and synthetic `{"text":"Solve x + 1 = 3."}`. Expect only `subject` and `question`. Submit them to `/api/ai-tutor/problems/solve` and expect only the three strings `answer`, `steps`, `points`, with usable answer/steps and possibly empty points. Confirm multiline worked steps survive unchanged. For a synthetic JPEG/PNG/WebP data URL, preserve the original image in the solve request. Confirm unauthenticated 401, no-store and safe unavailable behavior, without logging/storing request or solution output. Direct chat can be checked independently without recognition or solve; to continue this structured solution, send the original question/image and solution as ordinary history. Use deployment secret/session handling for the JWT rather than committing it or putting it in shell history. This smoke procedure incurs provider/model work only when an operator runs it; automated adapter tests do not establish LAN availability or model correctness.

## Incremental chat contract

Chat accepts only `{messages:[{role,content,image?}]}`. History has 1–80 entries. Role is exactly `user` or `assistant`. Content is required, may be empty and is not trimmed: user messages have at most 2,000 Unicode code points and assistant messages at most 20,000. Optional images obey the image prefix/6,000,000 code-point contract above. Unknown properties at every level, including a legacy top-level `token` of any JSON type, are dropped. The complete input and projected escaped JSON each have the same exact 8 MiB bound. Every supported submitted entry is retained; there is no shared conversation state.

Callers supply the actual question, completed assistant history and every original user image in order, and own cancellation. A first text question or image-only user message needs only `messages`: no recognize/solve call, solution token or special command is required. The provider gives a detailed worked answer directly; follow-ups and requests for hints are ordinary user messages. All supported submitted messages and images survive Portal projection, including historical user images. The provider uses every user image and ignores assistant images. No history or output is persisted or imported into Student/Mistake/Homework.

A successful provider response must be 200 `text/plain` with no charset or UTF-8 charset, and no content encoding. The Portal returns `text/plain; charset=utf-8` and `Cache-Control: no-store, no-transform`, reads at most 16 KiB at once, forwards raw UTF-8 bytes unchanged and flushes each nonempty read. Network reads are not message or character boundaries. Browser callers must use a streaming `TextDecoder` (`decode(bytes, {stream:true})` plus a final `decode()`), or an equivalent stateful decoder; decoding each byte chunk independently corrupts split multi-byte characters. A valid empty response completes with EOF.

Chat has one operation scoped to the authenticated request. Its clocks start after authentication and **before body reading**: 5 seconds to connect, 110 seconds until first response bytes, 30 seconds of response inactivity and 165 seconds total. Input upload, outbound send and header waits consume the first/total budgets; headers do not restart them. Inactivity starts when the text stream is established, resets only on actual nonempty response bytes and also bounds downstream writes/flushes. Progress never extends the total budget. `HttpClient.Timeout` is infinite; shorter budgets in tests are internal seams, not operator settings. These application limits are below the provider Next 180-second proxy wait and the 175-second edge waits.

Before output, only the projected public `{error:{code,message}}` is forwarded for 400 `INVALID_REQUEST`, `REQUEST_CANCELLED`; 413 `PAYLOAD_TOO_LARGE`; and 502 `LLM_UNAVAILABLE`. Error JSON is bounded and validated exactly as JSON responses above. Unexpected status/redirect, wrong media/charset/encoding, malformed/oversized JSON or transport failure produces fixed safe 502. A true pre-output timeout produces safe 504. Local 400/413/415 and disabled 503 follow the JSON adapter policy. After any client text begins, transport failure or timeout aborts the partial response without appending JSON, a second interruption notice or a completed answer. The provider's genuine post-first-text interrupted notice is ordinary text and passes through once. No request is replayed automatically.

Caller body-read cancellation or socket disconnection cancels the owning outbound operation and disposes its request, response and stream. Caller cancellation takes precedence over wrapped I/O/timeouts, with no replacement failure body or failure log. Cleanup is idempotent and concurrent requests have independent clocks and cancellation state. Cancellation can reach a cooperative provider/model; it does not forcibly terminate an uncooperative remote model or prove answer correctness.

## Deployed streaming path and rollback

`start-web.sh` mounts **`src/user_portal/conf/nginx.conf`**. Its specific `/api/ai-tutor/` location retains `proxy_pass http://api_backend` without a trailing slash, HTTP/1.1 and existing Host/forwarded-header policy. Response/request buffering, proxy cache and gzip are disabled. Connect timeout is 5 seconds and read/send timeouts are 175 seconds. `client_max_body_size 8m` may reject oversized uploads before application authentication with a non-JSON 413; direct application requests instead have the JWT-first/JSON 413 behavior described above. The location hides upstream Cache-Control, adds one `no-store, no-transform` value on all gateway responses including 401/405/413/errors/preflight, and repeats inherited security headers explicitly.

Every outer gateway must preserve the full route, disable buffering/cache/gzip, allow the 8 MiB body and use read/send waits of at least 175 seconds. Keep normal TLS validation and configure only the provider's public web port and actual build-time prefix. No caller credential, arbitrary destination or private provider port is forwarded. Rollback must coordinate a compatible provider/BFF pair: the old BFF expects solution tokens and cannot serve the new messages-only client contract. Disable the optional adapter while restoring the matching provider and Portal versions. The new JSON adapter requires plaintext solve and rejects token-only success. Restore the matching Portal/provider versions together; removing chat alone does not restore solve compatibility. There is no schema, stored conversation or data cleanup.

## Chat verification and LAN smoke procedure

`AiTutorChatTests` covers production JWT rejection before body/upstream access, nested/code-point/byte bounds, finite phase clocks, real numeric-loopback split UTF-8 output and real Kestrel body cancellation/socket reset. Use the complete Release build/User tests/docs/quick commands above. Controlled public-chain acceptance additionally pins provider **v0.1.2 / 008599465f1d39532ce8065ca335810dcc9c9a09** ([versioned contract](https://github.com/kingus188/ai-tutor/blob/008599465f1d39532ce8065ca335810dcc9c9a09/docs/api.md); PR10 direct detailed chat, retaining PR7–9 cancellation, JSON boundaries and public streaming), its exact lock, real Hono route/service/model adapter and built standalone Next public root and `/tutor` paths. Use its `scripts/verify-public-api.mts` controlled `MockLanguageModelV4` gates with User Web -> actual Program/JWT BFF -> Next -> provider, including messages-only first text/image requests without recognize/solve, completed history and retained historical user images, gzip negotiation, first detailed UTF-8 text before continuation, failure notice once, model abort before/during text, iterator release once and concurrent isolation. Synthetic controlled evidence is distinct from LAN/live-model acceptance.

For an operator LAN smoke test, record provider commit/image digest, Node/Next version and build-time prefix, User API/Web commit/image digests, mounted Nginx version/config hash, public URL and every outer gateway version/settings. Pin the published compatible provider, for example `ghcr.io/kingus188/ai-tutor@sha256:dcb77b6bb78e06c358cd6e32c4d66b62e15f3f5ffc15f4179385c4bacbc54d3c` (v0.1.2 release index). With normal trust and a securely supplied Portal Bearer, POST only `{"messages":[{"role":"user","content":"Solve x + 1 = 3 with detailed steps."}]}` to User Web's same-origin `/api/ai-tutor/tutoring/chat`. Repeat with empty user content and an original supported data image; neither call needs recognize/solve. Request `Accept-Encoding: gzip`; expect no content encoding, `no-store, no-transform`, incremental text before completion and valid streaming Unicode. Expect a detailed first answer. Retain the completed assistant text client-side and send an ordinary follow-up with the question and all historical user images, including longer assistant history within its 20,000-code-point bound. Cancel before first text and during output; inspect only fixed operational diagnostics and the provider's model-abort/release counters without recording credentials, images, history or fragments. Check unauthenticated 401, safe unavailable/error behavior and unrelated health/login/ownership routes. No LAN deployment or live-model smoke is part of the controlled test; the operator must run and record it for that actual environment. A remote model's willingness to cancel remains outside the Portal guarantee.
