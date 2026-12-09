# Student listening calendar

The student detail drawer opened from the “日常 → 听课文” [class roster](./DailyRoster.md) hosts a shared listening calendar. It shows daily effective content time and a check-in only after strictly more than Student's `goalMs` (currently ten minutes). Clicking a date lists each effective playback pass separately with Beijing start time, textbook, lesson, recording and played content time; repeated recordings remain separate. Previous months are available back to activation; earlier dates show no statistics. Errors are retryable and never display as zero. Student changes clear old calendar/detail and invalidate pending requests.

The teacher calendar starts expanded and can be folded using its monthly check-in summary. Student Portal starts the same component folded above textbook selection; the display behavior is documented in [TextbookAudio](../../../user_portal/docs/modules/TextbookAudio.md#check-in-summary).

- `GET /api/admin/textbook-audio/students/{studentId}/calendar?month=yyyy-MM`
- `GET /api/admin/textbook-audio/students/{studentId}/days/{yyyy-MM-dd}?page=1&pageSize=50`

Every request verifies current Teacher membership, English subject and managed student using the existing vocabulary authorization boundary. Denials do not call Student. A separate cookie-free, nonredirecting five-second client forwards only canonical student/date/paging fields. Responses are whitelisted, failures use fixed safe errors, and all outcomes are no-store. An optional `goalMs` is forwarded when Student returns a positive whole number of at most one day; any other value is a 503 ([ADR-0025 amendment](../../../../docs/adr/0025-server-learning-calendar.md#check-in-goal-delivery-amendment-2026-12-09)). No identity credential is forwarded. There are no teacher write routes.

Rules, Student route fields, storage and rollout are owned by [Student listening calendar](https://github.com/philfanzhou/Studia/blob/main/docs/modules/ListeningCalendar.md) and [ADR-0025](../../../../docs/adr/0025-server-learning-calendar.md). The same shared calendar component is used by the student portal. Validation: `Tests/ListeningCalendarBoundaryTests.cs`, `tests/frontend/listening-calendar.test.cjs`, TeacherPortal Release build/test and frontend `npm run build`.
