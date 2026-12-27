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

- The three pinned sub-tabs start with roster counts. Each visited list keeps its own unfiltered count, search, expanded rows, loaded pages and scroll position when moving between categories. Selecting the active category returns to the top. Left, Right, Home and End move between tabs. Closing the drawer restores focus to the roster button. If refreshing the roster removes that button, focus falls back to the selected filter unless the teacher has already moved elsewhere.
- The 44px search field uses 16px text. Editing removes old matches immediately. Search runs after a 300ms pause or on Enter. Within the search field and its results, Escape clears a nonempty search first and focuses the input. Clearing or choosing 查看全部单词 reloads the first unfiltered page of the current list.
- Due rows represent individual meanings and show stage and days overdue. Mastered rows represent words and show the review count for a single meaning or the number of meanings with their individual stages. Expand a row to see each meaning's first study date, last review, due date, reviews and lapses. Dates use Beijing calendar days and include the year when different from the server's current year.
- 加载更多 appends 30 rows at a time. The footer shows 已显示 N / total and offers 回到搜索 on long lists. Reading continues at the first new row unless the teacher has scrolled back or moved focus elsewhere while waiting. Repeated activation during a request has no effect.
- A failed search keeps the input and offers 重试 for the same query. A failed append keeps existing rows and offers 重试 in the footer. A 403 or 404 on any category clears all three cached lists and counts for this student. A later visit requires a fresh successful response. Changing student or closing the drawer cancels outstanding requests.
- Searches and automatic restarts discard the previous scroll position, including for a hidden category. If a later page reports a different total, the list restarts at page one with the same query and explains the refresh. When the focused row or footer disappears, the list holds focus during the restart. Unless the teacher moves focus, the first result or recovery action receives it when the request finishes.
- When a background category loses access, the current word list announces a fresh request and retains the typed search. Focus returns to the category tab if the focused result disappears.
- A page with missing or duplicate rows or more rows than its total allows shows the same retry action as a failed request.
- During a retry, focus stays within the word list so Escape can still clear the search. If the teacher scrolls back during pagination and the focused button disappears, keyboard navigation resumes at the visible words without moving the page. Moving focus elsewhere while waiting takes precedence over automatic focus on completion.
- When the search field is above the visible area, Tab from a pinned word category continues at the first visible word, including an expanded record whose heading has scrolled out of view. Press Enter on the active tab to return to the top and reach search with Tab. Short screens use the compact empty state.
- 易错词 shows the existing error-prone component for the same student.
- After a click on a review record, keyboard navigation continues from the corresponding word heading.
- On short landscape screens the drawer uses a compact heading to keep initial errors and empty lists visible. A search that would leave its first match or recovery action below the fold aligns the category bar at the top without moving keyboard focus. Scrolling up during pagination takes precedence over keeping the 回到搜索 button in view.

The mastered and due meaning details also show a type label when the latest issued question was a linked word-family question. The BFF accepts the optional `latestLinkedQuestionType` field with the three types defined in the Student contract.

No database, migration, dependency, configuration or credential change. Removing the endpoint and tab is a complete rollback; Student history is untouched.

## Verification

```bash
cd src/teacher_portal/backend
dotnet build TeacherPortal.sln --configuration Release
dotnet test TeacherPortal.sln --configuration Release --filter FullyQualifiedName~VocabularyWordsBoundary
```

`Tests/VocabularyWordsBoundaryTests.cs` covers authorization without downstream calls, input validation, the canonical outbound path and credential isolation, the whitelist, unsafe shapes and fixed errors.

Build the teacher frontend with `npm run build`. From the repository root, run `node --test tests/frontend/teacher-vocabulary-words.test.cjs tests/frontend/teacher-vocabulary-words.browser.cjs`. The browser suite uses the [Daily roster fixture](../../../../../tests/frontend/README.md#教师日常全班看板).
