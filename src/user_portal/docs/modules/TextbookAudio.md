# Student textbook audio

[Current listening calendar](https://github.com/philfanzhou/Studia/blob/main/docs/modules/ListeningCalendar.md) supersedes the legacy elapsed-time reporting description below for the new browser. New reports measure content time per independent pass. Student also includes accepted post-activation legacy sessions from unrefreshed browsers through compatibility records, without changing this Portal's forwarding contract.

The authenticated User Portal BFF exposes the Student [textbook audio contract](https://github.com/philfanzhou/Studia/blob/main/docs/modules/TextbookAudio.md) at the same `/api/textbook-audio` paths. That document owns the route fields, ordering, Doctheca mappings, link lifetime and deployment requirements ([ADR-0021](../../../../docs/adr/0021-textbook-audio-from-doctheca.md)).

| GET path | Access |
| --- | --- |
| `/api/textbook-audio/documents?studentId=` | Bearer + student linkage |
| `/api/textbook-audio/documents/{documentId}/structure?studentId=` | Bearer + student linkage |
| `/api/textbook-audio/nodes/{nodeId}/audio?studentId=` | Bearer + student linkage |
| `/api/textbook-audio/nodes/{nodeId}/audio/{audioId}/playback?studentId=` | Bearer + student linkage |
| `/api/textbook-audio/nodes/{nodeId}/audio/{audioId}/content?token=` | Anonymous; the token is the capability |
| `PUT /api/textbook-audio/listening/{sessionId}?studentId=` | Bearer + student linkage; listening report ([ADR-0022](../../../../docs/adr/0022-textbook-listening-records.md)) |

Every JSON request requires authentication and one valid nonempty GUID `studentId`. The BFF resolves the authenticated account's current linked students and forwards only the verified canonical GUID. A removed/unlinked student is rejected on the next request, even after an earlier success. Invalid or repeated studentId and non-canonical IDs return stable 400 `TEXTBOOK_AUDIO_INVALID_REQUEST` before authorization lookup or Student HTTP. Missing login returns 401; failed linkage returns 403 `STUDENT_FORBIDDEN`; neither sends an audio request to Student.

The content route is anonymous because a media element cannot send the Portal bearer token. Authorization happens when the playback link is issued; the short-lived Doctheca token in that link is rechecked by Doctheca on every byte request. The route accepts only canonical node/audio IDs and exactly one token: a missing or repeated token is 400, and an empty, oversized or non-base64url token is 404, both without calling Student. It accepts no studentId, address or storage location; other query values are discarded.

JSON reads use the textbook-specific client on `StudentService:Url` with a five-second send/read deadline, no cookies or redirects, and no user JWT, Identity app secret, original query string or request body. Student DTOs are independently validated and rebuilt from the exact field whitelists, including nested structure nodes up to Doctheca's 50 levels. A playback `url` must be exactly this Portal's same-origin content path for the requested node and audio with one valid token, and `expiresAt` an explicit UTC timestamp. Unknown fields are discarded. Malformed responses and network/read/timeout failures are safe 503 `TEXTBOOK_AUDIO_UNAVAILABLE`; caller cancellation propagates and stops further I/O.

Byte requests use a separate client that waits up to 45 seconds for response headers and has HttpClient request logging removed because its URL carries the token. Only one well-formed single `Range` is forwarded. 200/206 must carry an allowed audio type and are relayed with type, length, `Content-Range` and `Accept-Ranges`; 416 is relayed without a body. A failure after bytes start aborts the connection instead of appending JSON. The BFF never caches, transcodes or persists bytes.

BFF errors use `{success:false,errorCode,message}`. Student 400/404 keep their `TEXTBOOK_AUDIO_*` code and fixed message; every other Student status becomes 503. It never copies Student/provider messages, storage details or tokens. All textbook responses carry `Cache-Control: no-store`, `X-Content-Type-Options: nosniff` and `Referrer-Policy: no-referrer` from middleware before authentication, including 401/403, framework/routing/validation errors and successful bytes. Keep framework request diagnostics at Warning or higher and keep content query strings out of reverse-proxy access logs.

The listening route accepts a canonical session GUID and a JSON body of at most 4 KB with exactly the nine report fields; any other field, a wrong type or an out-of-range value is 400 before authorization or Student. The body is rebuilt with canonical GUIDs and forwarded with the verified student; Student 204 becomes 204, 400/404/409 keep their codes (`TEXTBOOK_LISTENING_CONFLICT` for 409), anything else is 503.

A link already held by a browser can remain usable until its Doctheca expiry after linkage changes; content changes are refused on the next byte request. Catalog/media reads do not write learning records; listening reporting has separate versioned storage. Rollback removes the routes and preserves existing learning data. Question pronunciation, its answer gate and existing vocabulary errors remain unchanged.

## Browser directory and player

The “日常” page's 听课文 module hosts `TextbookAudio` and `useTextbookAudio`;
背单词 keeps its three sections “今日 / 计划 / 统计”. The player reads the
routes above directly through `useAuth.apiFetch`, without loading or creating
a vocabulary plan. Students browse, read-only, every document with audio and
pick texts themselves. Books are radio cards (server title order) showing
subject, grade and recording count; a single book opens by itself. Each
top-level node (Unit) is a card in directory order whose header starts the
whole Unit at its first recording and whose chips start at a Section's first
recording (deeper levels are indented chips). Every node shows its subtree
recording count; “Unit 3 Title” style names show the label large and the
title underneath. The playback queue is always the enclosing top-level Unit,
in directory order: the Unit's own recordings, then each descendant's,
depth-first. The playlist shows that whole Unit queue whichever node started
it; rows from a descendant name their node. Recordings keep server order
within a node and show the file name without its extension.
Loading, empty content and request failures are separate states. Missing
content (404), authorization failures and temporary dependency failures
(503) offer selection or retry, without treating an error as an empty
directory.

Continuous playback (“自动连播”) is on by default and loops the top-level
Unit. With it on, choosing a Unit card starts the Unit's first recording, a
Section chip starts that Section's first recording, and clicking an individual
recording starts that recording. Each ended recording starts the next one in
the Unit queue, and after the Unit's last recording playback wraps to its
first and continues until the student pauses, stops or leaves; it never moves
to another Unit. Turning it off restores manual playback: choosing a node only
lists the Unit queue, and a recording ends without starting another.
“单曲循环” (single-track loop, default off) repeats the current recording
through the native loop behavior and overrides the Unit advance while it is
on. Each recording still gets its own playback link. The native
`HTMLAudioElement` provides play, pause, stop, seek and speeds
0.75/1/1.25/1.5/2 (default 1). Explicit previous/next walk the Unit queue and
wrap at both ends; they are disabled only when the queue has at most one
recording, and no action crosses into another Unit. Duration comes from media
metadata; before it arrives the player shows `--:--`. Controls use native
labeled buttons, selects, checkboxes and range input, with visible keyboard
focus. The transport row places 上一首 and 下一首 on either side of 播放/暂停.
The outer buttons seek back or ahead by ten seconds within the recording,
using the same bounds and listening accounting as the range input. The speed
selector sits in the player header and 停止 sits beside the loop settings.
Stopping releases the media and resets the timeline. Seeking becomes available
again when the next playback loads its duration.
The buttons draw icons but keep their words as accessible
names and tooltips. The single play button is named after the action it
takes: “播放” while paused or stopped, “暂停” while playing. The range input
and the playing row share one fill showing how much of the recording has
played. Heard time sits under the start of the bar and the length under its
end. “自动连播” and “单曲循环” render as switches.

The last explicit choice (book, and lesson if any) is remembered per student
in this browser's `localStorage` under `textbookAudio:lastChoice:{studentId}`
as document and node IDs only. Opening 听课文 reopens that book and lesson;
while continuous playback is on, playback starts at the remembered node's
first recording without another choice and then loops the Unit. A remembered
book or lesson that no longer exists is forgotten (a missing lesson keeps the
book). Other devices and cleared site data start fresh.

One shared, page-level media element plays every recording. The tap that
opens 听课文 (its module card, or the 日常 tab when 听课文 is the open module),
and each tap that chooses a book, lesson, recording or play, first starts that
element on a few milliseconds of generated silence, so phone browsers (iOS
Safari in particular) allow the later, network-delayed resumed or first
recording and every continued one. If a browser still refuses, the player
shows “点击「播放」开始收听”.

While continuous playback is on and a recording plays, the browser prepares
the next recording in the Unit queue, including the Unit's first recording as
the wrap target after the last one. It fetches that recording's playback link
and, when the recording is at
most 12 MiB, `navigator.connection.saveData` is off and the browser has the
Blob/object-URL APIs, downloads the whole recording into page memory and
plays it from a local `blob:` object URL. The download is an anonymous
same-origin `fetch` of the content capability with `credentials: 'omit'`,
`cache: 'no-store'` and `redirect: 'error'`, and the whole preparation aborts
after 45 s; it persists nothing, and the object URL is revoked once the next
recording replaces it, or when playback stops, is left or unmounted. The 12
MiB cap is per recording, and a playing plus a prepared recording can coexist,
so page memory can hold up to about 24 MiB of audio; the byte size is a client
constant, not a server limit. Because the bytes are already local, the ended
event switches the same element and calls `play()` at once, with nothing
awaited, so a locked phone keeps its media notification and background
playback through automatic track changes even where the page would otherwise
be suspended before a network request finished.

When buffering is unavailable, the recording exceeds 12 MiB, data saver is on
or the download fails, the switch uses the prepared playback link instead. If
that link is missing, failed or within 10 s of expiry at the boundary, the
player keeps the same media element and does not pause or clear it: it
retries fetching the link in place with backoff (immediately, then roughly 1,
3, 8 and 15 s later) and switches as soon as one arrives, showing a visible
failure if all attempts fail. Only explicit user selection still replaces the
source through a pause/clear. While the page's own timers run, a prepared link
within 60 s of expiry is refreshed (at most every 30 s), a prepared link
without buffered audio retries its download, a failed refresh keeps the
still-usable link, and the switch waits briefly (about 2.5 s) for an
in-flight preparation before using the fallback.

Media Session metadata is set before each automatic switch, its playback
state follows the playing intent rather than the transient element state so
the lock-screen notification does not flicker to paused between recordings,
and position state is updated while playing. A suspended page runs no timers,
so a streamed recording or fallback switch depends on the deployment link
lifetime owned by the [Student textbook audio contract](https://github.com/philfanzhou/Studia/blob/main/docs/modules/TextbookAudio.md#transport-link-lifetime-and-privacy)
and the [real deployment case](../../../../docs/deploy-test/TextbookAudio.md);
a buffered recording does not depend on link expiry at the switch. If a
background interruption pauses the element while the student still intends to
play, playback retries after about 1, 3 and 8 s and re-aligns when the page
returns (`pageshow`, visibility → visible and the Page Lifecycle `resume`
event); if those retries are exhausted the player stays visibly paused rather
than reporting a false playing state.
The Media Session API shows the recording, lesson path and book on the lock
screen and maps its play, pause, previous, next (wrapping inside the Unit) and
seek controls to the player; leaving clears it.

The 听课文 module card names the page, so the player has no title or intro
of its own. The Unit step's hint explains the loop, the resume and the
mid-Unit start in one line, and the player carries no explanatory note.
Book cards end in a radio mark. Unit cards show the Unit label in the display
face with its topic underneath and a count pill. Loading, empty and
“choose first” notes are dashed slips. After a lesson is chosen or resumed,
the picker folds into one line with the book, the lesson path (its “ > ”
steps drawn as chevrons) and a “更换” button. The playlist lists recordings in order and marks
the selected row with its playback state and progress. The player shows the
same state and a record label that turns during playback unless reduced
motion is requested. From a viewport width of 768 px, a module at least
640 px wide places the player to the left of the playlist and keeps it
in view while scrolling. Below 768 px the compact player docks above the
tab bar. Loading and error messages remain visible on phones.
Reopening the picker keeps it open through later playback advances. It marks
the node of the current recording. “收起目录” returns to the list without
reselecting a lesson or restarting playback.

The current playback attempt can renew once when a link is already expired
or the native player reports a network error. A link must identify the
selected recording, be exactly this Portal's same-origin content path for
its node and recording with one base64url token, and have a future UTC
expiry. The latest seek position, speed, loop and paused/playing intent are
restored after the replacement's metadata arrives. Pause and seek while a
link is pending remain effective; stop cancels it. Browser play refusal is
visible and needs another click, without renewal or a false playing state.
Other media failures remain visible and retryable; a new explicit click
starts a new attempt. Only the bounded automatic-switch link retries and the
resume attempts after an unexpected background pause run in the background.

Listening is measured per independent pass as played content time, without dividing by speed. Seeks add no skipped content; unique coverage is tracked for short recordings. Each recording start begins a pass; each loop wrap (single-track loop or Unit advance) closes the current pass and starts another, so one Unit loop iteration yields one pass per recording, including the wrap back to the Unit's first. A pass reports the top-level Unit as its scope node, so recordings from later Sections of the loop are accepted. The browser registers zero progress at `PUT /api/textbook-audio/listening-passes/{id}` before cumulative updates. The server owns date, effectiveness and check-in; the shared calendar requests these values after successful progress and periodically while visible. Clicking a day lists only effective passes, each separately. Reports remain best effort and use keepalive on leaving. The Student listening-calendar document owns the complete contract.

Document/node/recording changes, student changes, module or page changes,
logout and unmount invalidate owned requests and callbacks before aborting
requests and detaching media handlers, pausing, clearing `src` and loading
the empty player. Late HTTP, JSON, metadata, media-error and play-promise
completions cannot restore an old player. Only one media element exists.
Apart from the remembered choice IDs, selection, progress, links and any
buffered audio stay in page memory, with no other storage, console or
analytics writes; buffered object URLs are revoked after the next recording
replaces them or when playback is stopped, left or unmounted. The native media request and the advance download
are separate from authenticated
`apiFetch`: both are same-origin requests to the anonymous content route,
carry no Portal Bearer header or cookie (the download sets
`credentials: 'omit'`) and need no CORS mode. Real Doctheca,
storage, identity and device acceptance remain deployment checks, including
the expiry limits above.

## Check-in summary

Retrying a failed request keeps the requested month or daily detail page. A background refresh keeps the current page visible while it loads. A playback update that arrives during a pending read triggers a refresh once the read finishes. The [teacher view](../../../teacher_portal/docs/modules/ListeningCalendar.md) has its own layout and review controls.

The student 日常 → 听课文 page places the shared `ListeningCalendar` above textbook selection. Its month grid and daily details start folded. The compact button matches the 背单词 check-in strip (badge, large count, pill toggle; on phones the pill keeps only its chevron while the words stay in the accessible name). It shows “本月已打卡 N 天” from the server month's completed days and today's effective listening time/check-in, with encouraging copy before the first check-in. Initial loading or failures show an unknown count, never a false zero. This is a monthly count; it does not infer all-time totals or cross-month streaks from a single month. The strict server check-in result remains authoritative even when displayed durations round down.

Clicking the summary opens the month grid and loads daily details; folding aborts pending details and returns the summary to the server's current month. Browsing history explicitly labels its year/month. The daily goal is the `goalMs` that Student returns with the calendar and details (currently ten minutes, [ADR-0025](../../../../docs/adr/0025-server-learning-calendar.md#check-in-goal-delivery-amendment-2026-12-09)); the panel note, legend, meters and goal notes all quote it, and ten minutes is only a display fallback for a Student without the field. The summary icon rings today's progress towards that goal and turns green once today is checked in. The grid has icon month arrows, an icon refresh button and a “回到本月” button while viewing an earlier month. Each day cell shows whole minutes; checked-in days are green with a check badge (a check before the minutes in narrow panels such as phones and the teacher drawer). Missed days and today show a goal meter, today has a brand ring, the selected day an outer outline, and no-data days a dashed outline. A legend explains these states. The grid dims while another month loads, and arrow keys move focus between selectable days (up/down by a week). The selected day's header shows its date, weekday and a 已打卡/未打卡/今日未完成 pill, then total effective time, pass count and a goal bar. Today's note says how much more listening is needed, rounded up to whole seconds; past days just say whether they went past the goal. Each pass lists its Beijing time, recording, length and textbook path; a scope that the lesson path already starts with is not repeated. Details show a skeleton while loading. Minute refresh and accepted playback reports update the summary while folded without requesting daily details; student changes fold it and clear old data. The teacher view keeps its initially expanded calendar. Shared tests cover both views, month counts, thresholds, a non-default server goal, cancellation, retry, day states and goal notes, returning to this month and arrow-key focus; the existing browser fixture covers phone and desktop rendering.

## Verification

The [real deployment case](../../../../docs/deploy-test/TextbookAudio.md)
(`tests/e2e/run.sh 05-textbook-audio.py`) imports owned recordings through the
actual Doctheca administrator API and plays them through the real User Portal,
Student and Doctheca chain. Its results are separate from the controlled
evidence below.

`backend/Tests/TextbookAudioBoundaryTests.cs` uses the actual User Portal Program with fake Student HTTP, capturing outgoing paths/ranges/credentials and logs. It verifies authentication and per-request linkage on every JSON route, canonical ID injection, whitelist projections including a 50-level tree, strict playback-link/UTC validation, safe status/errors, deadlines and cancellation, the anonymous token-only content route, single-range forwarding, 416, non-audio refusal, post-start abort, private headers on every outcome and the absence of tokens in logs. This proves the BFF boundary, not real storage, identity deployment or physical-device playback.

From `src/user_portal/backend`: `dotnet build UserPortal.sln --configuration Release` and `dotnet test UserPortal.sln --configuration Release`. Run the repository quick check with fresh required provider fixtures as described in `AGENTS.md`.

For the frontend, run `npm ci` and `npm run build` in `frontend/`, then
`node --test tests/frontend/textbook-audio.test.cjs` from the repository root.
The focused tests execute the production composable and compile/render the
actual Vue component with controlled HTTP and Audio substitutes. They cover
the document/tree/node selection and player event model, the Unit playback
queue started from a Unit, a Section or one recording, continuous Unit
playback and its wrap loop, manual mode, the remembered choice and resume,
next-recording preparation (playback-link prefetch including the wrap target,
its best-effort expiry refresh, and page-memory audio buffering with its size
and data-saver gates), the network-free `blob:` switch with its fallback,
link and download retries, the no-teardown automatic switch, Media Session
intent across automatic switches, background-interruption resume attempts and
`pageshow`/visibility/Page Lifecycle recovery, listening measurement and
reporting with the Unit as pass scope, the shared element and its tap unlock,
previous/next wrapping inside the Unit, strict link validation, one renewal,
latest intent/seek, stale responses/events, failures, labels and media release.
Keep existing vocabulary-learning and login regressions passing.

With the existing external Playwright runtime available,
`node tests/frontend/textbook-audio.browser.cjs` serves the actual production
build on a dynamic loopback port and runs native Chromium media, continuous
Unit playback with its wrap loop and prepared next-recording switch, the folded
phone outline with its docked player, and desktop viewport checks. The generated
tone's provenance is in
`tests/frontend/fixtures/textbook-audio/README.md`. Set
`TEXTBOOK_AUDIO_SCREENSHOT_DIR` to retain rendered screenshots. The standalone
fixture and controls are described in the [frontend testing entry](../../../../tests/frontend/README.md#textbook-audio).
These controlled responses and real MP3 decoding/playback do not establish
real SignaCore/Doctheca/storage, physical phone, Safari or iOS support. The
buffered switch applies to every platform, but automated evidence is desktop
Chromium only; physical Android and iOS acceptance remains a separate
deployment check.
