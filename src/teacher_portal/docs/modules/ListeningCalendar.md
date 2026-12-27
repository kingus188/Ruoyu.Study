# Student listening calendar

The student detail drawer opened from the “日常 → 听课文” [class roster](./DailyRoster.md) hosts a shared listening calendar. It shows daily effective content time and a check-in only after strictly more than Student's `goalMs` (currently ten minutes). Clicking a date lists each effective playback pass separately with Beijing start time, textbook, lesson, recording and played content time; repeated recordings remain separate. Previous months are available back to activation; earlier dates show no statistics. Errors are retryable and never display as zero. Student changes clear old calendar/detail and invalidate pending requests.

The teacher calendar opens on yesterday when the teacher selects 昨天未达标. The roster's Beijing date determines the first month request. If midnight has passed, the calendar uses yesterday relative to the latest server date, requesting the correct month when necessary. Other filters open on the server's current day. 上一位 and 下一位 follow the filtered order captured when the drawer opened and start each student's review at the top. Escape returns focus to the original student, or to the active filter if that row has left the list.

Selecting a date takes priority over an automatic month refresh. On short phones the drawer scrolls the selected day's summary into view after loading.

If a student finishes listening between requests, the latest daily response updates the calendar's time and check-in result. The roster uses the newly read days for the same student, including the status that controls reminder availability. A recovered calendar can restore a missing roster row when it covers all eight reporting dates. Otherwise the board requests the roster again.

If the reporting date changes between the month and day responses, the board refreshes the roster and requests the month again. While opening 昨天未达标, it recalculates yesterday from the day response before requesting that month. An explicit date selection stays on the day the teacher chose. If the dates still disagree, the calendar offers a retry. A keyboard user can retry a failed month or page request directly from 重试.

During automatic refresh the calendar keeps keyboard focus on the refresh and month controls. If the new daily totals conflict with the open details, the calendar immediately drops the old details. A failed detail request leaves the latest calendar status visible. Closing the drawer brings the original student back into view even after the roster has been reordered.

If an automatic refresh interrupts a long list, retrying the same date and page restores the drawer's scroll position after the records load. Changing the student, month, day or page clears that position.

The calendar and daily records appear side by side when space permits. On narrow screens, the records follow the calendar. Use the arrow keys to move by a day or week and Enter or Space to select. The selected date has a solid fill. A zero indicates a measured day with no effective listening. Dashed dates predate tracking. The goal and the day status come from the service. Retry targets the failed month or detail page. Folding the calendar returns to the current month's summary.

The teacher's daily total and individual passes retain fractional seconds so that an exact goal and a check-in just over it can be distinguished. For longer lists, the calendar stays in view on wide, tall displays. Phones and short windows offer 返回日历 to return to the selected date.

Student Portal starts the same component folded above textbook selection. See [TextbookAudio](../../../user_portal/docs/modules/TextbookAudio.md#check-in-summary).

- `GET /api/admin/textbook-audio/students/{studentId}/calendar?month=yyyy-MM`
- `GET /api/admin/textbook-audio/students/{studentId}/days/{yyyy-MM-dd}?page=1&pageSize=50`

Every request verifies current Teacher membership, English subject and managed student using the existing vocabulary authorization boundary. Denials do not call Student. A separate cookie-free, nonredirecting five-second client forwards only canonical student/date/paging fields. Responses are whitelisted, failures use fixed safe errors, and all outcomes are no-store. An optional `goalMs` is forwarded when Student returns a positive whole number of at most one day; any other value is a 503 ([ADR-0025 amendment](../../../../docs/adr/0025-server-learning-calendar.md#check-in-goal-delivery-amendment-2026-12-09)). No identity credential is forwarded. There are no teacher write routes.

Rules, Student route fields, storage and rollout are owned by [Student listening calendar](https://github.com/philfanzhou/Studia/blob/main/docs/modules/ListeningCalendar.md) and [ADR-0025](../../../../docs/adr/0025-server-learning-calendar.md). Run `tests/frontend/listening-calendar.test.cjs` for both portal views and `tests/frontend/teacher-listening.browser.cjs` against the built teacher frontend. Server validation uses `Tests/ListeningCalendarBoundaryTests.cs` and the TeacherPortal Release build and tests.
