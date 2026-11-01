# 教师管理学生生词本

决策与业务规则见 [ADR-0027](../../../../../docs/adr/0027-vocabulary-notebook-and-lexarbor-submissions.md)；下游接口与合并规则见 [Student Notebook](../../../../services/ruoyu.student/docs/modules/VocabularyLearning/Notebook.md)。

## BFF 契约

教师身份、英语学科（3）与管辖学生由 `TeacherVocabularyAuthorization` 校验，失败不调用 Student；写入以 `actor: {type: "teacher", teacherId}` 转发，`teacherId` 取自已校验的登录身份。

| 方法与路径 | 用途 |
|---|---|
| `GET /api/admin/vocabulary/students/{studentId}/notebook` | 学生的生词本清单 |
| `GET /api/admin/vocabulary/notebook/search?keyword=` | 搜索 Lexarbor 全库释义（只校验英语教师身份） |
| `POST /api/admin/vocabulary/students/{studentId}/notebook/items` | `{word, meaningId}` 引用已有释义，或 `{word, meaning, partOfSpeech?}` 提交新释义审核 |
| `POST /api/admin/vocabulary/students/{studentId}/notebook/items/{itemId}/remove` | 移除任何条目 |

教师再次加入学生已加入的词，条目改为教师加入，学生之后不能移除。错误码 `VOCAB_NOTEBOOK_INVALID`、`VOCAB_NOTEBOOK_ITEM_NOT_FOUND`、`VOCAB_NOTEBOOK_MEANING_NOT_FOUND`、`VOCAB_STUDENT_NOT_FOUND`、`VOCAB_CATALOG_UNAVAILABLE` 保留并换成固定中文提示，其余失败为 503 `VOCAB_SERVICE_UNAVAILABLE`。

## 页面

入口在「日常」背单词名单：每名学生行内的“生词本”按钮直接打开该学生详情抽屉的「生词本」标签，点行打开抽屉后也可切到该标签（共享组件 `VocabularyNotebook`，`teacher` 模式），只对英语教师显示；教师可以搜索加词、提交新释义和移除任何条目。

## 验证

`src/teacher_portal/backend/Tests/VocabularyNotebookBoundaryTests.cs` 覆盖未登录、非教师、非英语、非管辖学生不调用 Student，非法请求 400，写入的 teacher actor 与错误映射；前端见 `tests/frontend/vocabulary-notebook.test.cjs`。
