# Notebook — 学生生词本

> 决策与业务规则见 [ADR-0027](../../../../../../docs/adr/0027-vocabulary-notebook-and-lexarbor-submissions.md)；术语见
> [Vocabulary Learning CONTEXT](../../../../../../docs/contexts/vocabulary-learning/CONTEXT.md)（Vocabulary Notebook、Notebook Item、
> Meaning Submission、Supplementary Book）。本文只记录 Student 的接口、数据与集成契约。

## HTTP 接口

受信任内部调用（ADR-0002/ADR-0019）：studentId 与 actor 由 Portal 在请求边界校验后注入。

| 方法与路由 | 说明 |
|---|---|
| `GET /api/vocabulary/notebook/search?keyword=` | 转发 Lexarbor `GET /integration/vocabulary/search`；`keyword` 1–100 字符。返回 `items`：`wordId, word, wordKey, phoneticUk, phoneticUs, bookId, bookName, meaningId, partOfSpeech, meaning, meaningKey` |
| `GET /api/vocabulary/students/{studentId}/notebook` | 先尽力同步审核结果，再返回全部条目（最近加入在前）：`id, wordKey, meaningKey, word, partOfSpeech, meaning, status, reviewComment, original, addedBy(student/teacher), addedByTeacherId, addedAt, learned`. `status` is `ready`, `pending` or `rejected`. `reviewComment` is Lexarbor's reason on a rejected item, or its note on a revised item, and `null` otherwise, or when none was given. `original` is `{word, partOfSpeech, meaning}` as entered on a ready item that review approved with changed text (see [Revised items](#revised-items)), and `null` on every other item |
| `POST /api/vocabulary/students/{studentId}/notebook/items` | `{actor, word, meaningId}` 引用已有释义（`word` 为搜索用拼写，服务端用它重新搜索并核对 `meaningId`）；`{actor, word, partOfSpeech?, meaning}` 提交投稿。返回条目 |
| `POST /api/vocabulary/students/{studentId}/notebook/items/{itemId}/remove` | `{actor}`；学生不能移除教师加入的条目 |
| `POST /api/vocabulary/students/{studentId}/notebook/items/{itemId}/resubmit` | `{actor, word, partOfSpeech?, meaning}`: edits a rejected item and submits it to Lexarbor again (see [Resubmitting a rejected item](#resubmitting-a-rejected-item)). Returns the stored item |
| `POST /api/vocabulary/students/{studentId}/notebook/photo` | Photo import preview: multipart with exactly one `file` part (JPEG or PNG, at most 20 MB). Adds nothing and keeps nothing; returns `candidates` (see [Photo import](#photo-import)) |

`actor` 为 `{"type":"student"}` 或 `{"type":"teacher","teacherId":"…"}`。错误：400 `VOCAB_NOTEBOOK_INVALID`（空或超长：单词 100、释义 500、词性 32）/ `VOCAB_NOTEBOOK_ACTOR_INVALID`；403 `VOCAB_NOTEBOOK_REMOVE_FORBIDDEN`；404 `VOCAB_STUDENT_NOT_FOUND` / `VOCAB_NOTEBOOK_ITEM_NOT_FOUND` / `VOCAB_NOTEBOOK_MEANING_NOT_FOUND`（引用的释义已不在启用词书中）；409 `VOCAB_NOTEBOOK_ITEM_NOT_REJECTED` (resubmit only: the item is not rejected, or stopped being rejected while the request ran)；503 `VOCAB_CATALOG_UNAVAILABLE`（Lexarbor 不可用或未启用集成，状态不变）。The photo route also answers 400 `VOCAB_PHOTO_INVALID` (no single `file` part, not a JPEG or PNG by signature, empty, over 20 MB, or refused by StructaDoc) and 503 `VOCAB_PHOTO_IMPORT_UNAVAILABLE` (photo import off, or StructaDoc or the model unavailable, timed out or answering outside its contract).

## 条目与合并

条目按 `(student_id, word_key, meaning_key)` 唯一，与记忆卡同键：引用已有释义时键取 Lexarbor 的 `wordKey`/`meaningKey`，投稿取投稿返回的同名键。同键再次加入不新增条目：教师加入覆盖学生加入（之后学生不能移除）；保留最早加入时间。Status ranks ready > pending > rejected: an incoming item of a higher rank replaces the existing status, location or submission ID and snapshot, and clears the review comment. So adding the catalog meaning, or submitting the same text again (Lexarbor answers with a new pending submission), replaces a rejected item. A lower or equal rank keeps the existing location. An incoming item carrying a revised mark (`original` and the note) replaces the existing mark and note at any rank; an incoming item without a mark never clears one. 移除只删条目，不动记忆卡、复习和 Lexarbor 内容；the removal rule is the same for rejected items.

## Resubmitting a rejected item

- Validation is the same as for a new submission (word 1–100, meaning 1–500, part of speech up to 32 characters after trimming). The item is looked up by `(studentId, itemId)`. A missing item, or another student's item, answers 404 `VOCAB_NOTEBOOK_ITEM_NOT_FOUND`. An item that is not rejected answers 409 `VOCAB_NOTEBOOK_ITEM_NOT_REJECTED`, and Lexarbor is not called.
- Either actor may resubmit any rejected item, whoever added it. The actor only has to be valid. The item keeps `addedBy`, `addedByTeacherId` and `addedAt`.
- The text, changed or not, goes to Lexarbor `POST /integration/meaning-submissions`. Lexarbor answers a new pending submission for a definition it rejected before, or an equivalent pending or kept-approved submission. The item becomes pending with that submission ID, or ready at the approved location when Lexarbor approves at once. The review comment is cleared.
- Same key: the row is updated in place and keeps its ID. Changed key: the rejected row is removed and the item for the new key is merged by the rules above (ready > pending > rejected, teacher precedence, earliest `addedAt`). Both happen in one save.
- Failures leave the state unchanged:
  - Lexarbor unavailable, or an unexpected rejected answer: 503 `VOCAB_CATALOG_UNAVAILABLE`.
  - Lost race: 409 `VOCAB_NOTEBOOK_ITEM_NOT_REJECTED`, and the winner's committed state stays as it is.
- How the race is detected:
  - Lexarbor is called first, outside any transaction.
  - The item is then read again and written in one REPEATABLE READ transaction.
  - The request loses if the item is gone, is no longer rejected, or now has another submission ID.
  - It also loses if its update or delete hits a row changed concurrently (serialization failure), or if its insert hits a key added concurrently (unique violation).
  - An extra pending Lexarbor submission made by a losing request is acceptable, because Lexarbor holds no student identity.
- Only that student's row changes. Another student's item that shared the rejected submission keeps its submission ID, status and reason, because sync only looks up pending items.

## 审核结果同步

读取生词本和安排当日新词时，Student 对待审条目批量调用 Lexarbor `POST /integration/meaning-submissions/lookup`（每批 100 个）：

| 投稿结果 | 条目 |
|---|---|
| 仍待审 / 查不到 | 不变 |
| 通过且未改字（`definitionKept`） | 改为 Ready，指向补充词书里的释义，键不变；从此作为新词学习，已有的卡恢复安排复习 |
| 通过但改了单词或释义 | 改指新键并合并到同键条目；旧卡保留为历史，不再出题. With `definitionKept = false` the ready item is also marked revised (see below) |
| Rejected | The item becomes `rejected` and keeps its submission ID, snapshot, adder and `addedAt`; `updatedAt` changes. `reviewComment` (Lexarbor's optional reason) is stored trimmed: empty becomes null, and anything longer than 500 characters is cut to 500. A Lexarbor version without the field gives null. A rejected item is not looked up again, and its memory card and attempts stay as history |

查询失败只记录告警并沿用现有快照，不影响读取和背单词。When several students' items share one submission, each item is synchronized on its own student's reads, so all of them become rejected.

## Revised items

- A submission approved with `definitionKept = false` gives a ready item that stores the pending item's snapshot (word, part of speech and meaning as entered) as `original`, and Lexarbor's `reviewComment` as the note. The note is trimmed like a rejection reason: empty becomes null, and anything longer than 500 characters is cut to 500. A Lexarbor version without the field gives null.
- Lexarbor sets `definitionKept = false` for every revision, even one that only changed the part of speech or phonetics, so the mark follows the flag rather than comparing the text. When the key does not change, the item keeps its ID.
- An approval with `definitionKept = true` has no mark and no note, even if Lexarbor sends a note.
- Merging: when the corrected key lands on an item the student already has, that item takes the incoming mark and note (the latest review result for that key wins). Adding the same catalog meaning again, a new submission for the key, or a resubmission carries no mark and leaves an existing mark unchanged. The mark stays until the item is removed; the removal rule is unchanged.
- Learning is unchanged: the card for the entered text stays as history, and the corrected meaning is a new word.
- Only marks from sync are recorded. An immediate approval from `POST /integration/meaning-submissions` is an equivalent kept definition, so it has no mark. Items revised before this change have no mark, because what was entered was not stored.

## 新词来源与出题

[DailyLearning](./DailyLearning.md) 的今日学习组与继续学习批次先取生词本中尚无记忆卡的词义（按加入先后），再取 Plan Scope；计划总词数与学习进度只按 Plan Scope 计算。

Learning waits for approval ([ADR-0027](../../../../../../docs/adr/0027-vocabulary-notebook-and-lexarbor-submissions.md#learning-waits-for-approval)), for every way of adding:

- Only ready items are new-word sources. A pending item becomes a new word once sync makes it ready, at the approved catalog meaning (the corrected meaning when review changed the text). A submission Lexarbor approves at once is ready immediately. Rejected items are never learned.
- Student no longer calls Lexarbor `POST /integration/meaning-submissions/{id}/learning-question`; a pending word gets no questions and no pronunciation.
- Cards learned from a pending item before this rule saved questions with `bookId = "lexarbor-submission"` and `wordId = meaningId = 投稿 ID`. While the item at the card's key is pending, the card is paused: the daily review and fill groups leave it out and free review skips it (the pending keys are read after a best-effort sync). It is not changed, so its due date and history stay as they were.
- When such a card is up for a question, its target is resolved before generation: a ready item at the card's key gives the approved location, so the card continues and later questions are saved at that location; a pending or rejected item gives no question (a rejected item follows the rejection rule above). With no item at the key (the item was removed, or an approval with changed text moved it to a new key), Student looks the submission up through `POST /integration/meaning-submissions/lookup`: an approval whose result keeps the card's key continues at the approved location, anything else gives no question, and Lexarbor unavailable is 503 as for any question.
- A question already issued from a submission stays answerable.

## Photo import

Decision: [ADR-0027 Photo import](../../../../../../docs/adr/0027-vocabulary-notebook-and-lexarbor-submissions.md#photo-import). The preview is one request. Confirmation uses the ordinary add route once per selected candidate with a complete meaning, applying the actor and merge rules above. Each add can succeed or fail independently.

1. **Input.** The photo is read into memory, checked (JPEG `FF D8 FF` or the PNG signature, 1 byte to 20 MB) and the student must exist; then it is passed on and dropped. Nothing about it is stored.
2. **Recognition.** StructaDoc `POST /api/v1/image/recognize` (StructaDoc ADR-0015, first in v0.1.14-rc.1): multipart with one `file` part, `Authorization: ApiKey <key>` for a client holding only `image:recognize`. Student reads `blocks[]` (`type`, `content`, `contentFormat` `plain`/`html`/`latex`, `lines[] {text, bbox}`); the frame fields are not used. 400/413/415 are `VOCAB_PHOTO_INVALID`; any other status, a transport failure, the budget (default 150 s) or a body outside that shape is `VOCAB_PHOTO_IMPORT_UNAVAILABLE`. A page without text is an empty preview, and the model is not called.
3. **Model check, structuring.** The model (`VocabularyPhotoImportAi`) receives recognized lines with normalized positions and tables as HTML. It answers `{"entries":[{recognized, word, partOfSpeech, meaning}]}` with one entry per printed definition or one entry with `meaning: null` for a spelling-only word or phrase. `recognized` contains the printed spelling and `word` allows evident spelling corrections. The model skips headings, examples and other text outside vocabulary entries.
4. **Grounding.** The printed spelling must occur in the recognized text and be within a small edit distance of the proposed word (at most 2, or a quarter of its length when longer). A supplied definition must have at least 60% of its letters, digits and CJK characters present in the recognized text. If the definition fails that check or exceeds the add limit, the spelling remains available for lookup. Entries with the same word key and definition are kept once. A spelling-only entry is kept only when that word has no grounded definition. Field lengths follow the add limits.
5. **Matching.** Each distinct word is searched in Lexarbor (`/integration/vocabulary/search`, four at a time). Only exact word keys qualify. Entries with both a printed definition and catalog options go to the model in one call (`{"matches":[{index, meaningId}]}`). Each answer must refer to one of the supplied options for that entry.
6. **Answer.** `candidates[]` in printed order, each `{word, recognized, partOfSpeech, meaning, state, meaningId, meanings[]}`:
   - `matched`: `meaningId` is the preselected catalog meaning. It either matches a printed definition or is the only distinct `meaningKey` available for a spelling-only word. `word` is Lexarbor's spelling.
   - `choose`: the user must pick a catalog meaning or supply a definition. `meaningId` is null.
   - `new`: the word is absent from Lexarbor. `meanings` is empty and the user supplies or confirms a definition for review.
   - `meaning` is the printed definition or an empty string for spelling-only entries. The selected catalog definition is available in `meanings[]`.
   - `recognized` is the printed spelling when the model corrected it, otherwise null. `meanings[]` are `{meaningId, word, wordKey, partOfSpeech, meaning, meaningKey, bookName}`.
7. **Failures.** StructaDoc or the model failing is 503 `VOCAB_PHOTO_IMPORT_UNAVAILABLE`; Lexarbor failing is 503 `VOCAB_CATALOG_UNAVAILABLE`. There is no partial preview and no fallback that skips the model.
8. **Diagnostics.** Debug logs on `Ruoyu.Study.Student.Service.VocabularyPhotoAiChecker` include the rendered OCR text sent to the structuring model and the extracted message content from structuring and matching, including unreadable messages when content can be extracted. Each preview is capped at 4,000 UTF-16 code units and includes the original length. Debug also records how many entries the model returned and how many were skipped for missing recognized text or spelling. The existing Information counts stay in place. Full provider HTTP responses are excluded. See [Deployment](../../development/Deployment.md#photo-import) for the category override.

Settings (startup snapshot, off by default; when on, a missing or invalid value fails startup naming the key), see [Deployment](../../development/Deployment.md#photo-import):

| Key | Meaning |
|---|---|
| `VocabularyPhotoImport:Enabled` | `true` turns photo import on; anything but `true`/`false` fails startup |
| `VocabularyPhotoImport:BaseUrl` | StructaDoc's root (absolute HTTP(S), no credentials, query or fragment) |
| `VocabularyPhotoImport:ApiKey` | The scoped StructaDoc key (`image:recognize` only) |
| `VocabularyPhotoImport:RecognitionBudgetSeconds` | Whole StructaDoc exchange, default 150 (1–3600), above StructaDoc's own 120 s cloud deadline |
| `VocabularyPhotoImport:MaxResponseBytes` | StructaDoc answer limit, default 4 MiB |
| `VocabularyPhotoImportAi:ApiKey` / `BaseUrl` / `Model` | OpenAI-compatible model for the check, required when enabled; `TimeoutSeconds` default 60, one attempt |

## Lexarbor integration identity

Notebook search, submission and status lookup use a `meaning-submissions` API key. The catalog key is separate. See [Student deployment](../../development/Deployment.md#lexarbor-business-api-keys) for credentials, migration and legacy support.

Set `Lexarbor:SupplementaryBookId` to exclude the submission supplement from the plan book list and reject it as a plan scope.

## 数据

表 [`vocab_notebook_item`](../../database/tables/vocab_notebook_item.md)（迁移 `20261101000000_AddVocabularyNotebook`，`DatabaseInitializer` 双轨幂等建表）。`20261103000000_AddVocabularyNotebookRejection` adds `review_comment` and the rejected status, and `20261103010000_AddVocabularyNotebookRevision` adds the original-text columns of revised items; startup convergence runs the same idempotent SQL. See [migrations](../../database/migrations.md) for rollback.

## 验证

- `VocabularyNotebookServiceTests`：引用、合并与教师接管、删除权限、审核结果三种同步、查询失败、校验，以及生词先于 Plan Scope 出新词。
  Learning waits for approval: pending items added by the student or a teacher are not new words for the learning group or the Extra Learning Batch and become the first new word after approval; a submission approved at once is a new word immediately; a card learned from a pending item is left out of the daily review groups and free review until approval, then continues at the approved meaning; a removed item's card continues only after an approval that kept its key; no request reaches Lexarbor with the submission book ID.
  Rejection: the kept item and its reason (trimmed, empty, cut to 500), no further lookups, a submission shared by two students, removal rights, the merge rank, and that a rejected item is never a new word while its card and attempts stay.
  Revised items: an approval with changed text marks the item with the entered text and the trimmed note (or none), a part-of-speech-only revision is marked too, and a kept approval is not; a corrected key landing on a ready, pending or rejected item takes the mark, unmarked merges keep it, and a later revision replaces it; the old card and attempts stay and the corrected meaning is a new word.
  Resubmission: unchanged text gives a new pending submission that is learned once approved; approved at once becomes ready; changed text moves to a new key or merges into an existing one by the rank; either actor, with the adder and `addedAt` kept; 404/409/400 without calling Lexarbor; 503 with no change; another student's shared rejection unchanged; an item made ready while Lexarbor answered stays ready.
- `VocabularyPhotoImportServiceTests`: matched, choose and new candidates with Lexarbor's meanings preferred (prefix matches excluded, an unknown ID needs a choice), split definitions, marked corrections, entries the model added dropped (absent word, large respelling, unprinted definition, repeats), tables, an empty page without a model call, bad input and an unknown student refused before recognition, and 503 for each unavailable port; nothing is written.
- `VocabularyPhotoImportAdapterTests`: the settings snapshot (off by default, every key checked when on), the StructaDoc request (one `file` part, `ApiKey` header, route) and answer, its failure mapping and malformed answers, no request when off; the model request (positioned lines, table HTML, no image), tolerant JSON reading, index matching, and an unreadable or failed answer as 503.
- `VocabularyPhotoImportHttpEndpointTests`: the preview route's answer shape, 400 before recognition, 404 for an unknown student and 503 with its code.
- `VocabularyNotebookHttpEndpointTests`: the GET contract through the real Lexarbor integration client, with and without `reviewComment`, and `original` with the note on revised approvals (`null` otherwise). The resubmit route: actor and text validation, 404 and 409 without calling Lexarbor, the forwarded text and the returned item, and 503 with no change.
- `VocabularyNotebookResubmitPostgresTests`: in-place and changed-key resubmissions commit on PostgreSQL; a resubmission that loses the same row to a concurrent write, or the new key to a concurrent insert, answers 409 with the winner's row intact and no duplicate.
- `VocabularyNotebookPostgresTests`：真实 PostgreSQL 上的 CHECK、唯一键与学生级联删除；`MigrationDiscoveryPostgresTests` 覆盖迁移链，模型快照由 `TextbookListeningPostgresTests` 校验。`VocabularyNotebookRejectionMigrationPostgresTests` covers the upgrade through EF and through startup alone, a stamped table missing the column, repeated startup, unchanged pending and ready rows, and Down (refused with rejected rows, succeeds without). `VocabularyNotebookRevisionMigrationPostgresTests` covers the same for the revision migration: upgrade through EF and startup alone, a stamped table missing the columns or still holding the previous review-comment check, repeated startup, unchanged ready, pending and rejected rows with no backfill, the new checks, and Down (refused with revised rows, succeeds without). `VocabularyNotebookPostgresTests` also round-trips a revised item.
- PostgreSQL suites need `STUDENT_SCAN_TEST_CONNECTION` pointing at a dedicated test instance; a skip is not a pass.

## Word-family expansion

Student uses the catalog key on Lexarbor's `GET /api/vocabulary/{wordId}/relations` and `POST /api/vocabulary/relations/lookup`. Source words use the latest issued catalog question for each learned meaning. A word without a usable catalog location is skipped. Source search is case-insensitive; pages sort by last review descending, then word key. There is one batch catalog request per nonempty page, up to 100 distinct word IDs.

The routes below are under `/api/vocabulary/students/{studentId}/word-family`. The two GETs receive `actor=student|teacher` and `teacherId` for a teacher. Portals authenticate and set the actor. A student can expand Familiar or Mastered words. A teacher can expand any learned word of a student they manage.

| Method and path | Payload |
| --- | --- |
| `GET /sources?q=&page=1&size=20` | `{page,size,total,items}`. Each item has `wordKey,word,lastReviewedAt,addableCount`. |
| `GET /candidates?wordKey=...` | `{wordKey,word,derivedWords,wordForms}`. The key is a query value so it can contain characters such as a slash. |
| `POST /items` | `{actor,sourceWordKey,items:[{relationId,meaningId}]}` with 1–20 selections. Returns a status for each selection. |

A candidate gives the relation ID, type, direction, usage note, spelling, meanings in enabled books, a suggested meaning when available and a status (`learned`, `in-notebook`, `addable`, or `unavailable`). Meanings in both groups are selectable when they can be added or can attach a missing source to an existing entry. Suggestions prefer a Lexarbor meaning hint, then a sole meaning whose part of speech matches the relationship, when available. The matching-learned-meaning flag is false when the provider supplies no hint for the learned source meaning.

The add endpoint rechecks the source and Lexarbor relation before writing. It records `added` for a new item or `linked` for an existing one. Individual skips return `learned`, `in-notebook`, `invalid-relation` or `invalid-meaning`. One family-only item per target spelling is enforced even when requests choose different meanings concurrently. A failed catalog request returns 503 `VOCAB_CATALOG_UNAVAILABLE`. An ineligible source returns 403 `VOCAB_FAMILY_SOURCE_FORBIDDEN`. Invalid requests return 400 `VOCAB_FAMILY_INVALID`.

Notebook responses include nullable `familySource: {word,relationType,direction}`. The stored source ID and key remain inside Student. New daily rosters and extra batches apply the scheduling priority in [ADR-0032](../../../../../../docs/adr/0032-vocabulary-notebook-word-family.md).
