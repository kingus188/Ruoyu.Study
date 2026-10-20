# Running and verification

## Run locally

The prototype uses classic scripts and relative assets, so it is designed to open from [index.html](index.html) without package installation. Verification used HTTP; direct `file:` navigation was unavailable in the controlled browser.

For an HTTP preview, run this from the repository root:

```sh
python3 -m http.server 8317 --bind 127.0.0.1
```

Then open `http://127.0.0.1:8317/prototype/portal-redesign-v3/`. Stop the server with Ctrl+C when finished.

Start in any portal without credentials. Use the small “原型” menu for workflow shortcuts, login and empty/loading/error states. All changes reset on a full page reload. The demonstration is fixed to 2026-10-17 so task deadlines and calendars remain reproducible.

## Checks

JavaScript syntax can be checked without dependencies:

```sh
for script in prototype/portal-redesign-v3/assets/*.js; do
  node --check "$script" || exit 1
done
python3 tests/documentation/check_docs.py
```

The original prototype browser verification covered 17 portal routes and the entry gallery across 360×800, 390×844, 768×1024, 1024×900 and 1440×1000: the original five destinations in each portal plus the student vocabulary plan/statistics subpages. The check inspected actual viewport dimensions, a rendered heading, nonempty main content, document width and main-scroll-container width. All **90 route/viewport combinations** passed that sweep, with no blank screen, horizontal overflow or browser console error.

Interaction walkthroughs include:

- Review confirmation reduces the queue from seven to six.
- Homework image selection, annotation save/reopen and index continuity. An unsaved image-switch attempt opens a guard; cancel retains image 2/3, immediate save succeeds, and closing returns to image 2/3. Closing overlays no longer intercept the next action during their exit transition.
- Vocabulary correct/unknown feedback and mode switching; first presentation of a new word uses English-to-Chinese.
- Vocabulary focus layer (full-screen on phones, in-page beside the rail on desktop) at 375×667, 390×844 and 1280×800: the question, options and fixed bottom action fit one screen without scrolling; option marks replace the result banner; ✕/Esc exits and the today card shows the recorded progress.
- The student lands on 错题: upload first, then 处理中, then confirmed mistakes; `#/records` opens 错题. Simulated image upload adds a fifth item to 处理中.
- First check-in changes 13 completed days to 14; replacing today's photos keeps 14.
- Error-state retry, password/SMS form switching, demo login and assistant student switching.
- Gallery role switching changes both the preview and its full-portal destination.

Syntax checks passed for all six JavaScript files. Relative HTML assets and documentation links resolve. The repository documentation checker passed with 651 Markdown files and no baselined broken links. Gallery screenshots replace nested applications; the final normal-navigation and responsive checks produced no console errors.

## AI tutoring regression

Run from the repository root with the existing Playwright installation (set `NODE_PATH` if it lives outside local module resolution):

```sh
node --test tests/frontend/prototype-ai-tutor.test.cjs
```

The test serves the existing prototype files over loopback and uses Chromium. For the paper and Rizhi prototypes it checks the phone full-screen layer and desktop in-page layout, absence of example/disclaimer filler, the single image entry, overflow from 320 to 1440px, direct-file loading, the typing indicator, streaming caret, stop, photo preview/removal, escaped text, IME Enter, student change and exit confirmation/Escape back to the previous destination. The two K3 layouts keep their original teaching-scenario checks. No service API or external request is expected. This check does not require a production Vite or .NET build.

## Phrase fill review regression

```sh
node --test tests/frontend/prototype-phrase-fill.test.cjs
```

This Chromium check serves the repository over loopback and covers Rizhi plus K3's mobile and desktop entry points. It checks all five examples at normal phone/desktop sizes, intact word groups and scalar/blank order, complete answer feedback, direct-file loading, typing across words, empty Backspace, paste, IME composition, exit and return to normal choice questions. It separately simulates visual-viewport heights of 380, 320 and 260px with an unchanged 844px layout viewport, including viewport offsets and first/middle/last focused blanks; it checks compact rows, reachable prompts/actions and restoration after dismissal. Set `PROTOTYPE_SCREENSHOT_DIR` to save normal and compact screenshots. The visual-viewport simulation does not claim physical-device keyboard coverage.

## Verification boundaries

The static prototype does not require .NET or Vite builds because it changes neither backend nor production frontend files. Production integration, live uploads/AI/SMS/audio, real authentication, cross-browser Safari/Firefox testing, assistive-technology testing and automated accessibility/performance audits have not been performed. Responsive inspection uses the available Chromium-based in-app browser, not physical mobile hardware.

Preview screenshots live in [assets/previews/](assets/previews/). The [design and scope guide](design-and-scope.md) documents which interactions are simulated.
