# 学生每日词汇学习

Daily dates are now owned by the server Beijing clock ([ADR-0025](../../../../../docs/adr/0025-server-learning-calendar.md)). Browser localDate/timezone fields are compatibility hints, not write authority. Calendar ranges use authenticated `GET /api/learning/clock`; the UI periodically refreshes across midnight.

## Continuous daily task

Current authority: [ADR-0024](../../../../../docs/adr/0024-vocabulary-continuous-daily-routine.md).

Without Active settings today returns 404 VOCAB_PLAN_NOT_FOUND ([ADR-0026](../../../../../docs/adr/0026-vocabulary-plan-requires-book.md)); the page then shows the free-review card for due cards (no check-in) and points to the 学习计划 tab for setup. Both N-sized groups support all-history learned words, due first and early review for any gap. The learning group first uses new words from the scope. The existing learning/review response fields and cancellation/answer/audio protections remain; daily completion never ends the long-term task. Saved history is retained.

“背单词”下的“每日学习”提供今日学习、限量复习和有限批次的继续学习。计划管理入口继续独立使用；统计和作业卡片不在本页面。状态与调度引用 [ADR-0019](../../../../../docs/adr/0019-vocabulary-learning-context.md)，下游 DTO 与判分规则引用 [Student DailyLearning](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/DailyLearning.md)。没有进行中计划（含已结束）时，仍显示独立到期复习和创建计划入口，见[无计划复习](./FreeReview.md)。

## BFF

需要已认证账户与关联学生；浏览器只访问 `/api/vocabulary`，不直连 Student 或 Lexarbor。

| 方法与路径 | 参数 |
|---|---|
| `GET students/{studentId}/today` | query: `localDate`, `tzOffsetMinutes` |
| `POST students/{studentId}/questions/next` | 同上 query；body: `{mode:"new"\|"review"\|"extra"\|"extra-review",extraBatchId?:GUID}` |
| `GET questions/{questionId}/audio?studentId=…&locale=en-GB\|en-US` | 只读题目发音；locale 严格区分大小写且恰好一次 |
| `POST questions/{questionId}/answer?studentId=…` | body: `{optionId\|letters\|unknown:true,elapsedMs,localDate,tzOffsetMinutes}` |

每次先以 StudentAuthorizationService 校验账户关联，再用服务端规范 studentId 构建白名单请求。客户端 body 的 studentId/actor/额外字段不透传，浏览器 JWT 与 Identity 凭据不出站。题目 ID 与可信 studentId 同时交给 Student，由其校验题目所有权；伪造他人题目返回 404，不判分。不创建任意题目内容读取 API；题目发音只使用已签发题目的 ID。

日期严格为 `yyyy-MM-dd`，偏移为 UTC 加到本地的分钟数（-720..840），用时为 0..86400000 毫秒。重复 query 或冲突大小写/同名 JSON 字段返回 400；等价 JSON 字段规范为唯一 camelCase。ID 当作不透明值，不由文本推断答案。

Both next routes support the [seven Student question types](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/DailyLearning.md#linked-word-family-questions). Choice questions include four `{optionId,text}` entries with
`id,kind,direction,prompt,options,expiresAt`. For part-of-speech choice the BFF also
projects `anchorWord` and `partOfSpeech` for Review. The student sees the clue word, the
English word class and a target slot that holds the definition, selects an option by touch or keys 1–4, and can
play the target pronunciation after answering. See [Word-family question layout](#word-family-question-layout). FillLetters returns exactly
`id,kind,direction,prompt,pattern,expiresAt`: pattern entries are one Unicode scalar string or
null, with at least one null. Visible punctuation, spaces and supplementary scalars remain
unchanged. Missing/invalid patterns, an unknown direction, or any `options` field on a fill
question (including null) fail with 503 `VOCAB_UNAVAILABLE`. Complete answers, hidden-letter
metadata, Lexarbor IDs and other upstream fields never enter this projection.

For linked review, the BFF projects the fields specific to each type. The study view accepts keys 1–4 for both linked choices and reuses the fill-in-letters controls for `FormFill`. The target audio control follows the same visibility rule as Student. A new or extra English-to-Chinese question can show the saved `familySource` hint using its spelling, relationship and direction. English-to-Chinese and Chinese-to-English choices show no instruction line above the prompt; the prompt and options make the task clear.

### Word-family question layout

`FormChoice`, `RelationChoice`, `FormFill` and `PartOfSpeechChoice` share one top-down diagram: the source word, an arrow carrying the relationship tag, and the target. A "?" marks the part to answer, so the diagram has no visible instruction line; the question is the group's accessible name and never names the relationship in Chinese.

| Type | Source | Tag | Target |
|---|---|---|---|
| `FormChoice` | `prompt` | English relationship | Empty slot; the scored correct word fills it |
| `RelationChoice` | `anchorWord` | Empty until scored, then the correct relationship | `prompt` |
| `FormFill` | `anchorWord` | English relationship | Target definition above the letter blanks |
| `PartOfSpeechChoice` | `anchorWord` | English `partOfSpeech` | Slot holding the target definition; the scored correct word fills it |

Relationship and word-class names stay in English before the answer is scored, including the four `RelationChoice` options. After scoring, the tag and every `RelationChoice` option add the Chinese name beside the English one. Short phone heights reduce the diagram and option spacing so all four options stay visible without scrolling.

Answer with exactly one action: a nonempty GUID `optionId`, `letters:["P","O","E"]`, or
`unknown:true`. `unknown:false` is not an action. Letters must be a nonempty array of strings,
each exactly one Unicode letter scalar; supplementary letters are supported without changing
case or normalizing. Empty/malformed values, nonletters, conflicting duplicate keys or action
combinations return 400 `VOCAB_INVALID_REQUEST` without a Student call. Equivalent repeated
keys are canonicalized once. There is no 64-entry ceiling. Student checks the direction and
number of blanks, judges and owns replay; the BFF forwards the letters unchanged with only the
validated owner. Retry returns the saved Student result rather than judging locally.

Successful answer data is limited to `questionId,result,correctOptionId,rating,dueAt`, plus
`correctWord` for a fill answer and optional `extraBatch` progress for an extra-review answer. The question ID must match the requested nonempty GUID;
result is `Correct|Wrong|Unknown`, rating is `Again|Hard|Good|Easy`, and dueAt is a valid date-time.
Fill answers require a nonempty string correctWord and explicit `correctOptionId:null`;
choice answers require a nonempty GUID correctOptionId and no correctWord field. Missing,
invalid or mixed shapes fail with 503; unknown extra fields are discarded. The word is available
after Correct, Wrong or Unknown, including replay. Student 400 `VOCAB_LETTERS_INVALID` is
preserved with the fixed public message “填入的字母无效，请检查后重试”.

All daily/free next-question and answer responses have `Cache-Control: no-store`, including
success, protocol failure and authentication/ownership/input failures (401/403/400). Audio
keeps the same policy.

today 响应原样透传，包括 Student 的 `teacherAdjustedAt`（该计划最近一次教师修改参数的 UTC 时间，未被老师调整时为 null，口径见 [Student DailyLearning](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/DailyLearning.md)）。

预期 400/403/404/409/410/422/503 保留 HTTP 状态，已知 code 转 errorCode，消息固定且不含原文；其他状态、无效响应、超时与网络错误为 503。复用计划入口注册的无凭据 StudentVocabulary HttpClient 与 5 秒超时。

发音先校验登录与学生关联，再转发服务端规范 studentId 与非空 GUID questionId；重复或非法 locale 返回400 `VOCAB_INVALID_REQUEST`。成功只投影 `locale/status/url/expiresAt`：口音须匹配请求，ready/stale 须为绝对 HTTP(S) URL 与合法时间，missing 两字段须为 null，缺失字段/非法类型/未知状态等返回503 `VOCAB_UNAVAILABLE`。额外词库/资源元数据丢弃。所有发音响应（含认证401、关联403及参数失败）均 `Cache-Control: no-store`。复用匿名 StudentVocabulary 客户端，不记录签名 URL。

发音错误固定按 code 映射：409 `VOCAB_AUDIO_LOCKED` 为“作答后才能听这道题的发音”；503 `VOCAB_AUDIO_UNAVAILABLE` 为“发音暂不可用，请稍后再试”；400 `VOCAB_AUDIO_LOCALE_INVALID` 为“发音口音无效”。404及原有学习接口保留既有安全消息。底层权限、只读事件与数据不变保证引用 [Student 题目发音](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/DailyLearning.md#题目发音)，前端不另维护解锁状态。

## 页面

The Today card and study header show the same `dailyWords.counted / dailyWords.target` counter ([ADR-0050](../../../../../docs/adr/0050-daily-practice-count.md)). Each daily answer counts as one word, including scheduled repeats, wrong answers and unknown answers. For 25 new and 25 review meanings, the counter starts at 0 / 125 and advances by one per answer. The bar uses the unrounded ratio, capped at 100%. The card header shows the snapshot's server learning date with its weekday (`localDate`, never the device clock) and the bar's percentage, which also stops at 100%. The study actions sit inside the same card. When a Lexarbor build without `dailyWords` answers, the numerator is `learning.completed + review.inScopeCompleted` and the denominator is `learning.required + review.inScopeRequired`; for still older snapshots, substitute the capped new-word count and target for the learning group. The Today card also shows the actual allocation: new words equal the learning requirement less its fill reviews, and reviews include both fill reviews and assigned reviews. A plan set to 50 normally selects 25 of each; when the counter's target is larger than that, the line adds “每个词会练几题”, which explains why the counter is larger than the number of words. Lexarbor supplies the available work, including replacements, and determines check-in and extra eligibility.

Today offers only the actions that are available now. The recommended one is filled in and stands last, at the right edge, as in the study layer:

| Action | Shown when |
|---|---|
| **开始学习**, or **继续学习** once a word has been answered | The daily assignment is unfinished. After the check-in it is optional work that still counts. |
| **再来一组**, or **继续这一组** for a batch that is partly done | Today is checked in and the server permits extra learning. Before the check-in, a line above the actions says it will follow, unless a teacher adjustment notice already takes that space. |
| **去追加词书或单元** | No task is assigned today; it opens 学习计划. |

The first read shows the card's outline with **开始学习** disabled. If it fails, the card keeps its title and shows the error with a retry instead of actions. The minute re-read never locks the actions or shows a waiting line, and while progress is on screen its failure stays silent. When the free-review count cannot be read, the retry comes first and **去设置词书** is a secondary action. The check-in strip follows the task card, so the main action stays on the first screen of a phone. The teacher adjustment notice keeps its seven-day window.

### 专注答题层

While the first question loads, the layer shows the outline of a word card and four options. If it fails, the error and its retry take the place of the question. A wait longer than a moment shows a small spinner on whatever was pressed: the chosen option, **不认识**, **提交** or **下一题**. A request without an answer after 20 seconds counts as failed; daily learning, 单元突击, 单词筛查 and the check-in strip share this limit (`withDeadline`). After one second a screen reader hears “正在提交…”, or “正在读取…” while the next step loads, and the keyboard focus stays inside the layer. Without a connection the error says “网络断开了，联网后请重试”; the check-in calendar, 单元突击 and 单词筛查 use the same words (`offlineOr`). When a submission fails, the footer shows only the error and its retry, because the answer is already locked. The same applies when the next question or the summary cannot be read after a score or an expired question. An answer that Student refuses (400, 403, 404, 409, 410 or 422) would be refused again, so the layer offers **下一题** instead of a retry; an expired question says that the answer did not count. Letters refused with `VOCAB_LETTERS_INVALID` stay editable. Any other error about the question on screen lies over the empty top of the card, so the options do not move. A progress read that fails under a question that has not been answered yet stays silent, because the next score reads the progress again.

A second tap on the same spot within 450 ms after the screen changed is ignored (`useRepeatedTapGuard`). Tapping **继续学习**, **不认识** or **下一题** twice therefore never answers a question that has just appeared. The same holds for a third tap close behind the second, but for at most 900 ms after the change, so steady quick tapping still gets through. A learner who kept tapping while the next question loaded, or right after it appeared, has to pause for a second before that spot answers it, for at most 2.5 seconds. Otherwise an impatient tap on **下一题** would record **不认识** for a question nobody has read. Taps elsewhere and the keyboard are not affected.

The open layer has its own history entry (`useBackToClose`), so the browser's or phone's Back does what ✕ does instead of leaving the portal. A reload closes the layer and drops that entry. Leaving for another page also drops it and keeps what that page has noted in the history state. When the target is reached while assigned words remain, the header reads “已打卡，可以随时退出” and the questions go on.

The study layer is full-screen on phones and tablets below 1024 px. While a fill question sizes the layer to the visual viewport for the on-screen keyboard, an opaque full-screen backdrop stays behind it, so the Today page never shows through or receives taps when the browser moves the viewport before the layer catches up. On desktop, Today pairs the daily task and its actions with the 单元突击 entry. During study, the portal navigation stays visible. Choice questions show the prompt and pronunciation alongside the answers, with shortcuts and actions below. Exiting restores Today. The header has a close button with the accessible name “退出背单词” and shows progress for the current session. Progress values use the same sans-serif typeface and tabular digits as the Today Tasks card.

Choice questions place the prompt on a framed word card that fills the space above the options; fill questions use the same card at their natural height, and drop it while the on-screen keyboard is open. A long English word gets a smaller size instead of breaking between letters, and a long meaning or phrase takes smaller type by its length, so all four options stay on the screen. If they still do not fit, the lower edge fades until the question is scrolled. On daily questions the card's top-left label names the question's group from its `kind`: 新词 (`New`), 复习 (`Review`) or 加练 (`Extra`). Screening and unit practice questions show no label, and most card padding drops away on short phones, where a long prompt drops the label, and the relation diagram drops the label and the card frame. Options are keycap-numbered cards; the desktop shortcut hints in the footer are keycaps as well.

Lexarbor can interleave assigned reviews with [same-day practice](https://github.com/philfanzhou/Lexarbor/blob/main/docs/api/LearnerProgress.md#same-day-practice) during learning. A new word starts with English-to-Chinese and can return as Chinese-to-English with the same New label. A new meaning gets three questions and a review meaning gets two. Misses and slow answers can bring the next repeat forward without extending the task. The portal continues into any remaining assigned reviews automatically. Answer feedback, keyboard navigation and round statistics continue across the boundary. Leaving and returning resumes the remaining assignment using the server snapshot.

Extra learning shows its batch progress, and free review shows its remaining due count. The daily counter excludes the unassigned review backlog and includes extra-batch words.

一屏只显示一道题：选择题的作答方向说明、题干与发音区居中于上方空白，四个选项贴近底部操作区；填字母题的题干与完整词形保持在一起居中。底部操作区固定在拇指区同一位置，判分前为“不认识”（填字母题为“不认识”与“提交”并排），判分后同一位置换为“下一题”；没有剩余题目时换为“查看小结”。When an answer reaches the target, the button says **继续** until the progress read shows whether another question follows.375×667 及以上视口内题目、选项与底部操作无需滚动即可完整显示；更矮的视口或桌面卡片内题目空间不足时，先按题目区实际高度收紧间距与选项高度，内容仍放不下时只滚动题目区域，题干开头保持可达，选项滚动或聚焦后与底部裁切边界保留留白，底部操作区始终可见。原“不认识不扣分，蒙错会更频繁复习”说明不再显示。

判分结果只由选项标记表达，不再显示额外的答对/答错提示条：正确选项绿色并带勾，所选错误项红色并带叉，“不认识”只标出正确选项；其余选项减弱显示。填字母题按下方规则逐格标记并显示完整单词。The same result is announced once in a visually hidden polite live region (“回答正确”, “回答错误，正确答案是 …”).

The completion view shows the round's accuracy as a ring (correct answers out of answered questions), then tiles for answered, correct, and wrong or unknown answers, and any recorded check-in as a seal stamp. When nothing was answered, or no question could be issued, it shows a status mark instead of the ring, and without answers no tiles. “再看一眼没答对的词” lists each word that was answered wrong or unknown in this round once, with its meaning or word form. The list exists only in the page and closes with the session. In low windows the stamp stands beside the ring or the status mark. On desktop, and on a phone held sideways, it stands beside the result; on desktop the result stays in place while a long list scrolls. Exhausted scope offers **去追加词书或单元**. **返回今日** closes the session. **再来一组** is available when the server permits extra learning.

✕、桌面 Esc 和完成页“返回今日”随时退出专注层并刷新今日卡片；已判分的题目已由服务端记录，未判分题不提交、不计入进度。切换学生、退出登录、离开每日学习组件或路由变化时同样关闭专注层，并按下文取消规则处理在途请求。桌面可按 1–4 选择选项、Enter 进入下一题、Esc 退出；快捷键只在专注层打开时作用于当前题目（计划结束后被隐藏的未判分题不响应），焦点在输入控件时数字与 Enter 不响应（Esc 仍退出），焦点在按钮上时 Enter 保持按钮本身行为。After scoring, focus moves to 下一题, and a held Enter does not skip the following question. After a new choice question, focus returns to the layer, whose description is the question. A failure moves focus to its retry, or to the next step when there is no retry; the summary moves it to its title and announces the accuracy. A pronunciation button keeps the focus while its recording loads. In 单词筛查, number keys answer a new word only after 400 ms, so quick repeated keys do not answer unread words. In the full-screen layer, Tab stays inside it. Leaving the layer returns focus to the main action of the Today card. Keys pressed while the focus is on a control outside the layer, such as the open student menu, do not answer. In a fill question, the left and right arrow keys move between blanks. Letters that an input method commits together fill the following blanks, as pasted letters do. Full-width letters turn into the usual ones. Chinese characters never fill a blank; the page then asks for English input. Each blank is named by its place in its own word, and after the score by its result. 底部的按键提示只在桌面宽度显示，触屏设备不显示；提示只列当前可用的按键：判分前为 1–4 或 Enter 提交，判分后为 Enter 继续。

FillLetters shows the Chinese prompt and one inline Unicode-letter input per null pattern entry, without visible instruction or word-count text. Known and entered letters use the same modern sans typeface (Inter, also used for English prompts and the scored correct word). Known letters keep their natural width; each blank is a separate fixed-width tile, so consecutive missing letters remain countable. On a phone held sideways, the prompt and the letters share one row above the keyboard. A tablet in the desktop layout shrinks the session to end above its keyboard. Empty tiles are neutral, filled tiles are tinted, the focused tile is outlined in the brand color, and scoring tints each tile green or red; a wrong tile also has a bar along its bottom, and forced colors use solid and dashed borders. Visible whitespace creates whole-word groups, each shown as its own chip; punctuation and supplementary scalars stay in their word, with original pattern positions and blank order preserved. When the complete question fits vertically, each word has its own centered row. Shorter visual viewports or the on-screen keyboard use compact whole-word rows; long words reduce letter size to fit, and above a keyboard all letters do, down to 20 px. What still does not fit scrolls under the meaning, which stays in sight. With 360 px or less above the keyboard, the word-family diagram becomes one line over the letters. Layout is recalculated on viewport, question, feedback and available-area changes, while bottom actions remain visible. At a visual height of 600px or less, compact spacing reduces the heading and controls and removes unused pre-answer audio/answer placeholders, even if the layout viewport stays tall. Overflow begins at the reachable top of the question area; resizing scrolls only that area when necessary to keep the already-focused blank visible. Accessible group and input labels identify the word and blank. A web page cannot switch the input method: with an English keyboard each letter advances to the next blank, while a Chinese IME's keystroke advances only once its composition is committed. Input, paste, empty Backspace and IME composition follow the [frontend specification](../../../frontend/docs/frontend-spec.md#词汇计划入口). A complete answer submits the original-case letters in blank order; “不认识” submits unknown. Inputs lock during submission and after scoring; retry retains the original payload/timing. The full word comes only from the scored response. It appears below the blanks after a wrong or unknown answer, or after a correct one whose letters differ from it, for example in case; an exact correct spelling shows no extra line, because the tiles already spell it. Unknown answers clear unsubmitted letters and leave blanks neutral. Submitted blanks are marked by the same simple invariant scalar uppercase comparison as Student (no one-to-many expansion). Number shortcuts are inert for fill questions; Enter submits a complete answer or advances after scoring. Student switch, logout, question replacement and unmount clear all typed letters. Client state and buttons never replace Student authorization or judging.

同一时间只发一个学习请求；发音请求独立。Once a question or a scored result is on screen, only a progress read can still be running. The next action does not wait for it: the new request cancels that read and reads the progress again itself. The daily counter therefore adds the answer as soon as it is scored, and the next completed read replaces it with the server's number. When a read shows that the learning day has changed, the session ends: a scored result stays with a note that the counter starts again, and the next step closes the layer, where the Today card says so.作答失败后的重试保留原题与原选项、日期、计时，不偷偷改成另一答案；已判分结果在进度刷新或下一题失败后保留。过期/不存在题目可重新获取；503/网络失败有重试。切换学生、退出、离开每日学习组件会取消请求，并拒绝迟到响应更新新学生。页面不保证离线恢复或客户端计时精确度。

英译中题在题干旁显示带扬声器图标的“英”“美”发音按钮（aria-label 为“播放英音”“播放美音”），包括已作答和过期题。中译英与填字母只在收到当前题目的判分结果（答对、答错或不认识）后显示同样两个按钮；判分前该位置通常预留但隐藏且不可聚焦，避免判分后布局跳动；填字母题的上述紧凑高度状态省略空占位，判分后的真实发音按钮仍保留。发音按钮位于专注层题干下方，不嵌入选项、不作答或翻页；焦点在发音按钮时 Enter 沿用原生播放行为。每天学习与自由复习共用规则。

每道题默认自动尝试一次美音 en-US，时机按方向区分：英译中题干本身就是英文单词或短语，题目一显示即朗读，判分后不再自动重播；中译英与填字母先朗读会泄露答案，仍在当前题目判分结果（答对、答错或不认识）到达后、进度刷新之前尝试。不等待发音即可作答或继续学习，作答不打断在途或正在播放的题干朗读。英译中显示时的尝试若被浏览器播放策略拒绝（如移动端未获手势授权），判分时再补一次（拒绝在判分后才返回则在返回时补），仍拒绝则不再重试；缺失、HTTP/网络/无效响应或媒体错误不补。每日学习与自由复习共用规则。当前题目曾成功手动播放任一口音时不再自动尝试；判分时手动请求在途则优先等待它完成，成功则跳过，失败才进行仍属当前题目的单次判分尝试。手动点击可随时取代在途自动播放。自动尝试在异步请求前即消耗次数，缺失、HTTP/网络/无效响应、浏览器策略拒绝或媒体错误均静默降级，不改变已有提示、polite live 区域或其清空时间，不影响学习；进度刷新重试或下一题失败不重播、不重复判分。只有新题或会话才重置次数，无持久化标记；浏览器不保证允许自动播放，仍可手动收听。

每次手动点击现取一个口音，ready/stale 使用一个 Audio 播放器；不缓存、不合成语音。手动请求的 missing 在按钮旁的 polite live 区域提示“暂无发音”，HTTP/网络、媒体策略拒绝或解码错误提示“发音暂不可用”，约3秒后清空。A recording that takes longer than a moment shows a spinner on its button. The button of the accent being loaded ignores further presses but keeps the focus (`aria-disabled`); 学习操作继续可用。新点击取消旧发音请求并停止播放器；换题、隐藏题卡、切学生、退出、离开组件/卸载均取消并 pause、清空 src，迟到响应及媒体回调不得影响新题/学生。URL 只在当前请求与播放器内存中，不写 storage、console 或埋点；媒体播放不附加浏览器 JWT 或 Identity 凭据。

Student 未升级时发音404/503只显示暂不可用，其他学习功能继续。Student先部署；浏览器须可访问签名URL，HTTPS页面须使用HTTPS媒体。真实部署与移动设备播放仍须维护者验收，受控替身不代表上线。

## 验证与回滚

- `src/user_portal/backend`：Release build/test；VocabularyLearningBoundaryTests 通过实际 BFF HTTP 验证认证、关联、规范 JSON、出站安全、错误状态与题目投影。
- `src/user_portal/frontend`：`npm ci`、`npm run build`。
- 仓库根：`node --test tests/frontend/vocabulary-learning.test.cjs tests/frontend/vocabulary-plans.test.cjs tests/frontend/vocabulary-stats.test.cjs tests/frontend/portal-login.test.cjs`；实际 Vue composable 与编译器验证取消、重试、幂等载荷与已判分结果保留、三方向/口音的按钮、判分后单次自动尝试、手动优先竞态、静默失败不改变提示及计时、独立音频取消和媒体迟到回调，并用真实模板验证教师调整提示的 7 天窗口、本地日期、无效值和学生切换后清空。
- 构建后运行 `node tests/frontend/vocabulary-phrases.browser.cjs`（沿用外部 Playwright；必要时设置 `NODE_PATH`），验证真实每日/自由复习页面的短语整词分组、空间充足时逐词分行、矮视口紧凑排列及恢复、输入与判分；均使用本地虚构响应。
- 受控浏览器 fixture 与使用方式见[前端测试入口](../../../../../tests/frontend/README.md)；模拟数据验证构建页面，不替代真实部署联测。专注答题层须在 375×667、390×844 与桌面宽度检查题目、选项与底部操作一屏放下且无需滚动，判分后不出现额外提示条，✕/Esc 退出后今日卡片进度已刷新。
- 仓库快速检查与文档检查沿用 AGENTS.md 及 documentation-policy。

自动发音可仅撤除判分触发并保留手动播放；没有需迁移的持久化状态。无数据库变更。撤除发音按钮与 BFF 发音路由即可回滚发音；撤除每日学习入口可回滚该页面，Student 计划与学习记录保留。

## 有限继续学习批次

**再来一组** resumes an open batch with its server ID, or starts a new one with a fresh UUID. Requests and retries use the same batch ID. An unfinished batch from a previous day can resume once today is complete. The portal requests `mode: "extra-review"`. The batch targets the daily total (50 for a 25+25 plan) and counts distinct previously learned words. Lexarbor prioritizes final misses and other difficult words from both groups before due words and early reviews. The independent batch counter uses the actual available count, even when all new words in scope have been learned. Cards already rated in today's assignment retain their schedule. The layer takes batch progress directly from issuance and from a matching answer snapshot. Older providers, missing or unusable answer progress, and mismatched batch IDs fall back to the Today read. Completion and exit refresh Today. A transient refresh failure after grading keeps the score visible and lets the student continue or retry the progress read.

After the last word, **查看小结** requests the final status. On `extra-batch-completed` the summary shows the actual completed batch size, including a short batch. With no eligible cards, the portal displays 暂无可复习的词. Another batch requires an explicit **再来一组**. The button appears only when the provider advertises `extraReviewBatchSize`. Legacy `extra` batches are kept separate.

BFF接受extra或extra-review模式的合法extraBatchId，规范化后转发；批次响应严格投影id/target/required/completed/completedAt，计数须非负且 completed<=required<=target，本批完成时还须完成时间与数量一致。词表、定位、答案和未知字段丢弃。账户关联、取消、迟到响应隔离、答案和发音保护沿用既有边界。
