# ADR-0025: Server Beijing dates and per-pass textbook listening

- Status: Accepted
- Date: 2026-10-27
- Supersedes: ADR-0019 client-owned daily vocabulary dates and ADR-0022 elapsed-time/effectiveness rules for new listening statistics.

## Decision

The Daily page uses a server-owned Beijing calendar (UTC+08:00). Vocabulary today, issuing, answers, free-review answer dates, overview dates, plan calendar windows, check-ins and streaks use that calendar. Client localDate/timezone fields remain syntactically validated compatibility hints; they cannot select a write date or a statistics timezone. Historical saved vocabulary local_date/completed_at facts are retained without relabeling. UTC instants remain the storage representation. The authenticated Portal learning-clock endpoint supplies browser calendar ranges; device date/timezone cannot select today.

Textbook listening uses played content time: 60 seconds at 2x counts 60 seconds. Each playback pass, including every loop, is independent. For recordings at least 20 seconds long, a pass becomes effective at 20,000 ms and contributes its entire played content time. A shorter recording must finish with full content coverage; seeking past part of it does not qualify. Pauses can resume a pass; leaving, selecting/restarting a recording or a loop creates a separate pass. Repeats contribute separately. No visit-wide threshold applies.

Each pass is registered at zero with the server. The server fixes its start instant before consulting Doctheca; that Beijing date owns the whole pass, including after midnight. Later cumulative updates are monotonic, bounded by recording duration and by twice server elapsed time plus one second (the player's maximum speed is 2x). Reports cannot submit a date, start timestamp, student identity, or content names. Content ownership and creation-time names are verified with Doctheca. Registration failures never block playback; unregistered offline listening cannot be retrospectively backdated.

Daily check-in requires strictly more than 600,000 ms of effective content time. Exactly ten minutes is incomplete. This is separate from vocabulary check-in. Student and teacher see the same listening calendar; a date opens paginated effective passes, each with start time, textbook, lesson, recording and duration. Ineffective passes are excluded. Teacher reads reuse teacher membership, English subject and managed-student authorization on every request. No teacher playback/report or record-edit permission is added.

## Historical data and rollout

The persistent singleton activation instant is inserted once by migration/startup, never advanced on restart; earlier dates show no data rather than zero.

### Legacy-client compatibility amendment (2026-10-28)

The initial exclusion of legacy sessions caused successful reports from unrefreshed browsers to disappear from the calendar. Accepted legacy sessions whose server-owned start instant is at or after activation now also enter the calendar table, including already saved sessions. This supersedes the initial legacy-exclusion decision and provides an explicit elapsed-time exception to the native content-time statistics.

Each legacy session has one compatibility row with a separate calendar ID and a unique source reference. A database trigger atomically mirrors the original accepted, server-bounded elapsed time and snapshots; migration/startup idempotently backfills the same range. Legacy effectiveness retains ADR-0022's five-second session and thirty-second visit thresholds. Repeated or out-of-order reports update the same row monotonically. Native passes retain their independent twenty-second/full-coverage rules. Both sources contribute once to the daily total using their original server start dates, including across midnight. The strict ten-minute daily check-in threshold remains unchanged.

Legacy duration can be unknown, and elapsed time can exceed recording duration after loops. These facts remain unchanged; no speed, pass boundaries or coverage are inferred. Compatibility rows cannot be updated through the native pass endpoint. Pre-activation sessions remain excluded. Backfill preserves all original sessions, native passes, vocabulary dates and the activation instant.

Deploy Student migration/code first, both Portal BFFs second and frontends last. Existing vocabulary local_date hints remain compatible. Old frontends continue reporting legacy sessions and now contribute compatibility statistics without needing a refresh. The compatibility update needs only Student; existing Portal contracts are unchanged. Keep compatibility code/schema when rolling back other components. Its Down refuses while compatibility rows exist, preserving learning history. The original calendar migration Down destroys pass history and must only run after stopping writes and taking a backup. No new runtime dependency or remote content change is required.

### Check-in goal delivery amendment (2026-12-09)

Student is the only owner of the check-in goal. It keeps the value as one code constant (`ListeningCalendar.CheckInGoalMs`, 600,000 ms) and returns it as `goalMs` on the calendar and daily-details responses. Both Portal BFFs whitelist it and the teacher class roster copies it onto each listening row. The shared calendar, the teacher roster and the 催一下 texts draw their progress bars and goal wording from `goalMs`; no frontend decides a check-in. The goal stays a decision of this ADR, not deployment configuration. Student recalculates every day from stored totals on each read, so a new value would also change the result of earlier days; any future change must first decide how history is judged.

The field is additive. Deploy Student first, then both Portal BFFs, then frontends. A BFF accepts a Student response without `goalMs` and forwards none, and a frontend that receives none falls back to ten minutes for display only, so rolling back Student leaves the calendar working. A present `goalMs` that is not a positive whole number of at most one day makes the BFF return its usual safe 503.

## Authority

- [Student listening calendar](https://github.com/philfanzhou/Studia/blob/main/docs/modules/ListeningCalendar.md)
- [Student vocabulary daily contract](https://github.com/philfanzhou/Studia/blob/main/docs/modules/VocabularyLearning/DailyLearning.md)
- [Student Portal textbook audio](../../src/user_portal/docs/modules/TextbookAudio.md)
- [Teacher listening calendar](../../src/teacher_portal/docs/modules/ListeningCalendar.md)
