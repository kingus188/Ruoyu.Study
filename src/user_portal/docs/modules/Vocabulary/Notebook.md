# 学生生词本

决策与业务规则见 [ADR-0027](../../../../../docs/adr/0027-vocabulary-notebook-and-lexarbor-submissions.md)；下游接口、条目合并与审核同步见 [Student Notebook](../../../../services/ruoyu.student/docs/modules/VocabularyLearning/Notebook.md)，本门户不维护第二套规则。

## BFF 契约

所有路径需要已认证账户，并在查询串携带该账户可访问的唯一 `studentId`；缺失返回 403，重复或非法返回 400，越权返回 403，均不调用 Student。

| 方法与路径 | 用途 |
|---|---|
| `GET /api/vocabulary/notebook?studentId=` | 生词本清单 |
| `GET /api/vocabulary/notebook/search?studentId=&keyword=` | 按拼写搜索 Lexarbor 全库释义；`keyword` 去空白后 1–100 字符 |
| `POST /api/vocabulary/notebook/items?studentId=` | `{word, meaningId}` 引用已有释义，或 `{word, meaning, partOfSpeech?}` 提交新释义审核 |
| `POST /api/vocabulary/notebook/items/{itemId}/remove?studentId=` | 移除自己加入的条目 |
| `POST /api/vocabulary/notebook/items/{itemId}/resubmit?studentId=` | `{word, meaning, partOfSpeech?}`: edit a rejected word, including one a teacher added, and submit it for review again |

请求体只保留 `word`、`meaningId`、`partOfSpeech`、`meaning` 四个字段（大小写重复的字段视为非法），BFF 固定注入 `actor: {type: "student"}`，转发不带用户凭据。Student 的生词本错误码保留并换成固定中文提示（例如 `VOCAB_NOTEBOOK_REMOVE_FORBIDDEN` → 老师加入的词只能由老师移除），其余失败统一为 503。

For resubmit, `itemId` must be a GUID and the body keeps only `word`, `partOfSpeech` and `meaning`; `word` and `meaning` are required. An invalid request answers 400 without calling Student. `VOCAB_NOTEBOOK_ITEM_NOT_REJECTED` (409, the word no longer needs resubmitting) maps to 这个词已不需要重新提交，请刷新.

## 页面

日常 → 背单词新增「生词本」页签，使用共享组件 `@shared/components/data/VocabularyNotebook.vue`：

- 搜索框按拼写搜索，结果按单词分组列出各词书的释义；已在生词本的显示「已在生词本」，否则可「加入」。
- 搜索前提示词库里没有的词可以自己填写。Lexarbor 按前缀匹配，结果里没有与输入相同的单词（大小写和首尾空格不计）时，显示「词库里没有『输入』」（有前缀相近的词时注明「下面是拼写相近的词」），并自动展开「填写新释义」（单词、可选词性、中文释义），说明需要管理员审核、审核通过后才开始学. The note also says that a rejected word stays in the notebook with the reason, is no longer scheduled for learning, and can be changed and resubmitted.
- 词库里有该单词时表单默认收起，结果下方的「没有我要的释义，自己填写」按钮可展开表单，为已有单词提交新释义。
- 清单显示「待审核」「已学」「老师加入」标记；老师加入的词不显示移除按钮。A pending word also shows 审核通过后开始学, because it is not learned until Lexarbor approves it ([ADR-0027](../../../../../docs/adr/0027-vocabulary-notebook-and-lexarbor-submissions.md#learning-waits-for-approval)). After a submission the notice says 已提交「…」，审核通过后开始学, or 已提交「…」，已通过审核，可以开始学 when Lexarbor approved it at once; a resubmission says 已重新提交「…」，审核通过后开始学 (or 已通过审核).
- A rejected word shows a 未通过 badge and the reviewer's reason as text (未通过原因：…), or 审核未通过，未说明原因 when `reviewComment` is null. A rejected word does not make a search result show 已在生词本, so the student can add the catalog meaning or submit again, which replaces the rejected state.
- A rejected word offers 修改并重新提交, including one a teacher added. It opens a form under that word, prefilled with its word, part of speech and meaning, with only one form open at a time. On success the form closes, a notice shows and the list reloads. On failure the form stays open with the server message.
- A word that review approved with changed text shows a 审核时已修改 badge, then 原来填写： followed by the entered word, part of speech and meaning, and the review note as text, or 审核时修正了内容 when there is no note. The label does not say whether AI or an administrator reviewed it. It is otherwise an ordinary ready word.
- The list (`GET`) passes Student's `data` through unchanged, including `status: "rejected"`, `reviewComment` and `original`.
- 切换学生会丢弃迟到响应并清空搜索。

## 验证

`tests/frontend/vocabulary-notebook.test.cjs` 编译共享组件，覆盖学生与教师两套路由、加入/投稿/移除、错误提示与切换学生，以及待审核标记、审核通过后开始学和即时通过的提示；It also covers editing and resubmitting a rejected word: prefill, the route, success with reload and failure, and the 审核时已修改 badge with the entered text and the note or generic line. BFF 边界见 `src/user_portal/backend/Tests/VocabularyNotebookBoundaryTests.cs`, including the resubmit route.
