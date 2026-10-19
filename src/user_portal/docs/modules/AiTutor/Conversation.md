# AI Tutor conversation

The signed-in student portal’s “AI 辅导” page submits real questions and JPEG/PNG/WebP photos to the authenticated same-origin `POST /api/ai-tutor/tutoring/chat`, using the existing `useAuth().apiFetch` and AbortSignal. A selected student is required by this UI. The first reply displays detailed reasoning, numbered steps, calculations/units and the answer directly. The example shortcut submits its actual question through the same API. Recognition and structured solve remain independent optional routes; there is no solution token, preliminary call or answer-unlock command.

## Input, history and display

The [AiTutor component](../../../frontend/src/components/AiTutor.vue) uses [useAiTutor](../../../frontend/src/composables/useAiTutor.ts). Success is read incrementally from the raw Response body with a fatal streaming UTF-8 decoder and final flush. Split multi-byte characters remain intact; malformed bytes produce an incomplete result. Vue text interpolation, pre-wrap and wrapping display all user/model text, formulas and multiline steps without executing HTML or interpreting links. There is no new rendering dependency.

Only `{messages:[{role,content,image?}]}` is sent. All completed user/assistant turns remain ordered, including every original user image as its original data URL. Selected files are read as actual bytes with FileReader; blob URLs are only previews. Supported MIME types are exactly image/jpeg, image/png and image/webp. The encoded data URL must use the matching base64 prefix and fit 6,000,000 Unicode code points, including the prefix (roughly 4.5 MB before encoding). Files that cannot fit are rejected without resizing or silent conversion.

Each request permits 1–80 messages, user text up to 2,000 Unicode code points and assistant history up to 20,000. Combining points count separately; astral pairs count once. Empty text with a photo is supported. Native JSON UTF-8 serialization, including every image/history entry, must fit 8,388,608 bytes. Limits are inclusive. History, text and images are never silently shortened or discarded. A large reply remains visible; when the next request would exceed a history limit, a clear explanation directs the user to “开始新题”. BFF escaping can still expand a browser-valid body beyond its own 8 MiB bound; a safe 413 is shown without replay. Exact transport limits belong to the [adapter contract](./JsonAdapter.md).

## Completion and cancellation

Displayed pending/partial turns are separate from completed wire history. Only an uncancelled, nonempty normal read completion in the owning account/student/generation commits a user/assistant pair. Sends are serialized. Empty success, invalid media/encoding, malformed UTF-8, read/network failure and safe HTTP failure keep prior history; any partial answer stays visible and marked incomplete. Fixed status-specific errors never inject or display a gateway HTML body. Retry is an explicit button and resends the original failed input with prior completed history; no automatic replay occurs.

The provider can append `（连接中断了，请再发一次）` and end HTTP 200. That known ending remains visible and marks the pair incomplete. The upstream has no machine-readable completion marker: normal HTTP 200/EOF cannot prove model correctness or semantic completeness. Other model mistakes or unmarked incomplete answers are not automatically detectable.

“停止生成” aborts only the owning fetch/reader, keeps partial display and excludes its pair from later history. “开始新题”, student/account change, logout, navigation/unmount synchronously invalidate the operation, clear all conversation/draft/preview state, abort pending fetch/read/file work, revoke object URLs and release reader locks/listeners. Late headers, bytes, errors, file callbacks and finally handlers cannot change a replacement session or its busy state. Existing App account/student keys and useAuth’s cancellation-before-401 guard remain authoritative.

Questions, images, replies, names and previews remain transient component memory. They are not written to storage, logs or analytics and do not create learning records. The existing Portal login JWT is sent only through same-origin apiFetch; provider addresses and model keys are operator-owned. Browser → authenticated Portal → configured provider is the only question/image path. Remote cancellation relies on provider cooperation.

## Interaction and verification

The existing paper theme, two-column desktop/single-column mobile layout, camera rear-facing capture hint, upload/drop/preview and student empty state remain. Enter sends; Shift+Enter inserts a newline; IME composition/229 does not send. The thread follows output only near its bottom. Status and completion announcements support assistive technology without announcing every fragment. Viewport resize handling preserves composer access and removes its listener on unmount.

In the User frontend run `npm ci && npm run build`; from the repository root run:

```sh
node --test tests/frontend/ai-tutor.test.cjs
node tests/frontend/ai-tutor.browser.cjs
python3 tests/documentation/check_docs.py
./tests/integration/scripts/pre-commit.sh --skip-docker --skip-e2e --skip-integration
```

The browser script uses the existing external Playwright runtime (`NODE_PATH` when needed), an ephemeral loopback server and isolated contexts serving the real production build. `PROTOTYPE_SCREENSHOT_DIR` saves screenshots; `AI_TUTOR_DIST` can select a task-owned copy of that verified build. It exercises controlled streamed text/photo/history, first-fragment gates, Unicode, explicit stop/retry, safe errors, IME, four viewports, student/navigation/logout, escaped content, overflow and preview cleanup. Node tests execute the actual composable with deferred files/headers/readers, exact boundary assertions and replacement-session races. These controlled tests use synthetic data only; they do not establish model quality, real authentication/storage, deployment, physical camera/keyboard or Safari/Firefox acceptance.

## Compatible operator smoke

Use provider **v0.1.2 at 008599465f1d39532ce8065ca335810dcc9c9a09**, with its published image index `sha256:dcb77b6bb78e06c358cd6e32c4d66b62e15f3f5ffc15f4179385c4bacbc54d3c` if using the image path. Independently verify the actual image when rolling out. BFF chat/gateway support starts with master merge **431a1be40fd6abfeb838bf94bac14725b41a1567**; optional plaintext solve is merged at **21d7d0c17e0cf9b6946ea9fa1cc3a9bdc5e3536d**. Record the actual frontend/BFF Git revisions and image digests, provider revision/digest, Node/Next versions and prefix, mounted Nginx/config hash, public User Web URL and all outer gateway settings for the tested deployment. The frontend revision is the deployed build’s exact commit, never inferred from a passing older build.

Through that deployed User Web page with normal login/trust, submit two distinct questions and a supported synthetic photo. Observe detailed first text before EOF, valid split Unicode and the complete answer without an unlock. Follow up and verify ordered completed history/all original images through the trusted boundary without logging their contents. Check stop before/during text, new question, student/logout/navigation, disabled/error behavior and unrelated portal flows. Preserve the adapter’s 175-second gateway waits/no-buffer/no-compression/no-store settings; the browser adds no shorter timeout. Record actual outcomes separately from controlled evidence. Roll out and roll back frontend/BFF/provider as a compatible set; v0.1.1 is incompatible. The [adapter deployment and smoke guide](./JsonAdapter.md#chat-verification-and-lan-smoke-procedure) owns transport settings and provider-path acceptance. No database migration or stored-history cleanup exists.
