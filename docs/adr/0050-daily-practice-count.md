# ADR 0050 — Count each daily vocabulary answer as one word

Accepted on 2026-12-23. This replaces the daily assignment counting and target rules in [ADR-0040](0040-daily-word-count-check-in.md).

## Context

A learner could answer fifteen questions correctly before the first word finished all its repetitions. The daily counter stayed at zero. Misses could also extend the session.

## Decision

Lexarbor counts one word per answered daily question, including repeats, wrong answers and unknown answers. Retrying a submission does not count twice. The plan still selects words in two groups. Each assigned new meaning gets three questions and each review meaning gets two. The target is the sum of those questions. If a target cannot be issued, Lexarbor can replace it or drop the unavailable work. Scores never increase the target.

The existing `dailyWords` fields drive both the Today card and the study header. Group fields still describe the selected words and resume position. Extra batches and correct Unit Practice answers keep one credit per spelling across those sources. These credits are additive to daily answers. Check-in still requires a nonempty assignment and reaching the target or finishing both groups. Existing check-ins stand.

## Consequences

A day with 25 new and 25 review meanings has a target of 125. The first answer shows 1 / 125. Memory scheduling remains separate. Lexarbor combines each meaning's answers into one daily FSRS event. The Portal needs no additional counter or API fields.
