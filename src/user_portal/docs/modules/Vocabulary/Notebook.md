# 学生生词本

决策与业务规则见 [ADR-0027](../../../../../docs/adr/0027-vocabulary-notebook-and-lexarbor-submissions.md)；下游接口、条目合并与审核同步见 [Student Notebook](../../../../services/ruoyu.student/docs/modules/VocabularyLearning/Notebook.md)，本门户不维护第二套规则。

## BFF 契约

所有路径需要已认证账户，并在查询串携带该账户可访问的唯一 `studentId`；缺失返回 403，重复或非法返回 400，越权返回 403，均不调用 Student。

| 方法与路径 | 用途 |
|---|---|
| `GET /api/vocabulary/notebook?studentId=` | 生词本清单 |
| `GET /api/vocabulary/notebook/summary?studentId=` | Counts of distinct spellings, meanings, teacher additions, recent additions and rejected entries |
| `GET /api/vocabulary/notebook/query?studentId=` | English spelling or Chinese definition substring (`keyword`), intersecting `teacher`, `recent` and `rejected` flags, and one-based `page`. Requires a keyword or an active flag. Returns 20 meanings per page. |
| `POST /api/vocabulary/notebook/membership?studentId=` | Accepts up to 100 exact `{wordKey, meaningKey}` pairs in `keys`. Returns the already included, non-rejected pairs in `included`. |
| `GET /api/vocabulary/notebook/search?studentId=&keyword=` | 按拼写搜索 Lexarbor 全库释义；`keyword` 去空白后 1–100 字符 |
| `POST /api/vocabulary/notebook/items?studentId=` | `{word, meaningId}` 引用已有释义，或 `{word, meaning, partOfSpeech?}` 提交新释义审核 |
| `POST /api/vocabulary/notebook/items/{itemId}/remove?studentId=` | 移除自己加入的条目 |
| `POST /api/vocabulary/notebook/items/{itemId}/resubmit?studentId=` | `{word, meaning, partOfSpeech?}`: edit a rejected word, including one a teacher added, and submit it for review again |
| `PUT /api/vocabulary/notebook/photo?studentId=` | Accept one multipart `file`, JPEG or PNG by declared type, up to 20 MiB, and start recognition in the background |
| `GET /api/vocabulary/notebook/photo?studentId=` | Read the current import and its result for this account and student |
| `POST /api/vocabulary/notebook/photo/{id}/confirm?studentId=` | Accept a batch of selected and complete rows from the preview |
| `DELETE /api/vocabulary/notebook/photo/{id}?studentId=` | Cancel recognition or dismiss its preview or result |
| `POST /api/vocabulary/notebook/photo?studentId=` | Synchronous preview for existing clients |

请求体只保留 `word`、`meaningId`、`partOfSpeech`、`meaning` 四个字段（大小写重复的字段视为非法），BFF 固定注入 `actor: {type: "student"}`，转发不带用户凭据。Student 的生词本错误码保留并换成固定中文提示（例如 `VOCAB_NOTEBOOK_REMOVE_FORBIDDEN` → 老师加入的词只能由老师移除），其余失败统一为 503。

For the photo, the student is verified first; then a request that is not multipart, has another part name or count, another type, or no bytes answers 400 `VOCAB_PHOTO_INVALID` (请上传一张 20 MB 以内的 JPG 或 PNG 图片) without calling Student. The photo is forwarded on a client with a 300-second timeout, because Student waits for StructaDoc and Lexarbor; nginx gives this exact path a 300-second location. `VOCAB_PHOTO_IMPORT_UNAVAILABLE` (503) maps to 拍照导入暂时不可用，请稍后再试，或搜索单词加入.

For resubmit, `itemId` must be a GUID and the body keeps only `word`, `partOfSpeech` and `meaning`; `word` and `meaning` are required. An invalid request answers 400 without calling Student. `VOCAB_NOTEBOOK_ITEM_NOT_REJECTED` (409, the word no longer needs resubmitting) maps to 这个词已不需要重新提交，请刷新.

## Recoverable photo imports

Both portals scope imports by account and verified student. For each new image the client generates a GUID and sends it as the `importId` query parameter on `PUT …/notebook/photo`. Retrying with the same ID returns that task. `GET …/notebook/photo/tasks` returns `data.items` newest first, including the display filename, start time, state, remaining candidate count and cumulative successful additions. `GET …/notebook/photo?importId={id}` reads one task. Existing clients that omit the ID keep their original single-import behavior.

The status response wraps `data` with `success: true`. `data` is null when no import is available, or contains `id`, `version`, `state` (`recognizing`, `ready`, `failed`, `adding`), `candidates`, `added`, `failed` and `message`. The status read uses `Cache-Control: no-store`. Each preview candidate has a numeric `key`. Confirmation accepts `{version, rows: [{key, word, meaningId?, partOfSpeech?, meaning?}]}`. The portal checks the candidate keys and catalog choices and forwards the selected rows through the ordinary Student add route with the verified actor. Each row gets an independent result. Successful rows move from `candidates` into the cumulative `addedWords` array for this task. Each entry contains the original `key`, confirmed `word` and selected or submitted `meaning`. Failed rows carry an `error` and the submitted `selection` for retry. Repeating a confirmation with an already accepted version returns current status. Deleting a running add batch returns its current status.

The import lives in the accepting portal API process. Use a single API instance per portal for recovery and deploy the Portal APIs before their frontends. Retained previews and removal receipts expire after one hour, and restarting the API clears pending work and status. A confirmed batch interrupted by a restart may have committed some rows, which are visible in the notebook. The portal limits concurrent work and retained imports and returns 503 when full. Original photo bytes are held in memory for recognition. The portal keeps preview and batch results in memory until dismissal or expiry.

In the notebook, 拍照加词 opens a list of ongoing and actionable tasks, including recognition failures that can be dismissed. Select 添加照片 to start another import or open a row to review only that photo. Closing the dialog keeps the current import available. Open it again under the same account and student to resume. The server removes a named task as soon as no candidates remain, including an empty recognition. Unselected rows and failed additions keep the task open. Cancellation or clearing the preview also removes it. The portal keeps up to 256 removal receipts for up to one hour. A matching receipt returns HTTP 410 with code `PHOTO_TASK_REMOVED` on a repeated request for the same ID. Recognition shows elapsed time from `startedAt`, and confirmation shows `processed` out of `total` rows.

## 页面

**日常 → 背单词 → 学习计划** shows the notebook alongside the plan settings, with or without an active plan. Catalog search, photo import and word-family expansion sit beside the notebook lookup on wide layouts and above it on phones. Opening the plan loads summary counts. Opening 拍照加词 loads the task list. A keyword or filter requests a page of saved meanings with removal and resubmission actions. A lookup with no matches offers **去词库查并加入**, which searches the catalog using the same keyword and preserves the notebook filters. Catalog and photo previews check membership for just their candidate pairs. Changes update the counts and active results in place. See the [desktop](./screenshots/notebook-plan-1280.png) and [mobile](./screenshots/notebook-plan-390.png) views from the browser fixture.

- The optional 词性 picker is shared by both portals for new definitions, photo candidates and rejected submissions. It lists the eleven categories in [Lexarbor’s vocabulary model](https://github.com/philfanzhou/Lexarbor/blob/ac60c5ec51aef6361723929a6daa7a859fecbc92/src/Lexarbor.Domain/Models/VocabularyPartOfSpeech.cs), with Chinese labels and abbreviations. Exact-word catalog matches can supply additional labels. Existing photo and review labels stay selectable with their original values. 不指定词性 leaves the field empty.
- 搜索框按拼写搜索，结果按单词分组列出各词书的释义；已在生词本的显示「已在生词本」，否则可「加入」。
- 搜索前提示词库里没有的词可以自己填写。Lexarbor 按前缀匹配，结果里没有与输入相同的单词（大小写和首尾空格不计）时，显示「词库里没有『输入』」（有前缀相近的词时注明「下面是拼写相近的词」），并自动展开「填写新释义」（单词、可选词性、中文释义），说明需要管理员审核、审核通过后才开始学. The note also says that a rejected word stays in the notebook with the reason, is no longer scheduled for learning, and can be changed and resubmitted.
- 词库里有该单词时表单默认收起，结果下方的「没有我要的释义，自己填写」按钮可展开表单，为已有单词提交新释义。
- 清单显示「待审核」「已学」「老师加入」标记；老师加入的词不显示移除按钮。A pending word also shows 审核通过后开始学, because it is not learned until Lexarbor approves it ([ADR-0027](../../../../../docs/adr/0027-vocabulary-notebook-and-lexarbor-submissions.md#learning-waits-for-approval)). After a submission the notice says 已提交「…」，审核通过后开始学, or 已提交「…」，已通过审核，可以开始学 when Lexarbor approved it at once; a resubmission says 已重新提交「…」，审核通过后开始学 (or 已通过审核).
- A rejected word shows a 未通过 badge and the reviewer's reason as text (未通过原因：…), or 审核未通过，未说明原因 when `reviewComment` is null. A rejected word does not make a search result show 已在生词本, so the student can add the catalog meaning or submit again, which replaces the rejected state.
- A rejected word offers 修改并重新提交, including one a teacher added. It opens a form under that word, prefilled with its word, part of speech and meaning, with only one form open at a time. On success the form closes, a notice shows and the list reloads. On failure the form stays open with the server message.
- A word that review approved with changed text shows a 审核时已修改 badge, then 原来填写： followed by the entered word, part of speech and meaning, and the review note as text, or 审核时修正了内容 when there is no note. The label does not say whether AI or an administrator reviewed it. It is otherwise an ordinary ready word.
- The list (`GET`) passes Student's `data` through unchanged, including `status: "rejected"`, `reviewComment` and `original`.
- 拍照加词 accepts one JPEG or PNG up to 20 MiB. The status panel shows when the photo is uploading and when recognition has started. Once recognition starts, the user can refresh or leave and return to the same notebook to see progress or the preview. The user can explicitly cancel recognition. On failure the panel shows the error and offers 重试识别 while the original photo is available in page memory. Returning after a failed recognition requires selecting the photo again.
- The 照片里的单词 preview supports both spelling-only words and words with Chinese definitions. Matching follows the [Student contract](../../../../services/ruoyu.student/docs/modules/VocabularyLearning/Notebook.md#photo-import).
  - Both portals wrap long words and definitions within the preview. On phones the definition editor spans the row below spelling and part of speech. On desktop the three fields sit side by side. The candidate list scrolls vertically while the confirmation and dismissal actions stay visible.
  - The 加入 button submits the current meaning of one candidate regardless of its checkbox. Choose a catalog meaning or complete the spelling and definition first. The preview stays open during confirmation. While the task remains open, a successful addition collapses in place with a checkmark and 已加入. Expand the row to read the saved definition. Other rows keep their edits and batch selections. Failed additions stay available for retry.
  - 待加入 shows the selected catalog meaning with its part of speech and book. 请选择释义 opens a list of meanings to choose from. Users can also choose to enter their own definition for review.
  - 新词 lets users edit the recognized spelling, part of speech and definition. 待补释义 prompts the user to enter a Chinese definition when the photo supplied only a spelling. An unlisted word starts with the spelling and complete definition extracted from the photo. An existing word and meaning starts collapsed with 已在生词本 and is excluded from confirmation. Expand it to see the details or choose another meaning. Choosing another meaning updates eligibility and the selected count. Rejected entries remain eligible for resubmission.
  - 加入所选 N 个 counts the selected rows that are ready. After the portal accepts confirmation, the batch continues when the user leaves. Returning shows its progress or result. Confirmed words remain collapsed in recognition order when the task is reopened. Failed rows keep their submitted values and errors. Incomplete rows remain available for editing. Edits and selections made before confirmation belong to the open page. 清除预览 discards the task and its remaining candidates.
  - An empty preview asks for a clearer photo. Leaving or changing students stops the page's status checks. Reopening the same notebook resumes checks under the current account. If a status check fails, use 重查进度 to reconnect to the current import.

## 验证

`tests/frontend/vocabulary-notebook.test.cjs` covers both portals, including notebook actions, rejection and revision notices, recognition feedback, cancellation and retry, and batch confirmation with spelling-only or incomplete entries. BFF boundary checks are in `src/user_portal/backend/Tests/VocabularyNotebookBoundaryTests.cs`.

## Word-family expansion

The 词形与派生词 button opens a dialog. On desktop, the searchable, paged source list stays beside the meanings and the first result opens automatically. On phones, the source list opens first and 返回已学词 returns to the same page. Select 派生词 to see only derivatives or 词形变化 to see only inflections. The footer counts selections across both groups for the current source and stays visible while the meanings scroll. Switching sources preserves each source's unsubmitted selections until the dialog closes. 加入生词本 submits up to 20 selected relationships and meanings for the current source. Word forms appear first, followed by derivatives. Each selectable meaning has a tappable row with its spelling relationship and Chinese definition. Selecting it chooses that exact meaning. Existing meanings show 已在生词本 without a checkbox. If an existing meaning is missing a family relationship, its 补充关系 button adds just that relationship and preserves other selections. Each entry shows all saved family sources. Multiple relationships with the same spelling can be selected together; the same meaning shares one entry, and an existing or learned meaning can receive a missing relationship. Results distinguish added meanings from additional relationships.

`GET word-family/sources`, `GET word-family/candidates` and `POST word-family/items` live under the existing Notebook route. The student must own the selected student record. Familiar and mastered words are eligible. The portal verifies access and injects the actor before forwarding the request. See the [Student contract](../../../../services/ruoyu.student/docs/modules/VocabularyLearning/Notebook.md#word-family-expansion) for payloads and status codes.
