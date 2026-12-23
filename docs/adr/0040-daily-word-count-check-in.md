# ADR 0040 — Check in by the daily word count

- Status: Accepted. [ADR-0050](0050-daily-practice-count.md) supersedes the counting and target rules for daily assignments.
- Date: 2026-12-07
- Context: Vocabulary Learning, User Portal, Teacher Portal and external Lexarbor
- Supersedes: the check-in condition in [ADR-0024](./0024-vocabulary-continuous-daily-routine.md#每日选词与打卡) ("有实际任务且两组完成才打卡") and the independence of [Unit Practice](../contexts/vocabulary-learning/CONTEXT.md) from check-ins. Daily selection, the two groups and every other ADR-0024 and [ADR-0026](./0026-vocabulary-plan-requires-book.md) rule still apply.

## Context

The student sets one daily amount in 学习计划, for example 50 words. Lexarbor schedules that amount as two groups, normally half new words and half reviews, and checked a day in only when both groups were finished. Words practised in 单元突击 and in 再来一组 after the check-in did not count toward anything shown on 今日. A student who spent the evening practising a unit saw no daily progress.

The split into two groups is how Lexarbor generates the day's questions. It is not a promise that the student must do exactly that mix.

## Decision

### Check-in rule

A Plan Day is checked in once its **Daily Word Count** reaches its **Daily Word Target**.

- **Daily Word Target** is the number of words actually assigned to the day across both groups. It normally equals the plan's daily amount and is smaller only when fewer words are available, as before.
- **Daily Word Count** is the number of distinct words credited on that Beijing date from every source:
  - finished words of the day's learning and review groups, counted as before;
  - new words learned in an Extra Learning Batch;
  - words answered in an Extra Review Batch;
  - Unit Practice words answered correctly.
- A word counts once per date, whichever sources credit it.
- The count is not capped. A student can reach 80 of 50.
- Finishing both groups still checks the day in. It is now one way of reaching the target.
- A day with no assigned words still has no check-in, and a student without an active plan has no target and no check-in. Both are unchanged.
- A check-in is never withdrawn. Existing `completed_at` values are never recomputed.

### Unit Practice credit

- A Unit Practice word is credited when any of its meanings is answered correctly, either on the first pass or in a retry round. Wrong and unknown answers credit nothing until a retry is correct.
- The credit belongs to the Beijing date of that answer.
- Every book and unit counts, whether or not it is in the plan scope.
- Credits are stored apart from the session, so replacing or restarting a session keeps the day's credits. They are stored even when the student has no active plan.
- Unit Practice still creates and updates no Memory Card. A due review that the student skips stays due and is scheduled again on later days.

### After the check-in

Unfinished daily tasks stay available as optional work and still count when done. Extra batches keep their existing availability rules, and they skip today's unfinished group words: an Extra Learning Batch does not select today's unlearned new words, and an Extra Review Batch does not ask today's unfinished review cards. A card is therefore never rated twice on one day.

### Display

- 今日 shows one counter, `count/target`, without separating new words, reviews or Unit Practice. The counter keeps rising after the target; the progress bar stops at full.
- The Unit Practice summary shows today's count and, when the day is checked in, 今日已打卡.

### Teacher Portal

Check-ins are not labelled by source. Calendars, streaks and check-in rates include days reached with Unit Practice. The roster's review-backlog reminder continues to show students whose due reviews pile up.

## Data and migration

- Lexarbor learner storage version 10 adds a credit table keyed by learner, Beijing date and word. Daily-group progress and words learned in Extra Learning Batches stay in the Plan Day, as before; the table only stores credits from Unit Practice and Extra Review Batches. The count for a day is the union of both.
- Version 10 also stores each Unit Practice target's word key. Targets in sessions started before the upgrade get the key derived from their saved spelling.
- No credit is backfilled. Earlier Unit Practice answers have no answer date, and extra review answers before the upgrade remain counted only in their batch. Existing Plan Days, check-in dates, streaks and rates are not changed.
- The upgrade is additive and runs per learner schema on its first request, in one transaction, like earlier versions. A host that supports only version 9 refuses version 10. Roll back by restoring the pre-upgrade backup or roll forward.
- The today snapshot adds `dailyWords: { counted, target }`. Student forwards it unchanged. The User Portal falls back to the existing group fields when it is absent, so Lexarbor deploys first, then the User Portal. Student needs no deployment.

## Options considered

- **Let Unit Practice fill only the learning group.** This would have kept due reviews mandatory. Rejected: the daily amount is one total, and the student should be credited for any vocabulary work.
- **Count every answered Unit Practice word.** Rejected: only correct answers show that the word was recalled, and it discourages tapping through a unit.
- **Count only units inside the plan scope.** Rejected: students would not understand why one unit counts and another does not.
- **Cap the counter at the target.** Rejected: the uncapped count shows how much the student actually did.
- **Label check-ins by source for teachers.** Deferred. The credit table keeps enough history to add a label later.

## Consequences

- A student can check in without doing that day's due reviews. Reviews are never lost: they remain due and appear in later days. Teachers see a growing backlog through the existing reminder.
- Students who use Unit Practice or extra batches see their real daily effort on 今日.
- Lexarbor reads one small indexed query per daily answer to evaluate the target.
