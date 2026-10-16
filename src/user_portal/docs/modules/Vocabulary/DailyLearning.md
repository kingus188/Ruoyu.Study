# 学生每日词汇学习

“背单词”下的“每日学习”提供今日新词、全部到期复习和再学一组。计划管理入口继续独立使用；统计和作业卡片不在本页面。状态与调度引用 [ADR-0019](../../../../../docs/adr/0019-vocabulary-learning-context.md)，下游 DTO 与判分规则引用 [Student DailyLearning](../../../../services/ruoyu.student/docs/modules/VocabularyLearning/DailyLearning.md)。没有进行中计划（含已结束）时，仍显示独立到期复习和创建计划入口，见[无计划复习](./FreeReview.md)。

## BFF

需要已认证账户与关联学生；浏览器只访问 `/api/vocabulary`，不直连 Student 或 Lexarbor。

| 方法与路径 | 参数 |
|---|---|
| `GET students/{studentId}/today` | query: `localDate`, `tzOffsetMinutes` |
| `POST students/{studentId}/questions/next` | 同上 query；body: `{mode:"new"\|"review"\|"extra"}` |
| `GET questions/{questionId}/audio?studentId=…&locale=en-GB\|en-US` | 只读题目发音；locale 严格区分大小写且恰好一次 |
| `POST questions/{questionId}/answer?studentId=…` | body: `{optionId\|letters\|unknown:true,elapsedMs,localDate,tzOffsetMinutes}` |

每次先以 StudentAuthorizationService 校验账户关联，再用服务端规范 studentId 构建白名单请求。客户端 body 的 studentId/actor/额外字段不透传，浏览器 JWT 与 Identity 凭据不出站。题目 ID 与可信 studentId 同时交给 Student，由其校验题目所有权；伪造他人题目返回 404，不判分。不创建任意题目内容读取 API；题目发音只使用已签发题目的 ID。

日期严格为 `yyyy-MM-dd`，偏移为 UTC 加到本地的分钟数（-720..840），用时为 0..86400000 毫秒。重复 query 或冲突大小写/同名 JSON 字段返回 400；等价 JSON 字段规范为唯一 camelCase。ID 当作不透明值，不由文本推断答案。

Question directions are exactly `EnglishToChinese`, `ChineseToEnglish` and `FillLetters` on both
next routes. Choice questions retain four `{optionId,text}` entries and only
`id,kind,direction,prompt,options,expiresAt`. FillLetters returns exactly
`id,kind,direction,prompt,pattern,expiresAt`: pattern entries are one Unicode scalar string or
null, with at least one null. Visible punctuation, spaces and supplementary scalars remain
unchanged. Missing/invalid patterns, an unknown direction, or any `options` field on a fill
question (including null) fail with 503 `VOCAB_UNAVAILABLE`. Complete answers, hidden-letter
metadata, Lexarbor IDs and other upstream fields never enter this projection.

Answer with exactly one action: a nonempty GUID `optionId`, `letters:["P","O","E"]`, or
`unknown:true`. `unknown:false` is not an action. Letters must be a nonempty array of strings,
each exactly one Unicode letter scalar; supplementary letters are supported without changing
case or normalizing. Empty/malformed values, nonletters, conflicting duplicate keys or action
combinations return 400 `VOCAB_INVALID_REQUEST` without a Student call. Equivalent repeated
keys are canonicalized once. There is no 64-entry ceiling. Student checks the direction and
number of blanks, judges and owns replay; the BFF forwards the letters unchanged with only the
validated owner. Retry returns the saved Student result rather than judging locally.

Successful answer data is limited to `questionId,result,correctOptionId,rating,dueAt`, plus
`correctWord` for a fill answer. The question ID must match the requested nonempty GUID;
result is `Correct|Wrong|Unknown`, rating is `Again|Hard|Good|Easy`, and dueAt is a valid date-time.
Fill answers require a nonempty string correctWord and explicit `correctOptionId:null`;
choice answers require a nonempty GUID correctOptionId and no correctWord field. Missing,
invalid or mixed shapes fail with 503; unknown extra fields are discarded. The word is available
after Correct, Wrong or Unknown, including replay. Student 400 `VOCAB_LETTERS_INVALID` is
preserved with the fixed public message “填入的字母无效，请检查后重试”.

All daily/free next-question and answer responses have `Cache-Control: no-store`, including
success, protocol failure and authentication/ownership/input failures (401/403/400). Audio
keeps the same policy.

today 响应原样透传，包括 Student 的 `teacherAdjustedAt`（该计划最近一次教师修改参数的 UTC 时间，未被老师调整时为 null，口径见 [Student DailyLearning](../../../../services/ruoyu.student/docs/modules/VocabularyLearning/DailyLearning.md)）。

预期 400/403/404/409/410/422/503 保留 HTTP 状态，已知 code 转 errorCode，消息固定且不含原文；其他状态、无效响应、超时与网络错误为 503。复用计划入口注册的无凭据 StudentVocabulary HttpClient 与 5 秒超时。

发音先校验登录与学生关联，再转发服务端规范 studentId 与非空 GUID questionId；重复或非法 locale 返回400 `VOCAB_INVALID_REQUEST`。成功只投影 `locale/status/url/expiresAt`：口音须匹配请求，ready/stale 须为绝对 HTTP(S) URL 与合法时间，missing 两字段须为 null，缺失字段/非法类型/未知状态等返回503 `VOCAB_UNAVAILABLE`。额外词库/资源元数据丢弃。所有发音响应（含认证401、关联403及参数失败）均 `Cache-Control: no-store`。复用匿名 StudentVocabulary 客户端，不记录签名 URL。

发音错误固定按 code 映射：409 `VOCAB_AUDIO_LOCKED` 为“作答后才能听这道题的发音”；503 `VOCAB_AUDIO_UNAVAILABLE` 为“发音暂不可用，请稍后再试”；400 `VOCAB_AUDIO_LOCALE_INVALID` 为“发音口音无效”。404及原有学习接口保留既有安全消息。底层权限、只读事件与数据不变保证引用 [Student 题目发音](../../../../services/ruoyu.student/docs/modules/VocabularyLearning/DailyLearning.md#题目发音)，前端不另维护解锁状态。

## 页面

页面以“今日任务”卡片分开显示今日新词已学/目标、范围内复习已完成/要求两条进度和全部到期数；范围外到期不改变打卡要求，已打卡显示完成标记。完成状态与再学一组权限以 today 为准。today 的 `teacherAdjustedAt` 是合法 ISO 时间且在客户端当前时间往前 7 天内（含 7 天整）时，卡片内显示提示条“老师在 M 月 D 日调整了你的计划”（学生本地时区日期）；为 null、字段缺失（Student 尚未升级）、超过 7 天或不是合法时间时不显示，页面其余部分照常。只提示调整日期，不显示改动内容、教师姓名，也不提供已读隐藏；无计划的自由复习页不显示。7 天按客户端时钟计算，不保证与服务器一致。未出题时三个模式入口中只高亮一个建议项（依次为未完成的新词、未完成的范围内复习或仍有到期、可再学一组），仅为视觉提示，不自动出题；已判分后模式入口作为次要切换保留。新题出现时滚动到题目卡。四选项及“不认识”提交后显示正确答案，所选错误项标红，说明“不认识不扣分，蒙错会更频繁复习”只在作答前显示。桌面可按 1–4 选择选项、Enter 进入下一题；快捷键只作用于当前可见的题目卡（计划结束后被隐藏的未判分题不响应），焦点在输入控件时不响应，焦点在按钮上时 Enter 保持按钮本身行为，触屏设备不显示按键提示。客户端记录展示到作答用时，服务端仍按自身时间兜底。

FillLetters uses the Chinese prompt, the label “填写缺少的字母” and one Unicode-letter box per null pattern entry; visible spaces, punctuation and supplementary scalars are preserved. Input, paste, empty Backspace and IME composition follow the [frontend specification](../../../frontend/docs/frontend-spec.md#词汇计划入口). A complete answer submits the original-case letters in blank order; “不认识” submits unknown. Inputs lock during submission and after scoring; retry retains the original payload/timing. The full word is shown only from the scored response, with each blank marked by the same simple invariant scalar uppercase comparison as Student (no one-to-many expansion). Number shortcuts are inert for fill questions; Enter submits a complete answer or advances after scoring. Student switch, logout, question replacement and unmount clear all typed letters. Client state and buttons never replace Student authorization or judging.

同一时间只发一个学习请求；发音请求独立。作答失败后的重试保留原题与原选项、日期、计时，不偷偷改成另一答案；已判分结果在进度刷新或下一题失败后保留。过期/不存在题目可重新获取；503/网络失败有重试。切换学生、退出、离开每日学习组件会取消请求，并拒绝迟到响应更新新学生。页面不保证离线恢复或客户端计时精确度。

英译中题在题干旁显示“英 🔊”“美 🔊”（aria-label 为“播放英音”“播放美音”），包括已作答和过期题。中译英与填字母只在收到当前题目的判分结果（答对、答错或不认识）后，在选项下显示“正确答案读音”两个按钮。按钮不嵌入选项、不作答或翻页；焦点在发音按钮时 Enter 沿用原生播放行为。每天学习与自由复习共用规则。

每次手动点击现取一个口音，ready/stale 使用一个 Audio 播放器；不缓存、不自动播放、不合成语音。missing 在按钮旁的 polite live 区域提示“暂无发音”，HTTP/网络、媒体策略拒绝或解码错误提示“发音暂不可用”，约3秒后清空。仅当前请求的口音按钮禁用，学习操作继续可用。新点击取消旧发音请求并停止播放器；换题、隐藏题卡、切学生、退出、离开组件/卸载均取消并 pause、清空 src，迟到响应及媒体回调不得影响新题/学生。URL 只在当前请求与播放器内存中，不写 storage、console 或埋点；媒体播放不附加浏览器 JWT 或 Identity 凭据。

Student 未升级时发音404/503只显示暂不可用，其他学习功能继续。Student先部署；浏览器须可访问签名URL，HTTPS页面须使用HTTPS媒体。真实部署与移动设备播放仍须维护者验收，受控替身不代表上线。

## 验证与回滚

- `src/user_portal/backend`：Release build/test；VocabularyLearningBoundaryTests 通过实际 BFF HTTP 验证认证、关联、规范 JSON、出站安全、错误状态与题目投影。
- `src/user_portal/frontend`：`npm ci`、`npm run build`。
- 仓库根：`node --test tests/frontend/vocabulary-learning.test.cjs tests/frontend/vocabulary-plans.test.cjs tests/frontend/vocabulary-stats.test.cjs tests/frontend/portal-login.test.cjs`；实际 Vue composable 与编译器验证取消、重试、幂等载荷与已判分结果保留、两方向/口音的按钮、缺失/失败提示、独立音频取消和媒体迟到回调，并用真实模板验证教师调整提示的 7 天窗口、本地日期、无效值和学生切换后清空。
- 受控浏览器 fixture 与使用方式见[前端测试入口](../../../../../tests/frontend/README.md)；模拟数据验证构建页面，不替代真实部署联测。
- 仓库快速检查与文档检查沿用 AGENTS.md 及 documentation-policy。

无数据库变更。撤除发音按钮与 BFF 发音路由即可回滚发音；撤除每日学习入口可回滚该页面，Student 计划与学习记录保留。
