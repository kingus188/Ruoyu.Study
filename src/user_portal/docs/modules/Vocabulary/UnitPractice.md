# Unit practice

Students open 单元突击 from its card under 日常 → 背单词 → 今日, including when no daily plan exists. They choose one book, one unit and a question mode. Selecting a different unit replaces the selection. One session covers that unit and has one first-pass summary. The student can resume the current session, retry its remaining misses and explicitly add a missed textbook meaning to their notebook. Starting another session requires confirmation to replace the previous one. Daily tasks, memory cards and review scheduling are independent. Each word answered correctly, on the first pass or in a retry, adds to that day's Daily Word Count and can check the day in ([ADR-0040](../../../../../docs/adr/0040-daily-word-count-check-in.md)). Replacing the session keeps the day's credits. The summary shows today's count, for example 今日已背 32 / 50 词, and 今日已打卡 once the day is checked in. It reads the today snapshot when it opens, after any read already in flight, and again when practice closes. The count is hidden for a student without a plan, on a day with no assigned words and when Lexarbor does not send `dailyWords`.

## Question modes

At desktop widths of 1024 px and above, the textbook sits beside the mode selector, the chosen unit and the start action. The summary pairs the score with the list of missed meanings. On smaller screens the mode selector and start action stay in the bottom action area. The textbook picker heads a card whose body lists its units like a table of contents, each row with its number, title and word count. The list has two columns when the card is at least 560 px wide and one column otherwise, so long English titles stay readable on a phone. The resume entry shows the session's book, unit, mode and round progress, and is the page's one filled card while questions remain. In the shown book, the session's unit is marked 未完成 while questions remain, or 上次练习 once the round is done. Starting another unit opens a replacement confirmation in the action area. It names the session that will be replaced, its progress and the new choice, then moves focus to 取消. Cancelling returns focus to 开始练习. While the confirmation is open, the other units are dimmed and cannot be selected. A skeleton of the list stands in while books and units load. A failed read shows its message and 重试 in the list's place, and on smaller screens the action area is hidden until there are units to start.

The summary score shows the first-pass rate as a percentage in a ring. Missed meanings are grouped under 待订正, listed first, and 已订正. When nothing is left to correct and the book has a following unit, the main action is 练下一单元. It reopens the picker with that unit and the session's mode selected. The student still presses 开始练习 and confirms the replacement.

The unit picker offers three modes, ordered from easiest to hardest. 选择 is selected each time the picker opens, except through 练下一单元.

| Option | `mode` | Questions |
| --- | --- | --- |
| 选择 · 入门 | `choice` | Chinese-to-English multiple choice for every word |
| 混合 · 进阶 | `mixed` | Lexarbor's daily review draw for each word: English-to-Chinese or Chinese-to-English choice, fill-in letters, or word-class choice |
| 拼写 · 挑战 | `spelling` | Read the Chinese meaning and write the full English spelling |

A session keeps its mode through all retry rounds. Lexarbor generates new questions for each retry, so a mixed retry can use a different question type than the first pass. Distractors come from the unit first, then from the rest of the book. A word for which Lexarbor cannot build a question is asked as a spelling question in any mode. The resume card and summaries show the session's mode.

## Answering

The existing vocabulary study layer renders every question. It retains the mobile visual-viewport sizing, desktop inline layout, progress meter, exit and bottom actions. Spelling questions use the full-word input, which accepts phrases and punctuation. Choices and fill-in-letter questions use the daily question layout, including keys 1–4, the letter blanks and the word-family diagram for word-class choice. Daily and unit questions share the pronunciation controls and answer feedback. An English-to-Chinese prompt plays its US recording when shown. A Chinese-to-English choice, word-class choice, fill or full spelling plays the target word once after grading, including wrong and unknown answers. Students can replay either accent when the recording unlocks. An unknown fill answer discards unsubmitted letters and shows the correct word. Moving on or leaving cancels pending playback. Lexarbor issues each prompt and grades the submitted spelling, option, letters or explicit unknown. The browser keeps the question ID and answer on a failed submission and retries the original request. A subsequent GET determines the next question. A null next question marks the end of the round. The first-pass score stays fixed through corrections. Navigating away or switching students cancels local requests. Continuing a session or reopening its summary reads the server again. Retrying an unchanged start reuses its session ID. Changing the mode or unit clears the earlier retry. When the summary opens, the Portal checks notebook membership for its missed meanings. Already included meanings show 已加入. If a meaning has been withdrawn, its add button shows 释义已下架 and the summary directs the student to search the notebook.

## Portal and Student routes

All four routes use the base path `/api/vocabulary/students/{studentId}/unit-practice`. The authenticated BFF verifies the account's access to that student. Student forwards the canonical request through the existing learner gateway, including provisioning and store binding. Browser credentials stay at the Portal. The picker reads `GET /api/vocabulary/catalog/books/unit-practice?studentId={studentId}`. Student requests the practice list from Lexarbor and applies its configured supplementary-book exclusion. Students see enabled, manually maintained books, including imported books that share a name with the AI supplement. Unit selection uses the existing catalog units endpoint. Adding a word uses the [authorized notebook item route](Notebook.md).

| Operation | Request | Response |
| --- | --- | --- |
| Read current | GET base | Session or null |
| Start or replace | POST base with a fresh `sessionId`, `bookId`, a single nonempty `unitId`, optional `mode` and optional `previousSessionId` | Session |
| Answer | POST `/{sessionId}/answers` with `questionId` and exactly one of `answer`, `optionId`, a nonempty `letters` array or `unknown: true` | Feedback including the graded target, and `correctOptionId` for a choice |
| Retry | PUT `/{sessionId}/rounds/{round}` | Next retry round or idempotent read of that retry |

`mode` is `choice`, `mixed` or `spelling`. When it is omitted, Lexarbor starts a spelling session, so older clients keep their behavior. The User Portal always sends it. The BFF rejects any other value and an answer with zero or several kinds before calling Student. The BFF forwards the single unit ID and mode to [Lexarbor's unit practice endpoint](https://github.com/philfanzhou/Lexarbor/blob/59c954fd38dcea5149d8f503fef08a1b9bd46abc/src/Lexarbor.Service/Learning/UnitPracticeEndpoints.cs#L24-L73). [Lexarbor PR #440](https://github.com/philfanzhou/Lexarbor/pull/440), merged as `59c954fd`, adds the modes. A stale session or round conflict leads to rereading the current session before proceeding.

The BFF passes only these `nextQuestion` fields: `questionId`, `position`, `type`, `meaning`, `partOfSpeech`, `spellingHint`, `prompt`, `pattern`, `anchorWord`, and `options` reduced to `optionId` and `text`. `type` is `Spelling`, `EnglishToChinese`, `ChineseToEnglish`, `FillLetters` or `PartOfSpeechChoice`. A response without `type` comes from a service without modes and is a spelling question. Correct flags and answer words never reach the browser. The browser treats a session whose mode differs from the requested mode as an unexpected response.

Lexarbor resolves the chosen unit against its catalog at start time and generates all first-pass questions then. An empty unit returns the learner to unit selection with an explanation. When a book is disabled or the book or unit has disappeared, the learner can reload the catalog. A temporarily unavailable service, including question generation, offers a retry of the original operation. During a question, that message takes the place of the buttons, as in daily learning. See the [live browser and provider verification](../../../../../tests/integration/docs/README.md#single-unit-practice).

### Recording compatibility

Deploy a Lexarbor build that supports current-round practice IDs on the [learner question audio endpoint](https://github.com/philfanzhou/Lexarbor/blob/main/docs/api/LearnerProgress.md) before the updated student frontend. The existing Student and Portal routes already forward the learner, question ID and locale. Older Lexarbor builds return 404 for practice recordings.

## Mobile walkthrough

The [mobile screenshots](screenshots/unit-practice/README.md) follow a two-question unit through its first pass and correction, then show the choice and mixed modes. Run `node tests/frontend/unit-practice.browser.cjs` after the User Portal production build with Playwright on the Node module path. Set `UNIT_PRACTICE_SCREENSHOTS` to an output directory to capture the walkthrough at 390 × 844 and 1280 × 720 with fixture data. Desktop filenames start with `desktop-`.
