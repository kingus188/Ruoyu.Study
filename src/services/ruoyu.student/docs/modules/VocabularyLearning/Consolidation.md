# Legacy vocabulary-plan consolidation

This is an explicit maintenance operation approved by the owner, not application startup behavior. Keep existing Active settings. For a student with only Completed/Ended settings, copy the latest settings into one new Active routine. Students with neither are untouched.

Before deleting retired settings, preserve calendar intervals, reactivation gaps, original checked-in dates/times and source/destination identities in [vocab_plan_legacy_history](../../database/tables/vocab_plan_legacy_history.md). Check-in reads combine these facts with current plans/days in the same read-only snapshot. Historical completion is never judged again using current requirements. Current routine creation/start dates stay unchanged, preserving gaps and the calendar's first date.

Current-plan statistics also union archived completion dates for that student, including dates before the current routine was created. Dates are counted once and future dates are excluded. Existing elapsed-day and learning/provenance calculations remain unchanged.

The [Student maintenance SQL](../../../../../../script/ops/consolidate-vocabulary-plans.sql) reparents issued questions without changing IDs or answers, moves historical day rows and merges same-date completion. It preserves original first-learning origins, memory states, due dates and review logs. Old configuration changes are removed after backup; minimal historical facts and the operational manifest remain. Current settings and learning facts are fingerprinted and checked unchanged. Conflicting nonzero progress/frozen lists, current-day legacy progress or unexpired old questions abort for review. Repeating completed consolidation is a no-op.

The [Homework maintenance SQL](../../../../../../script/ops/consolidate-vocabulary-homework.sql) removes only retired `VocabularyPlan` references. Unexpected detail, submission, annotation or process-log children abort deletion. Normal and PeriodicCheckIn remain untouched.

Stop writers, back up both databases, restore them into owned isolated databases and rehearse the exact SQL. Compare all students' full check-in responses, current settings, learning counts/fingerprints, unrelated tables and source mappings. The databases do not share a transaction: retain the same verified recovery point for both and recover consistently on failure. Restore traffic only after both databases and live HTTP reads meet acceptance. Keep recovery files; do not automatically delete old databases/images or edit machine-maintenance files.

`VocabularyConsolidationPostgresTests` covers current/old-only cases, same-day completion, calendar gaps, origin/question preservation, repeatability, rollback and guarded downgrade. Production restores add full-data and HTTP evidence. Build/test Student Release with dedicated PostgreSQL and run documentation checks.
