# Teacher daily vocabulary settings

The [current domain rules](../../../../../docs/adr/0024-vocabulary-continuous-daily-routine.md) replace the Homework orchestration in ADR-0019. Vocabulary Learning owns continuous daily settings, cards, questions, scoring and check-ins inside Student. Homework owns no new vocabulary assignments.

## Authorization and API

All routes remain under `/api/admin/vocabulary`. Before any downstream call the BFF verifies teacher identity, English-subject authorization and the managed-student relationship. Trusted teacher/student ids come from that boundary; caller credentials and actor fields are not forwarded. Version conflicts require refresh.

| Route | Current behavior |
|---|---|
| POST assign | Create Student settings only for a student without Active settings; existing Active returns hasActivePlan without changing it. No Homework calls. |
| GET students/{studentId}/plan | Active settings plus a null latestFinished compatibility placeholder; retired settings are not queried. |
| POST plans/batch-get | At most 100 ids; managed-student filtering remains. |
| PUT plans/{id} | Explicit version and complete ordered segments, or compatible single-book fields; segments may not be empty. Teacher adjustment transfers student control as before. |
| POST plans/{id}/end | 409 VOCAB_ROUTINE_CONTINUOUS after authorization/ownership checks; no Student end request. |
| POST plans/{id}/revoke | Release teacher control through Student; no deletion of learning history or Homework references. Version conflict refreshes and retries once. |
| GET catalog/books, catalog/books/{id}/units | Existing Student/Lexarbor read-only proxy. |

Assign accepts studentIds, bookId, optional unitIds and dailyNewWords (the compatible name for per-group size, 1-200). An empty or omitted bookId returns 400 VOCAB_BOOK_ID_REQUIRED without downstream calls ([ADR-0026](../../../../../docs/adr/0026-vocabulary-plan-requires-book.md)); units must be valid. Existing title, instructions and operationId fields may be accepted from older clients but do not create a second-service operation. Results contain created, hasActivePlan or failed; retries see the existing routine. Concurrent create conflicts become hasActivePlan. Cancellation propagates.

PUT accepts segments as 1-20 objects with nonempty bookId and optional string-array/null unitIds; an empty list returns 400 VOCAB_PLAN_SCOPE_INVALID. Mixing legacy scope fields with segments or duplicate case variants is rejected. Responses retain the legacy first-book fields; historical empty scopes (bookId empty, unitIds null) stay readable by the overview projection. Remaining validation, fixed error mapping and no-secret response policy are unchanged.

## UI

The Daily [class roster](../DailyRoster.md) owns vocabulary creation/adjustment: “开启” and “调整” on each row, the student overview, and batch settings that assign students without settings and PUT the same settings (with each read version) to students who have them; teacher adjustment transfers student control as before. Homework creation offers only ordinary homework and periodic check-ins. The daily-settings form supports review-only, an ordered multi-book scope, per-group size, version-aware saves and independent catalog retries. The public end action is absent. Revoke returns management to the student and preserves learning/check-ins. Empty scope does not display a scope-progress percentage; check-in statistics remain available. Student changes, logout, close and unmount cancel requests and reject late responses.

Student and teacher homework queries exclude all legacy VocabularyPlan rows before counting and paging. Frontends remove vocabulary homework cards, enrichment and navigation; unexpected task types fail the list rather than silently changing its counts. Historical references in unconsolidated environments remain excluded. See Homework [list query](../../../../services/ruoyu.homework/docs/modules/Homework/ListQuery.md).

## Verification and deployment

Build/test TeacherPortal.sln in Release and build the frontend with npm run build. Run teacher-vocabulary-assign-adjust.test.cjs, teacher-vocabulary-plan-edit.test.cjs and teacher-vocabulary-catalog.test.cjs from the repository frontend tests. HTTP boundary tests cover authorization, versions, rejected empty scopes and no Homework requests. The controlled fixture tests UI only; deployment must upgrade Student/Homework, both BFFs and both frontends before restoring vocabulary traffic. Rollback restrictions and data-preservation evidence are in ADR-0024.
