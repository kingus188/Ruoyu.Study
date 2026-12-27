# Teacher daily vocabulary settings

The [current domain rules](../../../../../docs/adr/0024-vocabulary-continuous-daily-routine.md) replace the Homework orchestration in ADR-0019. Vocabulary Learning owns continuous daily settings, cards, questions, scoring and check-ins inside Student. Homework owns no new vocabulary assignments.

## Authorization and API

All routes remain under `/api/admin/vocabulary`. Before any downstream call the BFF verifies teacher identity, English-subject authorization and the managed-student relationship. Trusted teacher/student ids come from that boundary; caller credentials and actor fields are not forwarded. Version conflicts require refresh.

| Route | Current behavior |
|---|---|
| POST assign | Create Student settings only for a student without Active settings; existing Active returns hasActivePlan without changing it. No Homework calls. |
| GET students/{studentId}/plan | Active settings plus a null latestFinished compatibility placeholder; retired settings are not queried. |
| PUT plans/{id} | Explicit version and complete ordered segments, or compatible single-book fields; segments may not be empty. Saving a teacher adjustment transfers control. 接管当前计划 retains the student's current books and count when taking over. |
| POST plans/{id}/end | 409 VOCAB_ROUTINE_CONTINUOUS after authorization/ownership checks; no Student end request. |
| POST plans/{id}/revoke | Release teacher control through Student; no deletion of learning history or Homework references. Version conflict refreshes and retries once. |
| GET catalog/books, catalog/books/{id}/units | Existing Student/Lexarbor read-only proxy. |

The teacher roster and 每日学习量 editor show the daily total. Choosing 50 sets a target of 25 new words and 25 reviews. The editor stores half the displayed total in the existing count field.

Assign accepts studentIds, dailyNewWords (the compatible name for per-group size, 1-200) and either segments (1-20 ordered books, each with optional ordered unitIds; the same shape as PUT) or the compatible single-book bookId/optional unitIds. Sending segments together with bookId/unitIds returns 400 VOCAB_INVALID_REQUEST; an empty segments list returns 400 VOCAB_PLAN_SCOPE_INVALID; with neither, a missing bookId returns 400 VOCAB_BOOK_ID_REQUIRED ([ADR-0026](../../../../../docs/adr/0026-vocabulary-plan-requires-book.md)). All are rejected without downstream calls. Segments are forwarded to Student create unchanged; the legacy fields keep the original single-book request. Existing title, instructions and operationId fields may be accepted from older clients but do not create a second-service operation. Results contain created, hasActivePlan or failed; retries see the existing routine. Concurrent create conflicts become hasActivePlan. Cancellation propagates.

PUT accepts segments as 1-20 objects with nonempty bookId and optional string-array/null unitIds; an empty list returns 400 VOCAB_PLAN_SCOPE_INVALID. Mixing legacy scope fields with segments or duplicate case variants is rejected. Responses retain the legacy first-book fields; historical empty scopes (bookId empty, unitIds null) stay readable by the overview projection. Remaining validation, fixed error mapping and no-secret response policy are unchanged.

## UI

While the same student's drawer is open, a teacher can switch to 学习情况 to check words and return to an unfinished 每日学习量 or 教材 edit. Switching tabs does not save the draft. Cancelling the edit or closing the drawer discards it.

The Daily [class roster](../DailyRoster.md) owns vocabulary creation/adjustment: the “管理” action on each student row opens the 学习计划 tab of the student's drawer, which shows the current scope and the notebook. 每日学习量 and 教材 have separate controls. The former sets the maximum number of words in each learning and review group. 调整范围 or 选择词书 opens the ordered book list and unit selection. Each editor saves its own field with the current plan version. For a student without a plan, the initial count is held until the first book is saved. Saving a teacher adjustment transfers control. 接管当前计划 retains the student's current books and count when taking over. There is no batch setting. Homework creation offers only ordinary homework and periodic check-ins. The daily-settings form applies only to the one student its drawer was opened for, with no student picker or subject selector, because vocabulary is always English. Revoke is an outlined danger button in a separate section under the form when the teacher controls the settings. It explains that learning records are retained and opens a confirmation. 保存教材 saves inside the scope editor and returns to the updated summary in the same drawer. Notebook actions can then continue for that student. A pending save or revoke locks the editor, tabs and dismissal. A pending revoke also locks confirmation cancellation. Saving scope requires all books selected and a changed book's units loaded. Saving the count requires only a valid count. The public end action is absent. Revoke returns management to the student and preserves learning/check-ins. Historical empty scopes do not display a scope-progress percentage; check-in statistics remain available. Student changes, logout, close and unmount cancel requests and reject late responses.

Student and teacher homework queries exclude all legacy VocabularyPlan rows before counting and paging. Frontends remove vocabulary homework cards, enrichment and navigation; unexpected task types fail the list rather than silently changing its counts. Historical references in unconsolidated environments remain excluded. See Homework [list query](https://github.com/philfanzhou/Exercita/blob/main/docs/modules/Homework/ListQuery.md).

## Verification and deployment

Build/test TeacherPortal.sln in Release and build the frontend with npm run build. Run teacher-vocabulary-scope-editor.test.cjs, teacher-vocabulary-assign-adjust.test.cjs, teacher-vocabulary-plan-edit.test.cjs and teacher-vocabulary-catalog.test.cjs from the repository frontend tests. HTTP boundary tests cover authorization, versions, ordered-book assign, rejected empty scopes and no Homework requests. The controlled fixture tests UI only; deployment must upgrade Student/Homework, both BFFs and both frontends before restoring vocabulary traffic. Rollback restrictions and data-preservation evidence are in ADR-0024.
