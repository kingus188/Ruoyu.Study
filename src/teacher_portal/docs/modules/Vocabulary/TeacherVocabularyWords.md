# Teacher view of a student's mastered and due words

A teacher sees exactly which words a student has mastered, which meanings are due for review, and which are error-prone. The lists sit in the **学习情况** (learning status) tab of the student's drawer on the Daily roster. Mastered and due rules are owned by Student [WordList](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/WordList.md); error-prone words reuse [teacher error-prone words](./TeacherVocabularyErrorProne.md). The Portal computes no counts and writes nothing.

## HTTP and security boundary

`GET /api/admin/vocabulary/students/{studentId}/words?view=mastered|due&q=&page=1&size=20`

- The same three-step authorization as other per-student vocabulary reads: teacher identity, English subject 3 and a managed student. Denied requests and identity failures (fixed 503) never call Student.
- `studentId` must be a non-empty GUID. `view` must appear once and be `mastered` or `due`. `q` may appear once; it is trimmed, blank means no filter, and it is at most 50 characters. Paging follows the error-prone rules. Query keys are matched case-insensitively and a repeated key is 400.
- The outbound call sends only the canonical student ID, view, page, size and the escaped trimmed search, through `StudentService:Url`, without the browser JWT or Identity credentials. It shares the process-wide statistics request budget described in [Daily roster](../DailyRoster.md#shared-request-budget).
- Only HTTP 200 with `success=true` succeeds. The projection checks the owner, the echoed view, query, page and size, `counts`, that an unfiltered total equals its count, that a page holds at most `size` items, that each due item has exactly one meaning and each mastered item at least one mastered meaning, and the type of every listed field. Unlisted fields are dropped. Student 400 view/query/paging codes and 404 map to fixed errors; anything else, including malformed data, is a fixed 503. Cancellation propagates.

## Page

The Daily roster's 已掌握, 待复习 and 易错词 numbers on each vocabulary card are buttons. Each opens the student's drawer (`CreateTaskModal`) at the 学习情况 tab with that list selected; 管理 opens 学习计划, with scope editing and notebook actions together.

The tab is designed for phones first:

- Three equal sub-tabs show the count and name of each list and stay pinned to the top of the drawer while the list scrolls. They start with the roster numbers and switch to the counts returned by the lists. A list is created on first visit and kept, so switching back keeps its search and loaded pages.
- Mastered and due lists share one layout: a 44px search box with 16px text (no zoom on focus), a summary line, then one row per word with the word, its meanings and one fact on the right — 复习 N 次 for mastered words, 逾期 N 天 or 今天到期 for due meanings. In the mastered list, meanings that are not yet mastered are muted with a stage tag. Tapping a row expands first learned, last reviewed, next review, review count and forgetting count for each meaning.
- Lists load 30 at a time and append with 加载更多 (a full-width 44px button on phones) instead of page numbers, showing 已显示 N / total. Searching waits 300ms after typing and replaces the list.
- Failures show a fixed message with 重试; a failed later page keeps the rows already shown. 403 and 404 clear the list. Changing student or view cancels the old request and rejects late answers.
- 易错词 shows the existing error-prone component for the same student.

The mastered and due meaning details also show a type label when the latest issued question was a linked word-family question. The BFF accepts the optional `latestLinkedQuestionType` field with the three types defined in the Student contract.

No database, migration, dependency, configuration or credential change. Removing the endpoint and tab is a complete rollback; Student history is untouched.

## Verification

```bash
cd src/teacher_portal/backend
dotnet build TeacherPortal.sln --configuration Release
dotnet test TeacherPortal.sln --configuration Release --filter FullyQualifiedName~VocabularyWordsBoundary
```

`Tests/VocabularyWordsBoundaryTests.cs` covers authorization without downstream calls, input validation, the canonical outbound path and credential isolation, the whitelist, unsafe shapes and fixed errors.

Teacher frontend: `npm run build`; from the repository root, `node --test tests/frontend/teacher-vocabulary-words.test.cjs`. Browser checks use the [Daily roster fixture](../../../../../tests/frontend/README.md#教师日常全班看板).
