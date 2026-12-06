# ADR-0027：学生生词本与 Lexarbor 释义投稿

- 状态：Accepted（维护者 2026-11-01 确认业务规则；Lexarbor 侧随 [Lexarbor#331](https://github.com/philfanzhou/Lexarbor/pull/331) 合入，Ruoyu.Study 侧随本仓库同名变更实施）
- 日期：2026-11-01
- 上下文：Vocabulary Learning / Teaching Staff / 外部 Lexarbor
- Amended 2026-11-03 ([#IKSFVY](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKSFVY)): a rejected submission keeps the notebook item with Lexarbor's reason instead of removing it silently. The reason comes from Lexarbor's review outcome metadata ([Lexarbor#350](https://github.com/philfanzhou/Lexarbor/issues/350)).
- Amended 2026-11-03 ([#IKSFVZ](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKSFVZ)): the student or a teacher of that student can edit a rejected item's word, part of speech and meaning and resubmit it for review.
- Amended 2026-11-03 ([#IKSFW0](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKSFW0)): an item whose submission was approved with changed text is marked 审核时已修改 and keeps the text that was entered and the review note.
- Amended 2026-11-11 (maintainer confirmed the rules in design discussion; depends on [StructaDoc#209](https://github.com/philfanzhou/StructaDoc/issues/209)): a student or a teacher can add words from a photo of a printed word list. Student recognizes the photo through StructaDoc's non-archiving text recognition, has an LLM check and structure the recognized text, matches each row against Lexarbor (preferring existing meanings), and the user confirms a preview before anything is added. See [Photo import](#photo-import).
- Amended 2026-11-11 (maintainer decision, same discussion): a pending Meaning Submission is no longer learned before Lexarbor approves it, for every way of adding. Lexarbor's review, optionally automatic, is the single validity check before a new word is learned. See [Learning waits for approval](#learning-waits-for-approval).
- Amended 2026-11-15: Student reads OCR rows locally and uses Lexarbor batch exact lookup. Multiple catalog meanings require a user selection. An unlisted word keeps the OCR spelling and whole printed definition. This supersedes the text-model steps in the November 11 photo import amendment.
- Amended 2026-12-06: Lexarbor owns notebook photo recognition ([ADR-0033](0033-lexarbor-learner-handoff.md)). Lexarbor transcribes the photo with its configured vision model in a single call and matches the entries against its own catalog ([Lexarbor#465](https://github.com/philfanzhou/Lexarbor/pull/465)). Photo imports run as durable Lexarbor tasks ([Lexarbor#469](https://github.com/philfanzhou/Lexarbor/pull/469), [#470](https://github.com/philfanzhou/Lexarbor/pull/470)). Student forwards requests and does not call StructaDoc. This supersedes the StructaDoc and OCR steps of the November 11 and November 15 amendments. See [Photo import](#photo-import).
- 修订范围：ADR-0019 第 3 条「Student 对 Lexarbor 只读匿名调用、不新增服务凭据」，仅对本 ADR 的投稿接口放开；其余 Lexarbor 边界、不可用语义与内容可变规则继续适用。ADR-0026 的「必须有新词范围」不变，本 ADR 只在新词来源前增加生词本。

## 背景

学生只能从 Lexarbor 的词书里学新词。课外阅读、考试或老师临时补充的词，如果不在任何词书里，就没法进入背单词。需要让学生和老师给学生建一份自己的生词清单，并且单词本身的信息（拼写、音标、词性和释义、发音）仍由 Lexarbor 统一管理，而不是在 Student 里另存一套词库。

难点在边界：ADR-0019 规定 Lexarbor 是通用开源产品、没有学生身份、不承载学习者数据，而 Lexarbor 现有写接口只对管理员开放。

## 决策

### 业务规则

- 每个 Student 有且只有一本 Vocabulary Notebook。学生给自己加词；管辖该学生的英语教师也能给该学生加词。
- 加词只有一个入口：按拼写搜索 Lexarbor 全库，选中已有释义就直接引用；全库都没有时，由加词的人填写词性和中文释义提交 Meaning Submission。第一版不做做题时收藏、答错自动加入。
- Amended 2026-11-11: students and teachers have a second entry, [photo import](#photo-import). It only prepares candidates; every confirmed candidate is added through the same reference-or-submission rule above, so merging, removal rights, review and learning order are unchanged.
- 投稿必须经 Lexarbor 管理员在 Lexarbor 管理端审核，审核时可用 AI 辅助；学生和教师的投稿同样要审。~~审核通过前，生词本所属学生已经可以学这条释义~~（Superseded 2026-11-11: a pending meaning is not learned until approved, see [Learning waits for approval](#learning-waits-for-approval)）；其他人搜索不到待审投稿。
- 管理员审核时可以修改释义，并为全新单词补音标、上传发音。拼写已存在的词直接复用已有音标和发音；全新单词在审核前没有音标和发音按钮。
- 审核通过且释义文字未改：条目改为引用正式释义，学习无缝延续。释义文字被改：按 ADR-0019「释义文字变化视为新词义」，条目改指新词义，原卡保留为历史、不再出题。
- Approved with changed text (Lexarbor's `definitionKept = false`): besides the rule above, the ready item is marked 审核时已修改. It keeps the word, part of speech and meaning that the student or teacher entered, and Lexarbor's review note (which may be empty). The mark follows Lexarbor's flag, not a comparison of the text: Lexarbor clears the flag for every revision, even one that only changed the part of speech or phonetics. The label is neutral because Study is not told whether AI or an administrator reviewed it. When the corrected text lands on a key the student already has, the merged item takes the incoming mark, because it is the latest review result for that key; additions without a mark, such as adding the same catalog meaning again, never clear a mark. The mark stays until the item is removed. Items revised before this amendment are not marked, because what was entered was not stored.
- Rejected: the item stays in the notebook as rejected, with Lexarbor's reason (the administrator may leave it empty; the student and teacher then see a generic "not approved" line). It keeps its submission ID, snapshot, who added it and when, and is never learned again; a card already learned stays as history and gets no new questions. Adding the same meaning from the catalog, or submitting the same text again (Lexarbor answers with a new pending submission), turns the item back into a ready or pending one and clears the reason. Ranking for one key: ready > pending > rejected.
- Edit and resubmit: the student, or an English teacher who manages the student, can change a rejected item's word, part of speech and meaning and submit it to Lexarbor again, whoever added it. Unchanged text may be resubmitted too. The item keeps who added it and when; it becomes pending with the new submission (or ready if Lexarbor approves it at once), and the reason is cleared. When the edited text has a different key, the rejected item is replaced by the item for the new key, merged by the ranking above. Only rejected items can be edited this way; pending and ready items cannot, and there is no human appeal flow. Another student's item that shared the rejected submission is not affected.
- 删除权限：学生只能移除自己加入的条目；教师可以移除该学生的任何条目。条目已存在时教师再次加入，加入方改为教师，学生之后不能移除；学生再次加入教师加的条目不改变什么。移除只影响生词本，记忆卡、复习和 Lexarbor 内容都不变。
- 学习方式：今日学习组的新词名额先给生词本中尚无记忆卡的词义（按加入先后、按单词计数），不足 N 再从 Plan Scope 取新词，再不足用已学词补位；Extra Learning Batch 取新词时用同一顺序。生词本不是 Plan Scope 的一段，不计入计划总词数与 Learning Progress；掌握后照常计入 Vocabulary Size。没有 Active 计划时不能学生词本里的新词（沿用 ADR-0026），只能自由复习到期卡。
- 已经学过的词义加入生词本只出现在清单里，不会重新当新词学。

### 数据主责

| 数据 | 主责 | 说明 |
|---|---|---|
| Vocabulary Notebook、Notebook Item | Student（Vocabulary Learning） | 条目按 `(studentId, wordKey, meaningKey)` 唯一，与 Memory Card 同键；记录加入方（Student 或 Teacher 及 teacherId）、加入时间、显示快照，以及引用：已审核为 Lexarbor `bookId/wordId/meaningId`，待审为投稿 ID. A rejected item keeps the submission ID and stores a copy of Lexarbor's reason. A revised ready item stores the entered text and a copy of the review note |
| Meaning Submission | Lexarbor | 拼写、词性、释义、可选例句、来源接入方、状态、审核结果的 wordId/meaningId；不含学生或教师身份 |
| Supplementary Book 及其释义、音标、发音 | Lexarbor | 全库只有一本，只收审核通过的投稿释义 |

Lexarbor 只知道「某个接入方提交了一条投稿」，不知道是哪个学生或教师；「谁的生词本里有什么」只在 Student。删除学生时一并删除其生词本，Lexarbor 投稿不受影响。

### Lexarbor 侧（作为通用功能，在 Lexarbor 仓库另行设计）

- **Supplementary Book**：一本由部署配置指定的普通启用词书。审核通过的释义写入这本书；拼写已存在时复用 `vocabulary` 行，只新增释义。相同拼写、词性、释义的投稿与已有释义按 Lexarbor 现有逻辑键幂等。以后导入的新词书不需要反查补充词书：同拼写复用同一单词行，同文字释义在 Student 侧是同一张卡。
- **投稿与审核**：待审投稿单独存放，不进入任何词书；相同拼写、词性、释义的待审投稿合并为一条。管理端提供审核队列，管理员可修改释义、补音标、上传发音后通过，或直接驳回。
- **AI 辅助审核**：Lexarbor 可选配置 OpenAI 兼容端点（默认关闭），为审核队列给出判断、更正释义和音标建议，结论由管理员做出；AI 不可用不影响人工审核。做法参照 Mistake 服务接入 OpenAI 兼容视觉模型。
- **出题**：待审投稿可以出题；补充词书和待审投稿的选择题干扰项不足时，Lexarbor 从其他启用词书补足，保证新词首题仍为英译中。

### Student 与 Lexarbor 的集成

- 搜索与引用已有释义继续用公共只读接口（内网匿名，ADR-0019 第 3 条）。
- 新增三类服务接口：提交投稿、批量查询投稿状态、为待审投稿出题。认证沿用 ADR-0014 的本地服务身份模式：Student 用部署私钥逐请求签发短期 JWT，Lexarbor 只信任部署配置的公钥 ring，按接口授予能力 scope。不引入 SignaCore 运行时依赖，ADR-0019 第 6 条保持不变。具体 wire 合同由 Lexarbor 侧定义。
- Student 主动拉取投稿状态（读生词本、安排当天任务时批量查询），Lexarbor 不回调 Student。
- Student 识别补充词书并在计划设置的书单中排除它，补充词书不能作为 Plan Scope。
- Lexarbor 不可用时：搜索、提交投稿、开始当日学习与发题返回 503 且不改变状态，读取生词本仍可用（显示快照）；其余沿用 ADR-0019 第 4 条。

### Lexarbor business API keys

Lexarbor [#403](https://github.com/philfanzhou/Lexarbor/pull/403) introduces scoped API keys for existing catalog and integration routes. For versions with that change, Student sends `X-Api-Key`. Catalog browsing, question generation and pronunciation use the `catalog` scope. Notebook search, submission and status lookup use the `meaning-submissions` scope. Credentials stay with Student, and Lexarbor receives no student identity. The caller ID of a migrated submission key is the exact former JWT subject. The existing submission IDs and learning history are preserved.

This supersedes anonymous catalog access in ADR-0019 and the original submission signing decision above for upgraded Lexarbor. During the transition, deployments on an older Lexarbor can retain their original credentials by leaving the respective API key unset. Student chooses credentials from configuration before sending a request. A rejected credential never triggers another authentication attempt. See [Student deployment](https://github.com/philfanzhou/Studia/blob/main/docs/development/Deployment.md#lexarbor-business-api-keys) for setup and rollback.

### Photo import

> Superseded in part 2026-12-06: Lexarbor now recognizes the photo and looks up candidates in its own catalog. The StructaDoc call in **Input**, **Recognition**, **Extract printed entries** and **Integration identity**, and Student's lookup in **Look up existing meanings**, no longer apply. The current contract is Lexarbor's [photo import tasks](https://github.com/philfanzhou/Lexarbor/blob/main/docs/api/LearnerProgress.md#photo-import-tasks). The remaining rules of this section still apply.

- **Who and where.** The student, from their own notebook in the User Portal; or an English teacher who manages the student, from the student's notebook tab in the Teacher Portal. Additions are made as that actor, so a student's photo additions are theirs to remove, and a teacher's are not removable by the student.
- **Input.** One JPEG or PNG containing English words or phrases. Parts of speech and Chinese definitions are optional. A photo may contain a mix of entries with and without definitions, in lists, columns or tables. The portal holds the photo temporarily in memory for recognition and forwards it to Student and StructaDoc. Original photos are never archived.
- **Recognition.** Student calls StructaDoc `POST /api/v1/image/recognize` (StructaDoc ADR-0015) and gets the recognized lines and table rows with their positions.
- **Extract printed entries.** Student reads the English headwords, parts of speech and Chinese definitions from OCR lines and table cells. One printed entry keeps its complete definition, including parallel translations and punctuation. A separate printed row can still carry a separate definition of the same spelling. The preview uses the spelling returned by OCR for unlisted words.
- **Look up existing meanings.** Student sends distinct spellings to Lexarbor's exact batch lookup. A single distinct catalog meaning is preselected. If there are multiple meanings, the user chooses one or enters a definition. An unlisted word starts with its printed definition when available and requires a definition before submission. Learning starts after Lexarbor approves the submission.
- **Preview, then confirm.** Confirmation adds the selected candidates with complete meanings through the ordinary add route. Incomplete candidates stay in the preview for the user to pick or enter a meaning. Each addition can succeed or fail independently. Users can edit the spelling, part of speech and definition for submissions.
- **Page recovery.** Once the portal accepts a photo or confirmed batch, it continues independently of the browser request. Returning to the notebook under the same account recovers recognition and confirmation results from the portal's temporary memory. See [Recoverable photo imports](../../src/user_portal/docs/modules/Vocabulary/Notebook.md#recoverable-photo-imports).
- **No extra limits.** There is no cap on how many candidates one photo gives. Notebook words are learned before the Plan Scope in the order they were added, as for any other addition, much like a scope that lists several books or units.
- **Failures.** Disabled, unavailable or timed-out dependencies produce a failed import status. Student and the synchronous preview route report HTTP 503. A photo with no recognized vocabulary entries gives an empty preview.
- **Integration identity.** Student calls StructaDoc with a scoped `image:recognize` key and calls Lexarbor exact lookup with its `catalog` key. The notebook submission key applies when confirming a new definition. See the [deployment instructions](https://github.com/philfanzhou/Studia/blob/main/docs/development/Deployment.md#photo-import).

### Learning waits for approval

- A pending item is not a new-word source and gets no questions. It starts as a new word only once Lexarbor approves it and the item becomes ready; an approval with changed text gives the corrected meaning, as before. A submission that Lexarbor approves at once (an equivalent kept definition) is ready immediately.
- This applies to manual adding, photo import and resubmission alike. Lexarbor's review, with its optional automatic AI review, is the only validity check before a new word is learned; Student adds no second check of its own.
- A card that was already learned from a pending item before this amendment stops being scheduled until its submission is approved, then continues; if it is rejected, the existing rejection rule applies.
- The pending item stays visible in the notebook as 待审核, so the student and teacher know why it is not being learned yet.

### Portal 边界

- User Portal 从 JWT 解析 Account 并校验 studentId 后转发，学生只能操作自己的生词本。
- Teacher Portal 校验教师身份、英语学科与管辖学生后转发（ADR-0019 第 5 条），教师可查看、加词、移除。
- Both portals forward the resubmission of a rejected item with the same checks (the student's own notebook, or a managed English student).
- Both portals forward photo recognition and the confirmed candidates with the same checks as other notebook writes (the student's own notebook, or a managed English student); the photo is not kept.

## 方案取舍

- **每个学生一本 Lexarbor 词书**：公共书目接口会暴露所有学生的生词本，词书数量随学生增长，单本词义太少无法出选择题，且把学习者数据放进 Lexarbor，违背 ADR-0019。拒绝。
- **按年级等维度拆多本补充词书**：同一释义会在多本书里重复，管理员要逐本修订；记忆卡不带书，拆书对学习没有好处。拒绝。
- **待审内容也放进补充词书（或另建一本待审词书）**：前者让未审内容可被所有人搜到；后者审核时释义要跨书移动，ID 变化迫使 Student 重新定位。选择投稿单独存放、审核通过才写入唯一的补充词书。
- **生词本完全存在 Student，不进 Lexarbor**：Student 会另有一套词库，音标、发音和出题都要重做，内容也无法被其他学生复用。拒绝。
- **在 Ruoyu.Admin 审核**：补音标、上传发音、修订释义都在 Lexarbor 管理端，两处切换操作。拒绝。
- **生词本作为 Plan Scope 的一段**：没放进范围的生词永远学不到，教师加的词无法保证被学。拒绝，改为自动优先。
- **服务接口匿名开放**：写入口匿名会让内网任何调用方都能投稿。拒绝；只读接口保持匿名。

## 后果

- Lexarbor 需要新增投稿、审核队列、AI 辅助审核、服务身份认证和跨书补足干扰项，作为通用能力在 Lexarbor 仓库设计并发布；Ruoyu.Study 的实施依赖该版本。
- Student 新增生词本数据、投稿状态拉取和每日选词的新词来源顺序；部署需要为 Student 生成签名私钥，并把公钥配置到 Lexarbor。
- 生词本里的词会挤占词书新词：教师一次加很多词时，词书进度会暂停到生词学完。
- ~~审核前学生可能先学到不准确的释义~~（Superseded 2026-11-11: pending meanings are not learned before approval）；管理员改了释义文字时，学生要重新学一张新卡。
- Because learning waits for approval, a new word reaches the student only as fast as Lexarbor reviews it. Without automatic review that means waiting for an administrator; deployments should enable Lexarbor's automatic AI review. Words that already exist in Lexarbor are unaffected. Lexarbor's question route for pending submissions is no longer used by Student.
- A rejected word stays visible with the reason, so the student and teacher know why it is not being learned. It stays until someone removes it or adds an accepted meaning for the same key. Items removed by rejections before this amendment cannot be recovered.
- An older Student version must not run against a database that holds rejected items: it would read them as ready items without a location. The schema downgrade refuses while they exist (see [Student migrations](https://github.com/philfanzhou/Studia/blob/main/docs/database/migrations.md)).
- A revised word shows what the student or teacher entered and why it was changed, instead of changing silently. An older Student version ignores the original-text columns and shows the item as an ordinary ready word; the schema downgrade refuses while marks exist, and deleting a mark loses only that display history.
- ~~Photo import uses StructaDoc for OCR and Lexarbor for exact spelling lookup. StructaDoc forwards the photo to MinerU Cloud. Student sends the extracted spellings to Lexarbor during preview and logs entry counts.~~ (Superseded 2026-12-06: Lexarbor sends the photo to its configured vision model and looks up the entries in its own catalog.)
- The preview lets users select an existing catalog meaning or submit a printed definition for review.

## 实施

- Lexarbor（[ADR-009](https://github.com/philfanzhou/Lexarbor/blob/main/docs/adr/ADR-009-meaning-submissions.md)、[API](https://github.com/philfanzhou/Lexarbor/blob/main/docs/api/MeaningSubmissions.md)）：投稿表、`/integration/vocabulary/search` 与 `/integration/meaning-submissions*`、管理端「投稿审核」、可选 AI 建议、补充词书跨书补足干扰项；投稿响应带与公共词条一致的 `wordKey`/`meaningKey`。
- Student：表 `vocab_notebook_item`、生词本服务与接口、集成客户端与服务令牌（`Lexarbor:Integration:*`，默认关闭）、`Lexarbor:SupplementaryBookId` 过滤计划书单；待审词义以 `bookId = "lexarbor-submission"` 出题。契约见 [Student Notebook](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/Notebook.md)。
- Portal：User Portal 与 Teacher Portal 的生词本 BFF；两端共用前端组件 `VocabularyNotebook`。
- ~~Photo import: Student's preview route with StructaDoc OCR and Lexarbor exact lookup (`VocabularyPhotoImport:Enabled` defaults to off), both portals' photo routes, and the preview in `VocabularyNotebook`; confirmation reuses the add route. Contract in [Student Notebook](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/Notebook.md#photo-import); enabling in [Student deployment](https://github.com/philfanzhou/Studia/blob/main/docs/development/Deployment.md#photo-import).~~ (Superseded 2026-12-06: recognition and lookup run in Lexarbor, see [photo import tasks](https://github.com/philfanzhou/Lexarbor/blob/main/docs/api/LearnerProgress.md#photo-import-tasks).)
- 测试环境启用需要先建补充词书、生成密钥对并配置两侧，见 [Student 部署](https://github.com/philfanzhou/Studia/blob/main/docs/development/Deployment.md#学生生词本lexarbor-集成)。

## 验证要求

至少覆盖：

- 加词：引用已有释义、提交新投稿、待审投稿合并、重复加入不产生重复条目、教师再次加入改变加入方。
- 权限：学生不能移除教师加入的条目；教师只能操作管辖的英语学生。
- 选词：今日学习组和继续学习批次中生词先于 Plan Scope；已有卡的词义不当新词；生词不计入 Learning Progress。
- 审核结果：通过未改、通过改字（新卡、旧卡停止出题）。
- Revised marking: an approval with `definitionKept = false` marks the ready item with the entered text and the trimmed note (or none), also when only the part of speech changed; a kept approval has no mark; a corrected key landing on an existing item takes the incoming mark, a later unmarked merge keeps it, and a later revision of the same key replaces it; the old card stays as history and the corrected meaning is a new word. The schema upgrade, stamped repair, the new checks and the refused downgrade run on PostgreSQL.
- Rejection: the item stays rejected with the trimmed reason (or none), its submission ID, snapshot and adder; it is not a new word and its card and attempts are unchanged; a shared submission rejects every student's item; the removal rule is unchanged; a catalog add or a new submission for the same key replaces the rejected state. The schema upgrade, stamped repair and refused downgrade run on PostgreSQL.
- Edit and resubmit: unchanged text creates a new submission and the item becomes pending (or ready when approved at once) and is learned again; changed text merges into an existing key by the ranking; who added the item and when are kept; only a rejected item of that student can be resubmitted; another student's shared rejection is unchanged; a request that loses a race answers 409 without changing the winner's state.
- Lexarbor 不可用时 503 且无状态变化。
- Photo import, for a student and for a teacher: verify plain rows and tables, batched exact lookup, preselection for one catalog meaning, explicit choice for multiple meanings and preservation of the full printed definition for an unlisted word. Confirmation adds only selected candidates as the verified actor, with a result for each row. Test that recognition and confirmation continue after the calling client disconnects, that a subsequent client can read the result, and that unauthorized requests cannot read or mutate it. Dependency failures must be visible and the original photo is never archived.
- Learning waits for approval: a pending item is neither a new word nor scheduled, by any adding route; it becomes a new word when approved (or at once when approved immediately); a card learned from a pending item before the change pauses and resumes on approval; a rejected item follows the rejection rule.

## Word-family notebook entries

[ADR-0032](./0032-vocabulary-notebook-word-family.md) adds family expansion and defines the order for planning a new daily roster or extra batch. Manual notebook additions take priority, followed by capped family-only additions and the Plan Scope. An existing notebook entry can acquire a family source while keeping its manual priority.
