# Teacher daily vocabulary settings

The [current domain rules](../../../../../docs/adr/0024-vocabulary-continuous-daily-routine.md) replace the Homework orchestration in ADR-0019. Vocabulary Learning owns continuous daily settings, cards, questions, scoring and check-ins inside Student. Homework owns no new vocabulary assignments.

## Authorization and API

All routes remain under `/api/admin/vocabulary`. Before any downstream call the BFF verifies teacher identity, English-subject authorization and the managed-student relationship. Trusted teacher/student ids come from that boundary; caller credentials and actor fields are not forwarded. Version conflicts require refresh.

| Route | Current behavior |
|---|---|
| POST assign | Create Student settings only for a student without Active settings; existing Active returns hasActivePlan without changing it. No Homework calls. |
| GET students/{studentId}/plan | Active settings plus a null latestFinished compatibility placeholder; retired settings are not queried. |
| PUT plans/{id} | Explicit version and complete ordered segments, or compatible single-book fields; segments may not be empty. Teacher adjustment transfers student control as before. |
| POST plans/{id}/end | 409 VOCAB_ROUTINE_CONTINUOUS after authorization/ownership checks; no Student end request. |
| POST plans/{id}/revoke | Release teacher control through Student; no deletion of learning history or Homework references. Version conflict refreshes and retries once. |
| GET catalog/books, catalog/books/{id}/units | Existing Student/Lexarbor read-only proxy. |

Assign accepts studentIds, dailyNewWords (the compatible name for per-group size, 1-200) and either segments (1-20 ordered books, each with optional ordered unitIds; the same shape as PUT) or the compatible single-book bookId/optional unitIds. Sending segments together with bookId/unitIds returns 400 VOCAB_INVALID_REQUEST; an empty segments list returns 400 VOCAB_PLAN_SCOPE_INVALID; with neither, a missing bookId returns 400 VOCAB_BOOK_ID_REQUIRED ([ADR-0026](../../../../../docs/adr/0026-vocabulary-plan-requires-book.md)). All are rejected without downstream calls. Segments are forwarded to Student create unchanged; the legacy fields keep the original single-book request. Existing title, instructions and operationId fields may be accepted from older clients but do not create a second-service operation. Results contain created, hasActivePlan or failed; retries see the existing routine. Concurrent create conflicts become hasActivePlan. Cancellation propagates.

PUT accepts segments as 1-20 objects with nonempty bookId and optional string-array/null unitIds; an empty list returns 400 VOCAB_PLAN_SCOPE_INVALID. Mixing legacy scope fields with segments or duplicate case variants is rejected. Responses retain the legacy first-book fields; historical empty scopes (bookId empty, unitIds null) stay readable by the overview projection. Remaining validation, fixed error mapping and no-secret response policy are unchanged.

## UI

The Daily [class roster](../DailyRoster.md) owns vocabulary creation/adjustment: the “管理” action on each student row opens the 学习设置 tab of the student's drawer, which uses the settings form (`VocabScopeEditor`: the book list is the shared `VocabularyScopeBooks` the student settings page also uses — only the plan's books by default, a book's units in click order only after “调整单元”, and the name search, catalog filters and name-only book list only after “＋ 添加词书” or “换书” — followed by the per-group count with presets and an estimate); editing starts from that student's current books, units and count and saves with the read version; a student without settings is assigned. Teacher adjustment transfers student control as before. There is no batch setting. Homework creation offers only ordinary homework and periodic check-ins. The daily-settings form applies only to the one student its drawer was opened for, with no student picker or subject selector, because vocabulary is always English. Revoke is an outlined danger button in a separate section under the form when the teacher controls the settings. It explains that learning records are retained and opens a confirmation. The fixed footer keeps cancel/save actions; saving or revoking disables the form, tabs and dismissal, and a pending revoke also disables confirmation cancellation. Saving needs every book chosen and a changed book's units loaded; an unchanged scope sends only the per-group count, a single book uses the compatible bookId/unitIds fields and several books send segments. The public end action is absent. Revoke returns management to the student and preserves learning/check-ins. Historical empty scopes do not display a scope-progress percentage; check-in statistics remain available. Student changes, logout, close and unmount cancel requests and reject late responses.

Student and teacher homework queries exclude all legacy VocabularyPlan rows before counting and paging. Frontends remove vocabulary homework cards, enrichment and navigation; unexpected task types fail the list rather than silently changing its counts. Historical references in unconsolidated environments remain excluded. See Homework [list query](../../../../services/ruoyu.homework/docs/modules/Homework/ListQuery.md).

## Verification and deployment

Build/test TeacherPortal.sln in Release and build the frontend with npm run build. Run teacher-vocabulary-scope-editor.test.cjs, teacher-vocabulary-assign-adjust.test.cjs, teacher-vocabulary-plan-edit.test.cjs and teacher-vocabulary-catalog.test.cjs from the repository frontend tests. HTTP boundary tests cover authorization, versions, ordered-book assign, rejected empty scopes and no Homework requests. The controlled fixture tests UI only; deployment must upgrade Student/Homework, both BFFs and both frontends before restoring vocabulary traffic. Rollback restrictions and data-preservation evidence are in ADR-0024.
