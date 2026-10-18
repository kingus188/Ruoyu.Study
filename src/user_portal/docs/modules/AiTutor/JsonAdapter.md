# AI Tutor JSON adapter

The User Portal provides two authenticated, stateless JSON endpoints. The existing [local demonstration](./Demo.md) does not call them. Chat, record import, learning writes and durable history are separate work. This adapter owns no student or record data and does not change the existing ownership filter.

## Routes and trust boundary

| Portal POST | Fixed provider POST | Successful response |
| --- | --- | --- |
| `/api/ai-tutor/problems/recognize` | `api/v1/problems/recognize` | `{subject,question}` |
| `/api/ai-tutor/problems/solve` | `api/v1/problems/solve` | `{token}` |

Both require the existing Portal JWT signature, issuer, audience and lifetime validation. Any valid Portal JWT may call them; no additional role, student selection or `auth_method` is required. Authentication runs before application body reading or validation, even for malformed or application-oversized requests accepted by the host. A transport or gateway may reject an upload before the application receives it.

The fixed relative path is appended to the configured trusted base URL, preserving its path prefix. Caller query strings, route choices, unknown body fields, Authorization, cookies, Identity credentials and arbitrary headers are not forwarded. The dedicated client sends JSON content/accept headers, disables cookies, redirects, decompression and automatic retries, and retains normal HTTPS certificate validation. A redirect fails safely instead of reaching another destination. Model keys and the provider encryption secret stay in AI Tutor.

## Submitted fields

Names and image prefixes are case-sensitive. Unknown properties are discarded. Input must be unencoded UTF-8 `application/json`, with no charset or `charset=utf-8`. Unsupported media, charset or content encoding returns 415. Malformed UTF-8/JSON or an invalid object/field returns 400.

| Operation | Fields |
| --- | --- |
| Recognize | Optional `text` is ECMAScript-trimmed and limited to 2,000 Unicode code points. Exactly one nonempty normalized text/image is required. Whitespace-only text with a valid image forwards only the image. |
| Solve | Required `subject` is a string of at most 20 code points, may be empty and is not trimmed or restricted to an enum. Required `question` is ECMAScript-trimmed, nonempty and at most 4,000 code points. Optional original `image` is preserved. |
| Image | At most 6,000,000 code points and exact prefix `data:image/jpeg;base64,`, `data:image/png;base64,` or `data:image/webp;base64,`. Prefix validation does not decode base64 or prove valid image pixels. Ordinary URLs are rejected. |

Code-point limits match the provider's locked Zod semantics: a valid UTF-16 surrogate pair counts once, an unpaired unit counts once, and combining points count separately. ECMAScript trim includes U+FEFF and excludes U+0085. The adapter preserves lone surrogate escapes rather than substituting replacement characters. Provider reference: [JSON contract at adbab9a7](https://github.com/kingus188/ai-tutor/blob/adbab9a7367ee8aa7feac07f7c888020666bfc6e/docs/api.md).

Every application request, including ignored fields and JSON syntax, must fit **8 MiB (8,388,608 UTF-8 bytes)**. Exactly that size is allowed. Known oversized lengths are rejected immediately; unknown-length readers observe at most the limit plus one byte. The projected serialized outbound JSON must also fit 8 MiB after escaping; otherwise the adapter returns 413 without contacting the provider. This may reject an otherwise valid large image string whose JSON escaping expands its size.

## Responses, cancellation and safe failures

The adapter uses `ResponseHeadersRead` and bounds every provider JSON body, including errors, to 8 MiB. This is a Portal resource/compatibility policy, not a provider token-length guarantee. Declared oversize is rejected without reading the body; unknown/chunked input stops at the limit plus one byte. The complete body must be valid UTF-8 JSON with the supported JSON content type/charset and no content encoding. Success is sent only after the entire JSON is read and validated.

Recognition success requires string `subject` (empty is valid) and nonempty string `question`. Solve success requires nonempty string `token`. Only those keys are returned; extra fields/headers never leak. No arbitrary smaller response-field cap is applied. Keep the token opaque and unchanged: it is solution state, distinct from the login JWT. The Portal does not decrypt, log, persist, expire or bind it to an account. Callers retain the original image and token as needed.

Only the public envelope `{error:{code,message}}` with string fields is projected for these provider pairs:

| Status | Allowed code |
| --- | --- |
| 400 | `INVALID_REQUEST`, `REQUEST_CANCELLED` |
| 413 | `PAYLOAD_TOO_LARGE` |
| 422 | `PROBLEM_UNRECOGNIZED` (recognize only) |
| 502 | `LLM_UNAVAILABLE`; `SOLVE_FAILED` (solve only) |

Public messages remain text; clients must not interpret them as HTML. Other status/code pairs, redirects, HTML/gateway failures, malformed bodies or invalid success fields produce fixed safe 502 `AI_TUTOR_UPSTREAM_ERROR`. Connection/DNS/TLS/protocol failures also return that safe 502. Local invalid input uses 400 `INVALID_REQUEST`; oversize uses 413 `PAYLOAD_TOO_LARGE`; unsupported media uses 415 `UNSUPPORTED_MEDIA_TYPE`. Disabled configuration returns 503 `AI_TUTOR_UNAVAILABLE`. Internal exception text and response metadata are never serialized.

There is a **5-second connection budget** and **one 110-second total operation deadline**, beginning after authentication and before body reading. The same deadline covers body reading, validation, outbound upload/header waiting and bounded response reading. `HttpClient.Timeout` is infinite so it introduces no earlier 100-second cutoff. Application/connection timeout returns safe 504 `AI_TUTOR_TIMEOUT`. The generic User Web read/send waits remain 120 seconds and the provider Next proxy wait is 180 seconds; operators must keep any outer gateway above 110 seconds, at least the existing 120-second budget. Models taking longer fail explicitly; universal model completion is not promised.

Caller cancellation takes precedence over timeout and wrapped transport failures: it cancels the owning operation and produces no replacement 502/504 or upstream-failure log. Requests, responses, streams and operation cancellation state are disposed on terminal paths. Concurrent operations have independent cancellation state. There is no automatic replay, retry, success fallback or warmup. Fake upstream tests prove this Portal boundary; model cancellation/cooperation requires separate full-chain verification.

All `/api/ai-tutor` responses have `Cache-Control: no-store`, including failed JWTs, method mismatch, safe errors and allowed CORS preflight. The dedicated HTTP client removes default HTTP logging; adapter operational logs contain only fixed failure categories. Bodies, images, tokens, JWTs, arbitrary public messages and exception text are not logged.

## Optional configuration and deployment

`AiTutorService:Url` is a startup snapshot with the existing appsettings < Consul < environment < command-line precedence. Missing, blank or invalid values disable only this adapter; the Portal still starts. Accept an absolute HTTP(S) URL with a host and no user-info, query or fragment. A trailing slash is normalized and a path prefix is retained. A configured HTTP LAN endpoint is the operator's trust decision, not a network-name inference.

Both appsettings and the Consul seed contain an empty disabled entry. Set the trusted provider's **public web** URL, such as `http://<ai-tutor-host>:3010/` or `http://<ai-tutor-host>:3010/tutor/`. The provider base path must match its actual build. Do not expose its private backend port 8787. `start-api.sh` maps nonempty exported `AI_TUTOR_URL` to `AiTutorService__Url` using one shell argument; absent/empty input is omitted so it cannot erase a configured Consul URL. The existing `rebuild-and-test.sh` caller inherits that exported input and needs no change.

A seed edit does not update live Consul KV. Operators update `config/ruoyu/service-endpoints.json` or supply the environment override and restart the User API to load a new URL. No live KV/deployment action occurs as part of building this adapter. Rollback removes the optional adapter, disabled examples and startup input; no schema/data migration is needed.

## Verification and operator smoke procedure

Run from the repository root:

```bash
dotnet build src/user_portal/backend/UserPortal.sln --configuration Release
dotnet test src/user_portal/backend/Tests/WebApi.Tests.csproj --configuration Release
python3 tests/deployment/test-ai-tutor-input.py
python3 tests/documentation/check_docs.py
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration
```

The quick check skips the User test project with `--skip-integration`, so run it explicitly as above. Run `npm run build` directly in all three frontend directories when the repository wrapper builds them. `AiTutorBoundaryTests` and `AiTutorLifecycleTests` use real Program/JWT validation, dynamic numeric-loopback HTTP, bounded fake streams, nonempty captured logs and synthetic canaries. Inert deployment tests exercise the actual startup script and unchanged caller without starting Docker or changing live configuration.

For a LAN smoke check, record the operator-supplied compatible provider version/digest, public URL, any build-time base path, User API/Web versions and gateway budgets. Configure the optional URL, restart the User API, then use User Web's same-origin `/api/ai-tutor/problems/recognize` with a valid Portal Bearer and synthetic `{"text":"Solve x + 1 = 3."}`. Expect only `subject` and `question`. Submit them to `/api/ai-tutor/problems/solve` and expect only an opaque `token`. For a synthetic JPEG/PNG/WebP data URL, preserve the original image in the solve request. Confirm unauthenticated 401, no-store and safe unavailable behavior, without logging/storing body or token output. Use deployment secret/session handling for the JWT rather than committing it or putting it in shell history. This smoke procedure incurs provider/model work only when an operator runs it; automated adapter tests do not establish LAN availability or model correctness.
