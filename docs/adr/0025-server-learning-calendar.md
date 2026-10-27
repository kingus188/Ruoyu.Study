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

Legacy elapsed-time sessions are preserved and remain writable by old clients, but never enter the new calendar. A separate pass table and a persistent singleton activation instant make the change explicit; old dates show no data rather than zero. The activation instant is inserted once by migration/startup, never advanced on restart. No attempt is made to infer speed, loop boundaries or coverage from legacy rows.

Deploy Student migration/code first, both Portal BFFs second and frontends last. Existing vocabulary local_date hints remain compatible. Old frontends continue reporting legacy sessions without producing new-calendar statistics. Rolling back binaries retains both datasets and the activation instant; migration Down destroys the new pass data and must only run after stopping writes and taking a backup. No new runtime dependency or remote content change is required.

## Authority

- [Student listening calendar](../../src/services/ruoyu.student/docs/modules/ListeningCalendar.md)
- [Student vocabulary daily contract](../../src/services/ruoyu.student/docs/modules/VocabularyLearning/DailyLearning.md)
- [Student Portal textbook audio](../../src/user_portal/docs/modules/TextbookAudio.md)
- [Teacher listening calendar](../../src/teacher_portal/docs/modules/ListeningCalendar.md)
