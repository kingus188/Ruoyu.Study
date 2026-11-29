# Single-unit practice on mobile

These PNGs capture the User Portal production build in mobile Chromium at a 390 × 844 CSS-pixel viewport and 2× pixel density. The account, textbook and session responses are local fixtures. The screenshots exclude browser chrome and the operating system keyboard.

The learner opens 日常 → 背单词 → 今日 → 单元突击, chooses Unit 2 (学校) and switches from the default 选择 mode to 拼写. The first answer misspells *library* as *libary*. The second answer spells *classroom* correctly. After the first-pass summary, the learner saves *library* to the notebook and corrects its spelling. The original score remains 1/2.

| Step | Mobile screenshot |
| --- | --- |
| 1 | [Open unit practice from Today's vocabulary page](01-entry.png) |
| 2 | [Choose a textbook and unit](02-choose-unit.png) |
| 3 | [Select Unit 2 and the 拼写 mode](03-selected-unit.png) |
| 4 | [Read the first Chinese prompt in the daily study focus view](04-first-question.png) |
| 5 | [Compare the submitted spelling with the correct answer](05-incorrect-feedback.png) |
| 6 | [Enter an English answer for the next prompt](06-enter-spelling.png) |
| 7 | [Review the final answer before leaving the round](07-correct-feedback.png) |
| 8 | [Review the first-pass score and missed meaning](08-first-summary.png) |
| 9 | [Save the missed meaning to the notebook](09-notebook.png) |
| 10 | [Retry the outstanding word](10-retry-question.png) |
| 11 | [Review the corrected answer](11-retry-feedback.png) |
| 12 | [See the final summary with zero outstanding mistakes](12-final-summary.png) |

Additional paths include [resuming a partial session](branch-resume.png), [confirming replacement of the current session](branch-replace.png), [selecting “不认识”](branch-unknown.png), and [a perfect first-pass summary](branch-perfect.png).

The mode walkthrough starts Unit 2 again with the default mode, then with 混合:

| Step | Mobile screenshot |
| --- | --- |
| 1 | [Keep the default 选择 mode](mode-pick.png) |
| 2 | [Choose the English word for a Chinese prompt](mode-choice.png) |
| 3 | [Compare the chosen option with the correct one](mode-choice-feedback.png) |
| 4 | [Fill in the missing letters in a mixed session](mode-fill.png) |
| 5 | [Choose unknown and see the correct spelling with neutral blanks](mode-fill-unknown.png) |
| 6 | [Correct the letters during retry](mode-fill-feedback.png) |

The [withdrawn meaning](retired-meaning.png) shows the explanation and disabled notebook action. The retry round remains available.

To reproduce the captures, follow the [browser regression instructions](../../UnitPractice.md#mobile-walkthrough).
