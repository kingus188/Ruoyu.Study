# 教师管理学生生词本

决策与业务规则见 [ADR-0027](../../../../../docs/adr/0027-vocabulary-notebook-and-lexarbor-submissions.md)；下游接口与合并规则见 [Student Notebook](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/Notebook.md)。

In the notebook, 拍照加词 opens the current teacher and student’s task list. 添加照片 starts an independent import, and each row opens its own candidates. The teacher routes accept the same importId query parameter and photo/tasks collection as the student portal. Closing the dialog keeps the current import available. Open it again under the same account and student to resume. The server removes a named task as soon as no candidates remain, including an empty recognition. Unselected rows and failed additions keep the task open. Cancellation or clearing the preview also removes it. The portal keeps up to 256 removal receipts for up to one hour. A matching receipt returns HTTP 410 with code `PHOTO_TASK_REMOVED` on a repeated request for the same ID. Recognition shows elapsed time from `startedAt`, and confirmation shows `processed` out of `total` rows.

Teachers can use 加入 on a photo candidate to add just its current meaning for the selected student. Confirmed words collapse in place with 已加入. Expand one to read the saved definition. A meaning already in the notebook starts collapsed with 已在生词本 and can be expanded to choose a different meaning. The remaining candidates keep their edits and checkbox states. The footer still adds the checked, complete candidates together.

## BFF 契约

教师身份、英语学科（3）与管辖学生由 `TeacherVocabularyAuthorization` 校验，失败不调用 Student；写入以 `actor: {type: "teacher", teacherId}` 转发，`teacherId` 取自已校验的登录身份。

| 方法与路径 | 用途 |
|---|---|
| `GET /api/admin/vocabulary/students/{studentId}/notebook` | 学生的生词本清单 |
| `GET /api/admin/vocabulary/notebook/search?keyword=` | 搜索 Lexarbor 全库释义（只校验英语教师身份） |
| `POST /api/admin/vocabulary/students/{studentId}/notebook/items` | `{word, meaningId}` 引用已有释义，或 `{word, meaning, partOfSpeech?}` 提交新释义审核 |
| `POST /api/admin/vocabulary/students/{studentId}/notebook/items/{itemId}/remove` | 移除任何条目 |
| `POST /api/admin/vocabulary/students/{studentId}/notebook/items/{itemId}/resubmit` | `{word, meaning, partOfSpeech?}`: edit any rejected word of the student and submit it for review again |
| `POST /api/admin/vocabulary/students/{studentId}/notebook/photo` | Photo import preview: multipart with exactly one `file` part, JPEG or PNG by declared type, 1 byte to 20 MB. Answers Student's `candidates`; adds nothing and keeps nothing |
| `PUT` or `GET /api/admin/vocabulary/students/{studentId}/notebook/photo` | Start or read a background import |
| `POST /api/admin/vocabulary/students/{studentId}/notebook/photo/{id}/confirm` | Confirm a background import batch as the verified teacher |
| `DELETE /api/admin/vocabulary/students/{studentId}/notebook/photo/{id}` | Cancel recognition or dismiss the result |

教师再次加入学生已加入的词，条目改为教师加入，学生之后不能移除。错误码 `VOCAB_NOTEBOOK_INVALID`、`VOCAB_NOTEBOOK_ITEM_NOT_FOUND`、`VOCAB_NOTEBOOK_MEANING_NOT_FOUND`、`VOCAB_STUDENT_NOT_FOUND`、`VOCAB_CATALOG_UNAVAILABLE` 保留并换成固定中文提示，其余失败为 503 `VOCAB_SERVICE_UNAVAILABLE`。

For resubmit, `itemId` must be a GUID and the body keeps only `word`, `partOfSpeech` and `meaning`; `word` and `meaning` are required. An invalid request answers 400 without calling Student. 409 `VOCAB_NOTEBOOK_ITEM_NOT_REJECTED` is kept, with the message 这个词已不需要重新提交，请刷新.

For the photo, the teacher and the managed English student are verified first; then a request that is not multipart, has another part name or count, another type, or no bytes answers 400 `VOCAB_PHOTO_INVALID` without calling Student. The photo is forwarded on its own client with a 300-second timeout; nginx (the Teacher frontend's and the public gateway's `/teacher/` hop) gives this path a 300-second location. 400 `VOCAB_PHOTO_INVALID` and 503 `VOCAB_PHOTO_IMPORT_UNAVAILABLE` are kept with fixed messages. Confirmed candidates are added through the add route above, as the teacher.

The asynchronous endpoints share the [import lifecycle and response contract](../../../../user_portal/docs/modules/Vocabulary/Notebook.md#recoverable-photo-imports). Each request verifies the current teacher and their access to the English student's notebook; status belongs to that teacher account and student.

## 页面

English teachers open **日常 → 管理 → 学习计划** for one student. The **补充生词** section uses the shared notebook in teacher mode. It is a card like 每日学习量 and 教材 above it: an icon tile, the title, 生词本共 N 条释义 and a 刷新 button. A search field with a magnifier and the 搜索 button come next, then two tiles, 拍照加词 (识别单词表照片) and 词形与派生词 (从已学的词扩展). Catalog matches read like a dictionary: each headword with its phonetic, then one row per meaning with its part of speech, book and a + 加入 button or 已在生词本. A failed search shows the shared alert with 重试. The 填写新释义 form puts 单词或短语 and 词性 side by side when the card is wide enough, with the review note in a tinted box. 查看生词本 shows the count and, when there are any, 待审核 and 未通过 counts. It expands the list for review, removal and resubmission. Each meaning is one row with a thin orange or red bar for words awaiting review or turned down. On a narrow card (460 px or less) the badges and actions move under the text, so a review reason keeps the full width. Search, photo import and word-family operations apply independently of the scope editor. A submitted word shows a 待审核 badge and 审核通过后开始学: the student learns it only after Lexarbor approves it, and the notice after submitting says so (or 已通过审核，可以开始学 when Lexarbor approved it at once), as in the [student view](../../../../user_portal/docs/modules/Vocabulary/Notebook.md). The teacher can also use 拍照加词 exactly as the student view describes; the confirmed words are added as the teacher's, so the student cannot remove them. A rejected word stays in the list with a 未通过 badge and the reviewer's reason, or 审核未通过，未说明原因 when there is none; the teacher can remove it, or add the catalog meaning or submit again to replace it. 修改并重新提交 opens a form under the word, prefilled with its text. On success the list reloads; on failure the form stays open with the message. The word keeps who added it. A word that review approved with changed text shows a 审核时已修改 badge, 原来填写： with the entered word, part of speech and meaning, and the review note, or 审核时修正了内容 when there is no note. The list passes Student's `data` through unchanged, including `status: "rejected"`, `reviewComment` and `original`.

## 验证

`src/teacher_portal/backend/Tests/VocabularyNotebookBoundaryTests.cs` 覆盖未登录、非教师、非英语、非管辖学生不调用 Student，非法请求 400，写入的 teacher actor 与错误映射 (resubmit and photo import included)；前端见 `tests/frontend/vocabulary-notebook.test.cjs`。

## Word-family expansion

The 词形与派生词 dialog uses the [shared word-family picker](../../../../user_portal/docs/modules/Vocabulary/Notebook.md#word-family-expansion), including the two-pane desktop layout, phone navigation and per-source selection count. The teacher selects meanings directly in the word forms and derivatives groups. Existing meanings show 已在生词本 without a checkbox. If an existing meaning is missing a family relationship, its 补充关系 button adds just that relationship and preserves other selections. Each entry shows all saved family sources. Multiple relationships with the same spelling can be selected together; the same meaning shares one entry, and an existing or learned meaning can receive a missing relationship. Results distinguish added meanings from additional relationships.

`GET word-family/sources`, `GET word-family/candidates` and `POST word-family/items` live under the existing Notebook route. The teacher must teach English and manage the selected student. Every learned word with a catalog location is eligible. The portal verifies access and injects the actor before forwarding the request. See the [Student contract](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/Notebook.md#word-family-expansion) for payloads and status codes.
