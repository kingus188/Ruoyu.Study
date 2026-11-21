# Unit spelling practice

Students open 单元突击 from 日常 → 背单词 → 今日, including when no daily plan exists. They choose one book and one unit. Selecting a different unit replaces the selection. One session covers that unit and has one first-pass summary. The student can resume the current session, retry its remaining misses and explicitly add a missed textbook meaning to their notebook. Starting another session requires confirmation to replace the previous one. Daily tasks, check-ins, memory cards and review scheduling are independent.

The existing vocabulary study layer renders the question. It retains the mobile visual-viewport sizing, desktop inline layout, progress meter, exit and bottom actions. The full-word input accepts phrases and punctuation. Lexarbor issues the Chinese meaning, optional part of speech and optional spelling hint. It grades the submitted English spelling or explicit unknown. The browser keeps the question ID and answer on a failed submission and retries the original request. A subsequent GET determines the next question. A null next question marks the end of the round. The first-pass score stays fixed through corrections. Navigating away or switching students cancels local requests. Resuming obtains the authoritative current session.

## Portal and Student routes

All four routes use the base path `/api/vocabulary/students/{studentId}/unit-practice`. The authenticated BFF verifies the account's access to that student. Student forwards the canonical request through the existing learner gateway, including provisioning and store binding. Browser credentials stay at the Portal. Book and unit selection use the existing catalog endpoints. Adding a word uses the [authorized notebook item route](Notebook.md).

| Operation | Request | Response |
| --- | --- | --- |
| Read current | GET base | Session or null |
| Start or replace | POST base with a fresh `sessionId`, `bookId`, a single nonempty `unitId` and optional `previousSessionId` | Session |
| Answer | POST `/{sessionId}/answers` with `questionId` and exactly one of `answer` or `unknown: true` | Feedback including the graded target |
| Retry | PUT `/{sessionId}/rounds/{round}` | Next retry round or idempotent read of that retry |

The BFF forwards the single unit ID to [Lexarbor's unit practice endpoint](https://github.com/philfanzhou/Lexarbor/blob/560d1329f1a6d78bbe68166da0e936493b321a78/src/Lexarbor.Service/Learning/UnitPracticeEndpoints.cs#L24-L67). A stale session or round conflict leads to rereading the current session before proceeding.

Lexarbor resolves the chosen unit against its catalog at start time. An empty unit returns the learner to unit selection with an explanation. When a book is disabled or the book or unit has disappeared, the learner can reload the catalog. A temporarily unavailable service offers a retry of the original operation. See the [live browser and provider verification](../../../../../tests/integration/docs/README.md#single-unit-spelling-practice).

## Mobile walkthrough

The [mobile screenshots](screenshots/unit-practice/README.md) follow a two-question unit through its first pass and correction. Run `node tests/frontend/unit-practice.browser.cjs` after the User Portal production build with Playwright on the Node module path. Set `UNIT_PRACTICE_SCREENSHOTS` to an output directory to capture the mobile walkthrough using fixture data.
