# K3 portal prototypes

- [Six-layout entry gallery](index.html)
- Student: [mobile](user-portal-redesign.html) · [desktop](user-portal-pc-redesign.html)
- Teacher: [mobile](teacher-portal-redesign.html) · [desktop](teacher-portal-pc-redesign.html)
- Assistant: [mobile](assistant-portal-redesign.html) · [desktop](assistant-portal-pc-redesign.html)
- [Feature audit and implementation evidence](scope.md)

## Preview

Open the gallery directly, or serve this directory:

```sh
python3 -m http.server 8318 --bind 127.0.0.1 --directory prototype/portal-KimiK3-prototype
```

Then open [the local preview](http://127.0.0.1:8318/). Mobile pages retain K3's phone presentation; desktop pages retain its sidebar layout. Shared interactions live in `assets/k3-*.js` so corrections apply to both layouts.

Data and mutations exist only in page memory. Refresh resets the demo; portals do not exchange changes. The fixed demonstration date is **2026-10-18**. Camera actions create sample images; the upload album previews local files, checks their size and duplicates locally, and simulates transfer. Homework photos are sample fixtures. Authentication, SMS, AI, audio and server-side ownership checks are demonstrations. Use fictional credentials only.

## Walkthroughs

| Role | Starting route | Actions |
| --- | --- | --- |
| Student | `#/mistake?open=record` | 错题 is the landing page: photograph mistakes (tests, schoolwork or a mistake notebook) at the top, follow 处理中 below, then the confirmed mistakes. Inspect a returned upload, append/delete an image, resubmit; only returned records are editable. Old `#/home` and `#/upload` links open 错题. |
| Student | `#/homework` | Submit a normal assignment; append up to nine photos per batch and 30 in total, including after grading. Submit today's check-in twice to replace photos without adding another completed day. |
| Student | `#/daily` (old `#/vocab`, `#/plans`, `#/stats` links open it) | 日常 hosts 背单词; 每日知识点 and 听课文 are shown as coming soon. Inspect teacher-controlled restrictions, switch student, create a student-owned plan, study new words or independently review due cards in the focus layer (full-screen on mobile, over the content area on desktop; one question per screen, fixed bottom action, ✕/Esc exits). |
| Student | `#/vocab?open=phrase` | Open phrase fill review on [mobile](user-portal-redesign.html#/vocab?open=phrase) or [desktop](user-portal-pc-redesign.html#/vocab?open=phrase). Answer/advance through three-word and five-word phrases, an apostrophe, a long word and a single word. Words stay intact, one per row when height permits, and pack into compact rows as the keyboard reduces the visual viewport. |
| Student | `#/tutor` | 答疑 is the first student tab. Use text, sample photo, local camera/album or drag/drop; follow recognition, thinking and streamed tutoring; request hints/full solution or start a new question. The fixed rectangle example is a prototype-only addition. |
| Student | `#/me` | Switch the current student separately from setting the default; use the password/SMS demonstration and password-change validation. |
| Staff | `#/review?open=rdetail` | Review across students by authorized subject; edit subject/grade/root cause, reanalyze, confirm individually or return with a reason of at most 500 characters. |
| Teacher | `#/work` | Select a student; create a task, edit/delete a normal task and inspect process events. Open a submission to grade or update the grade. |
| Teacher | `#/work?open=grade` | Select image 2, enter the annotation editor, add/move/resize/delete marks, save the current image, switch images and close. Unsaved changes require a discard decision. |
| Teacher | `#/vocab?open=plan` | Inspect learning/check-in statistics; adjust, end or revoke a plan assignment. |
| Assistant | `#/upload`, `#/home` | Switch student before upload; a switch clears the draft. Inspect that student's records, including failures and returned items. |

## Verification

The browser check uses Playwright already available in the development environment; no production dependency is added:

```sh
node prototype/portal-KimiK3-prototype/verify.cjs
node --test tests/frontend/prototype-ai-tutor.test.cjs
node --test tests/frontend/prototype-phrase-fill.test.cjs
python3 tests/documentation/check_docs.py
```

If Playwright is installed outside normal Node module resolution, set `NODE_PATH` to that existing `node_modules` directory. The check starts and stops its own loopback HTTP server and Chromium browser. It covers all six pages, supported routes, layout overflow, unsupported-control absence, student isolation, upload recovery, homework limits, check-in replacement, vocabulary directions, review, task management and annotation persistence. It also checks direct-file loading. The separate AI tutoring regression covers all three existing prototypes, including recognition/thinking states, incremental replies, worked guidance, file previews and cancellation.

The phrase-fill regression checks normal phone/desktop layouts and direct-file loading, original word/blank ordering, punctuation, long words, full answer feedback, typing across words, empty Backspace, paste, IME composition, exit and normal choice questions. Controlled visual-viewport heights of 380, 320 and 260px leave the 844px layout viewport unchanged and exercise offsets, first/middle/last focused blanks, reachable prompts/actions and recovery after dismissal. `PROTOTYPE_SCREENSHOT_DIR` optionally saves normal and compact screenshots.

This static prototype does not require .NET or production Vite builds. These checks do not validate live services, real SMS/audio/upload/AI, production authorization, Safari/Firefox, physical mobile devices/keyboards or assistive technologies.
