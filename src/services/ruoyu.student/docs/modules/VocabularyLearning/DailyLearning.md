# DailyLearning — 每日新词与复习编排、出题与判分

> 状态规则的唯一权威位置是 [ADR-0019 统一语义模型](../../../../../../docs/adr/0019-vocabulary-learning-context.md)；
> 术语见 [docs/contexts/vocabulary-learning/CONTEXT.md](../../../../../../docs/contexts/vocabulary-learning/CONTEXT.md)。
> 本文档只记录接口契约、错误码、配置与实现事实，不复制状态规则。
> 同模块的 [VocabularyLearning](./README.md)（记忆卡与 FSRS 核心，IKKT4S）与
> [VocabularyPlan](./VocabularyPlan.md)（计划与词库客户端，IKKT4U）是本模块的依赖。

## 功能与一句话概括

为 Vocabulary Learning 上下文提供每日学习编排：选词（新词按 IKKT3Y 顺序）、到期复习调度、
经 Lexarbor 单题接口出题（正确答案不出域）与判分（FSRS 评分），以及打卡口径的 PlanDay 维护（IKKT4V）。

## HTTP 接口（`/api/vocabulary`）

受信任内部调用（ADR-0002/ADR-0019）：本组端点**不新增认证**，`studentId` 由 Portal 在请求边界
校验身份后注入，并原样传递学生本地日期（`localDate`，YYYY-MM-DD）与时区偏移
（`tzOffsetMinutes`，-720..840，与 Homework 同范围）。浏览器不得直连 Lexarbor。

| 方法与路径 | 用途 |
|---|---|
| `GET /api/vocabulary/students/{studentId}/today?localDate=&tzOffsetMinutes=` | 当日快照：新词目标/已学、范围内复习要求/已完成、全部到期复习数、是否已打卡、是否可再学一组，以及快照所属计划的 `teacherAdjustedAt`（见下） |
| `POST /api/vocabulary/students/{studentId}/questions/next` | `{mode: new\|review\|extra}` + `localDate`/`tzOffsetMinutes`（query）：下一题或 `done`（含 reason） |
| `POST /api/vocabulary/questions/{questionId}/answer` | `{studentId, letters \| optionId \| unknown: true, elapsedMs, localDate, tzOffsetMinutes}`：判分并返回正确选项 ID 或完整单词与结果 |

成功响应沿用 `{success:true, data:…}` 信封；失败响应为 `{success:false, code, message}`。

**today 的 `teacherAdjustedAt`**（IKLY0N）：`data.teacherAdjustedAt` 是 `planId` 对应计划最近一次教师修改
（`vocab_plan_change` 中 actor=teacher 且 action=update）的时间，ISO-8601 UTC；从未被教师修改时为 `null`。
口径与 [VocabularyPlan](./VocabularyPlan.md)「教师调整时间 teacherAdjustedAt」节相同；查询沿用请求的取消令牌，查询失败按
`VOCAB_LEARNING_INTERNAL`（500）整体失败，不返回部分数据。

**Question and answer contract**: directions `EnglishToChinese` and `ChineseToEnglish` retain
`{id,kind,direction,prompt,options:[{optionId,text}],expiresAt}` and answer data
`{questionId,result,correctOptionId,rating,dueAt}`. A saved `FillLetters` question has exactly
`{id,kind,direction:"FillLetters",prompt,pattern,expiresAt}`. Each pattern entry is null (a blank)
or one Unicode scalar string, including supplementary letters; visible punctuation, spaces and
other nonletters are preserved. Pending daily and free-review reuse returns the saved pattern.
No options, complete answer, hidden letters, correct-option marker or Lexarbor IDs are returned.

Answer with exactly one action: `letters:["P","O","E"]`, `optionId`, or `unknown:true`.
`unknown:false` is not an action. FillLetters accepts letters or unknown; directions 1–2 accept
optionId or unknown. Letters must be an array with exactly one Unicode letter scalar per blank;
null, empty, wrong-type, multiple-scalar and nonletter entries, wrong counts, conflicting actions
and letters for a choice question return fixed 400 `VOCAB_LETTERS_INVALID` without changing
Attempt, AnsweredAt, Card or PlanDay. There is no 64-blank limit. Comparison uses
`Rune.ToUpperInvariant` per hidden scalar, without normalization, spelling variants or case
expansion. Attempt retains the original case; unknown and multiple choice save no filled letters.

Only after saved judging, FillLetters answer data is
`{questionId,result,correctOptionId:null,correctWord,rating,dueAt}`. Correct/Good or Hard,
Wrong/Again and Unknown/Again all reveal the saved complete word to the owning student.
Repeated/concurrent answers use the first saved result, rating and word, with one Attempt and
at most one scoring attempt. The existing two-transaction boundary remains: cancellation before
the first commit writes nothing; an Attempt/AnsweredAt commit survives later scoring/day
failure or cancellation. Retry returns the saved answer without inventing missing scoring or
progress. Replay dueAt remains the current card due date, or the saved answer time when no card
exists; concurrent card updates can change it. Lifecycle authority remains ADR-0019.

New FillLetters review issuance is controlled by `VocabularyLearning:FillLettersEnabled`
(default `false`). With the switch off, reviews draw uniformly between directions 1–2 with the
existing Lexarbor request. With it on, eligible card keys draw uniformly among all three types;
other keys still use directions 1–2. New and extra-set words always use EnglishToChinese.

FillLetters requests the existing Lexarbor question with `chineseToEnglish=true`, taking its
prompt and correct option text as the saved answer word and discarding every option. Eligibility
and hiding use Unicode letter scalars (`Rune.IsLetter`), with one pattern slot per scalar. Words
need at least three letters and one hideable letter. Each space/hyphen segment's first letter
and all nonletters (including punctuation and combining marks) remain visible. Hidden count is
40% of the letters rounded away from zero, at least one and capped at the hideable count;
positions are sampled uniformly without replacement. `explode` has three blanks; the `l`/`a` in
`look after` and `w`/`k` plus hyphen in `well-known` stay visible.

If returned content is ineligible despite the saved key, draw uniformly between directions 1–2:
ChineseToEnglish reuses that response; EnglishToChinese fetches once more with the same target.
Missing correct options use the existing catalog-unavailable failure. Failures, timeouts and
cancellation in either fetch write no learning state. The distribution is uniform per issued
question, with no balancing per card. Pattern and answer remain only in the saved question;
pending reuse does not draw or regenerate. Disabling the switch stops new FillLetters issuance
while saved questions remain reusable, judgeable and subject to the existing audio guard.
Statistics and Portal support retain their owners under
[IKMCXG](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKMCXG). Follow the
[deployment conditions](../../development/Deployment.md#填字母存储升级与回退) before enabling it.

`done` 的 reason：`new-words-completed`（当日新词目标已达成）、`no-due-reviews`（无到期复习）、
`scope-exhausted`（范围内全部单词都已有卡，此时计划 Completed 并刷新 total_words）；`no-reviewable-due-cards`（到期卡均缺定位或词库目标不可用，保留历史）。

## 题目发音

`GET /api/vocabulary/questions/{questionId:guid}/audio?studentId={guid}&locale={en-GB|en-US}`
是受信任的内部只读入口。BFF 必须先校验登录账户与 studentId 的关联；Student 校验已存题目归属，
不接受任意 wordId。英译中随时可听，中译英和填字母必须等已保存 `AnsweredAt`，包括答错和“不认识”；
过期未答仍锁定，自由复习同样适用。只读取已提交的 `AnsweredAt`，不等待或补写后续 FSRS；
作答提交前读到未答返回409，提交后重试解锁，即使后续评分失败或取消。状态和并发规则的权威见
[ADR-0019 题目发音](../../../../../../docs/adr/0019-vocabulary-learning-context.md#题目发音只读)。

studentId 必须恰好一次、是非空 GUID；locale 必须恰好一次，且区分大小写为 en-GB 或 en-US。
参数非法分别返回400 `VOCAB_STUDENT_ID_REQUIRED` / `VOCAB_AUDIO_LOCALE_INVALID`；无题与他人题均404
`VOCAB_QUESTION_NOT_FOUND`；中译英或填字母未答409 `VOCAB_AUDIO_LOCKED`，不调用 Lexarbor。

允许时用题目保存的完整 wordId/bookId/meaningId 调用
`GET {Lexarbor:BaseUrl}/api/vocabulary/{wordId}/audio?bookId=&meaningId=&locale=`，全部值转义，
只请求一个口音。使用既有匿名内网 HttpClient 和5秒超时，不新增配置。200响应严格投影
`{success:true,data:{locale,status,url,expiresAt}}`，只有这四个 data 字段。ready/stale 原样返回绝对
HTTP(S) URL 和 UTC ISO 时间，stale 可直接播放；missing 的 URL/时间均 null。上游404也成功返回missing。
其他状态（含400/422/429/5xx）、网络/超时、错误信封、非JSON、条目不恰好一个、口音不匹配、
未知status、缺字段/非法类型、非HTTP(S) URL或非法/非UTC时间统一503 `VOCAB_AUDIO_UNAVAILABLE`，
固定英文消息不含上游正文。请求取消沿仓储、HTTP和正文读取传播，不转成503。
所有成功与业务失败响应带 `Cache-Control: no-store`。

不写题目、Attempt、Card或PlanDay，不改FSRS、进度或打卡，也不缓存链接。日志/异常不记录签名URL。
URL是短期凭证，只经本响应→BFF白名单→当前浏览器媒体请求；Student不抓取音频，BFF不代理下载，
浏览器媒体请求不携带BFF Bearer。BFF/前端不得写storage、分析日志或持久化，每次点击现取，不自动播放。
签出后无法撤销，拿到链接者在 Lexarbor `Audio:PlaybackTtlSeconds`（默认900秒）内可下载。
Lexarbor已知wordId的内网匿名公开接口仍可直取；这属于部署边界，前端隐藏按钮不能代替服务端校验。
签名前存储检查最长60秒，超过Student5秒超时会503；本项不调整。

Student先部署，Portal后部署。Lexarbor须≥v0.1.3且打开音频、配置S3并上传MP3；实际部署和手机播放
需独立验收，受控测试不代表已上线。旧Portal无需调用新路由；无迁移，可回退Student路由而不改数据。
本能力是题目发音，下面“不包含”的听音题型仍不包含。

验证：`Tests/Vocabulary/VocabularyAudioTests.cs` 使用随机端口Kestrel、严格仓储替身与受控HTTP覆盖
门禁、四字段响应、上游校验、无写入、固定错误与取消；已有出题/作答合同保持。

## 错误码

| code | HTTP | 语义 |
|---|---|---|
| `VOCAB_PLAN_NOT_FOUND` | 404 | 无进行中计划（today/next 需要 Active 计划） |
| `VOCAB_QUESTION_NOT_FOUND` | 404 | 题目不存在或不属于该学生 |
| `VOCAB_QUESTION_EXPIRED` | 410 | 题目已过期（默认 30 分钟），不判分 |
| `VOCAB_DAY_NOT_COMPLETED` | 409 | 当天打卡未完成，不能开始再学一组 |
| `VOCAB_LETTERS_INVALID` | 400 | Invalid letters, action combination or direction; fixed message without submitted content |
| `VOCAB_OPTION_INVALID` | 400 | 所选选项不属于该题目，或 optionId 与 unknown 同时/均未提供 |
| `VOCAB_MODE_INVALID` | 400 | mode 不是 new/review/extra |
| `VOCAB_LOCAL_DATE_INVALID` / `VOCAB_TIMEZONE_INVALID` | 400 | localDate 非法 / 时区偏移超出 -720..840 |
| `VOCAB_ELAPSED_INVALID` | 400 | elapsedMs 不在 0..86400000 |
| `VOCAB_CATALOG_UNAVAILABLE` | 503 | Lexarbor 5xx/429/超时/网络故障或未配置；**开始学习/发题 503 且不改任何状态，已发出的题目仍可判分** |

## 关键决定

- **选词（IKKT3Y 技术决定）**：新词 = 范围内尚无任何对应卡（键 = normalizedWord + meaningKey，
  含跨书同键）的**单词**；一个单词的未学词义同一天一起出、计数按单词（作答时按"批次内全部
  题目已判分"结算一次）。顺序 = scope 单元顺序（单元范围 = 计划 unitIds 顺序；整书 = 单元号升序）、
  Section（A、B、无）、Lexarbor 返回顺序；整书范围未分配单元的词条排最后。
- **今日复习**：该学生全部到期卡（不限书）按到期时间升序出题；当天打卡只要求**首次生成 PlanDay
  时快照的范围内到期卡**集合复习完（`due_in_scope`/`reviewed_in_scope` 卡键集合，快照后到期/学习
  步骤重现的卡不计入当日要求）。范围外到期词计入 `allDue` 展示、可复习，但不影响打卡。
- **再学一组**：打卡完成后 `mode=extra` 继续取新词（同选词规则，不设每日组数上限），计入
  `new_words_learned` 与进度；次日 PlanDay 目标仍为 `daily_new_words`。
- **计划完成发现归属选词路径**：选词器扫描发现范围内全部单词都已有卡时，刷新 `total_words`
  为当前范围词数并 `MarkCompletedIfAllLearnedAsync`（单条 complete 留痕）。最后一个新词学完时
  不会即时完成计划——完成在下一次 `next`（次日新词或再学一组）触达选词器时被发现；这是为
  避免每次作答都全量扫描词库与保证词库故障时仍可判分的有意取舍。
- **判分与并发**：错/不认识 → Again；对且实际用时（客户端上报与服务端 issuedAt→answeredAt
  取较大值）超过选择题 `SlowAnswerMs`（填字母用 `FillLettersSlowAnswerMs`）→ Hard；否则 Good。attempt 与 issued_question 一对一
  （主键兜底）：并发重复提交第二次整体失败后重读首次结果，卡只更新一次；过期（410）不判分。
- **出题容错**：单元 404/422 → 去掉 `unitId` 用整书重试一次；仍失败或词/词义 404 → 该词义本次
  跳过并记录告警（不计入打卡要求，不卡死当天）。复习题不带 `unitId`（目标卡可能跨书，
  定位信息复用该学生同卡最近一次已发题目的完整bookId/wordId/meaningId，不使用当前计划书ID）。所有请求固定 `sameEntryKind=true`，
  未分类词条由词库侧按单词处理。
- **方向**：新词/再学一组固定英译中；复习按上面的开关与资格规则随机选择题型。
- **PlanDay 归属**：作答按请求 `localDate` 归属（跨时区/跨零点）；`completedAt` 一旦写入不撤销，
  后续进度仍可计入同日但完成时刻不变。作答路径生成当日行时若词库不可用，退化为空复习快照
  （已发出的题仍可判分；该日范围内复习要求因此缺失，属已知边界）；`today`/`next` 首次生成
  失败则直接 503 且不落任何行。
- **性能取舍**：每次选词从范围头扫描词库分页（跳过已有卡/在途词），扫描在第一个可学单词处
  停止；一个单词的全部词义一次签发后由待答队列复用，词库扫描次数 ≈ 当日学到的单词数。

## 配置

| 键 | 默认 | 说明 |
|---|---|---|
| `VocabularyLearning:SlowAnswerMs` | 8000 | 答对但用时超过该毫秒数评 Hard |
| `VocabularyLearning:FillLettersEnabled` | false | Enable new FillLetters review issuance only after the coordinated Student and Portal rollout; saved questions remain usable when false |
| `VocabularyLearning:FillLettersSlowAnswerMs` | 15000 | Correct fill-in-letters answers above this duration receive Hard; must be strictly positive |
| `VocabularyLearning:QuestionExpiryMinutes` | 30 | 题目有效期（分钟），过期作答 410 |

与 `VocabularyLearning:Fsrs` 相同模式：启动时校验，非法值使启动失败，错误只引用对应配置键。

## 不包含（由后续任务实现，见 IKKT3Y 拆分）

易错词/打卡率统计（IKKT4W；词汇量概览见 [Overview](./Overview.md)）、User Portal 页面（IKKT4X）、听音题型（填字母已支持存储、投影、判分、默认关闭的签发与发音门禁；统计与 Portal 支持仍见 IKMCXG）、
FSRS 参数优化器。无进行中计划的到期复习使用独立入口，见 [FreeReview](./FreeReview.md)，不生成计划日。

## 数据库依赖

- 表 [vocab_plan_day](../../database/tables/vocab_plan_day.md)、
  [vocab_issued_question](../../database/tables/vocab_issued_question.md)、
  [vocab_attempt](../../database/tables/vocab_attempt.md)
  （迁移 `20261011020000_AddVocabularyLearningDaily`，`DatabaseInitializer` 双轨幂等建表）。
- 三张表均随学生级联删除（issued_question 直挂 `student_profile`；plan_day/attempt 经
  plan/question 链式级联）。

## 验证入口

- 领域行为（InMemory）：`Tests/Vocabulary/VocabularyLearningServiceTests.cs`
  （场景：学完当日新词完成/范围内复习要求/范围外到期词、多词义计 1 词、跨书同键、
  再学一组、范围学完 Completed + total_words 刷新、判分映射、重复提交、过期、单元重试、
  跳过、词库故障不改状态、本地日期归属）。
- FillLetters: `Tests/VocabularyFillLettersAnswerPostgresTests.cs` covers real PostgreSQL/HTTP projection, scalar judging, invalid-input no-write fingerprints, concurrency and both save boundaries; `Tests/Vocabulary/VocabularyLearningOptionsTests.cs` covers startup validation.
- Issuance: `Tests/Vocabulary/VocabularyFillLettersIssuanceTests.cs` uses real PostgreSQL and controlled Lexarbor HTTP for switch/type selection, saved safe projection, both fallback directions, pending reuse after disablement and no-write failures/cancellation in either fetch. `Tests/Vocabulary/LetterHidingTests.cs` checks scalar/segment/count properties across seeds and uniform subset selection.
- HTTP 契约（Kestrel）：`Tests/Vocabulary/VocabularyLearningHttpEndpointTests.cs`
  （出题响应不含对错字段的序列化断言、参数校验、404/409/410/503 信封）。
- Lexarbor 客户端与适配器（伪造 HTTP）：`Tests/Vocabulary/LexarborQuestionClientTests.cs`
  （请求形状含 sameEntryKind、404/422/5xx 映射、不泄露响应体、IKKT3Y 排序）。
- PostgreSQL：`Tests/VocabularyDailyPostgresTests.cs`（并发作答只评分一次、并发生成单行、
  级联删除）、`Tests/VocabularyDailyMigrationPostgresTests.cs`（迁移三形态 + Down 只删新表）。
- 需要环境变量 `STUDENT_SCAN_TEST_CONNECTION`（与其他 Student PostgreSQL 套件相同的专用
  PG15 管理员连接串）。
- 真实镜像冒烟：`ghcr.io/philfanzhou/lexarbor` 须含 #239/#240（`edge` 或 ≥0.1.2 版本镜像；
  `latest`/`0.1.1` 不含），完成一天学习与一次复习的端到端核对。
