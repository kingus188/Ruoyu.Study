# Textbook listening calendar

[ADR-0025](../../../../../docs/adr/0025-server-learning-calendar.md) owns the calendar, per-pass content-time, effectiveness, strict ten-minute check-in and legacy exclusion decisions. Student owns listening data; Doctheca owns recordings. No vocabulary plan is needed.

## Internal HTTP contract

Portal callers authenticate and authorize the student; Student is restricted to trusted internal networking. All routes use `/api/textbook-audio` and `Cache-Control: no-store`. Existing catalog, media relay and legacy reporting are unchanged.

| Route | Contract |
|---|---|
| `PUT listening-passes/{id}?studentId=` | Canonical nonempty GUIDs. Exactly `visitId,documentId,scopeNodeId,nodeId,audioId,listenedMs,coveredMs,durationMs,completed`. All required. First request must be zero progress, false completed; success 204. |
| `GET listening-calendar?studentId=&month=yyyy-MM` | Optional month defaults to server Beijing month. Returns studentId, today, trackingFrom, month and all days in that month. |
| `GET listening-days/{yyyy-MM-dd}?studentId=&page=1&pageSize=50` | Page >=1, pageSize 1..100; returns studentId,today,trackingFrom,date,listenedMs,completed,page,pageSize,totalCount,items. |

Progress values are integer milliseconds. Duration is 1..86,400,000, played content is 0..duration, unique covered content is 0..played content. A pass ID permanently identifies one student, visit, document, selected scope, recording node, audio and duration; mismatch is 409. Invalid inputs are 400, missing student/content is 404 and dependency failure is 503. Errors retain safe TEXTBOOK_AUDIO / TEXTBOOK_LISTENING codes. Cancellation propagates.

Calendar days contain date, nullable listenedMs, completed and state (`noData`, `future`, `pending`, `missed`, `checkedIn`). Before trackingFrom and after today, duration is null. On tracked dates, no effective passes means zero. Check-in is strictly listenedMs > 600000, calculated by Student. Details only contain effective passes, never merged: id,startedAt,documentTitle,scopePath,nodePath,fileName,listenedMs. Ordering is start descending then ID; totals cover all passes, independently of the selected page. All UTC start instants display as Beijing time in both portals.

## Storage and migration

`20261027000000_AddListeningCalendar` adds `textbook_listening_pass`, `textbook_listening_valid_pass` and singleton `listening_calendar_epoch`. Startup converges the same schema idempotently. These SQL-managed structures do not change the EF entity model. Each pass has a student cascade foreign key and a `(student_id,started_at)` index. Creation-time Doctheca names are snapshots; later reports only update progress. The validity view applies the per-pass 20-second/full-coverage rule. No legacy row is copied or converted. trackingFrom is the later Beijing date of activation and student creation.

Reports send zero registration when playback starts, cumulative progress at first advancement and every further 30 content seconds, and on pause/end/change/leave. Native loop wrap closes the previous pass and registers another. Page hiding/unmount uses keepalive. Failed reports remain best effort and never interrupt audio; there is no durable offline queue. A delayed/rejected registration can lose listening and fixes its date at first accepted server registration. Physical phone background delivery remains a separate deployment verification.

## Verification

- `Tests/ListeningCalendarPostgresTests.cs` extends the actual Student HTTP/PostgreSQL fixture: 19,999/20,000 ms, short completion/coverage, 2x server bounds, repeats, monotonic replay, exact ten minutes, paginated detail, legacy exclusion, no-data history, cross-midnight and student cascade.
- `tests/frontend/textbook-audio.test.cjs`: production playback/reporting, per-loop separation, seek coverage and final ended interval.
- Both Portal boundary suites cover login, student linkage/teacher scope, canonical forwarding, strict report fields and response whitelists.
- `tests/frontend/listening-calendar.test.cjs`: both portal URLs, server dates, separate passes, old dates, failures and late student responses.

Build/test Student in `src/` with the existing solution. PostgreSQL cases require `STUDENT_SCAN_TEST_CONNECTION`; full backup cases additionally require `STUDENT_SNAPSHOT_TEST_PG_CONTAINER`. Build both Portal solutions/frontends and run the focused frontend tests from the repository root. Deploy in the ADR order; controlled tests do not establish physical-device acceptance.
