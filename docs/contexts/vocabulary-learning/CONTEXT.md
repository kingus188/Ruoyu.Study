# Vocabulary Learning

Vocabulary Learning defines a student's continuous daily vocabulary study, memory state and review scheduling. Daily check-ins belong to this context; word-list content is provided by the external product Lexarbor.

The Portals authorize access and Student routes their learning requests. Lexarbor owns the complete vocabulary history and executes the learning rules for every learner. See [ADR-0033](../../adr/0033-lexarbor-learner-handoff.md).

## Language

**Vocabulary Learning Plan**:
A continuous daily vocabulary routine created by the student or set by a teacher; each Student has at most one current setting at a time, and it must have a new-word scope. Without a setting the student cannot check in and can only review due words; only the day's task is completed, and the long-running routine does not end.
_Avoid_: Homework, Periodic Check-In

**Plan Scope**:
The source of new words: one or more word books in order, each of which can be limited to certain units. Once the new words in the scope are learned, both groups are scheduled from already-learned words until a word book or unit is added. Scope Expansion means adding a book, adding a unit, or changing some units to the whole book; deleting, replacing a book and reordering are not expansions.
_Avoid_: Book, Range

**Book Screening**:

Book screening is a learner-initiated, resumable task for discovering vocabulary notebook candidates in a whole book. Lexarbor owns one selected book per learner and preserves progress when a learner switches between unfinished books. It freezes one target meaning per distinct word, and records the initial answer separately from a recheck. Confirmed candidates enter the normal vocabulary notebook. Screening is independent of the daily schedule and check-in.

**Vocabulary Notebook**:
Each Student's single vocabulary notebook, to which the student or their English teacher adds meanings, either by searching or from a confirmed photo of a printed word list; meanings in it that are available to learn (not pending review) and have no Memory Card yet are learned first as new words. It is not a segment of the Plan Scope and does not count toward the plan's total word count or Learning Progress.
_Avoid_: Plan Scope, Error-prone Meaning, custom word book

**Notebook Item**:
One meaning in the Vocabulary Notebook, identified by word and definition like a Memory Card, recording whether the student or a teacher added it. Students can remove only items they added; teachers can remove any item; removal does not affect memory cards or reviews.
_Avoid_: Memory Card, Vocabulary Entry

**Meaning Submission**:
A meaning that is missing from the entire Lexarbor library, for which the adding student or teacher fills in the part of speech and Chinese definition and submits it for review by a Lexarbor administrator. It is not learned before it is approved; once approved it enters the Supplementary Book and the owning student learns it as a new word. If the reviewer approves it with changed text, its Notebook Item is marked as revised during review and keeps what was entered and the reviewer's note. If rejected, its Notebook Item stays in the notebook as rejected, with the reviewer's reason when one was given, and is no longer learned. The student or their English teacher can edit a rejected item and resubmit it for review.
_Avoid_: custom word book, Mistake Item

**Supplementary Book**:
The single word book in Lexarbor that holds approved Meaning Submissions; it can be searched, referenced and used to generate questions, but cannot be used as a Plan Scope.
_Avoid_: Vocabulary Notebook, custom word book

**Plan Controller**:
The party that currently controls the Vocabulary Learning Plan: Student for a plan the student created that no teacher has adjusted; Teacher for a plan a teacher created, adjusted or took over. For a Student-controlled setting the student can change every parameter; for a Teacher-controlled setting the student can only expand the new-word scope or raise the words per group.
_Avoid_: Teacher, Staff Membership

**Memory Card**:
A Student's long-term memory state for one meaning, with reviews scheduled by FSRS; across books, the same word with the same definition is treated as the same card.
_Avoid_: Mistake Item, Practice

**Memory Stage**:
The memory stage shown by memory strength: 新词 (new), 学习中 (learning), 熟悉 (familiar), 掌握 (mastered). Vocabulary Size counts only "掌握" (mastered).
_Avoid_: Grade, Review

**Due Review**:
Memory Cards due for review today, including cards left over from earlier scopes. The daily task selects words from all learned words, due words first, topping up with not-yet-due words when there are too few; only the words selected for that day count toward the requirement.
_Avoid_: Daily Submission, Practice

**Free Review**:
Independent review of existing due Memory Cards when there is no active plan; the questions belong directly to the Student, create no plan day, and add no plan progress or check-in.
_Avoid_: New Learning, Plan Day, Session

**Unit Practice**:
A learner-selected practice session covering one textbook unit in one question mode: choice, mixed or spelling. The learner answers the entire scope, then reviews first-pass results and retries outstanding misses in the same mode. Lexarbor owns the session separately from daily scheduling and Memory Cards. Each word answered correctly adds to that day's Daily Word Count ([ADR-0040](../../adr/0040-daily-word-count-check-in.md)). See the [single-unit practice contract](../../../src/user_portal/docs/modules/Vocabulary/UnitPractice.md).

**Plan Day / Check-in Day**:
One day's learning unit of a Vocabulary Learning Plan on the server's Beijing-time calendar. It stores two task lists: today's learning prefers new words (first from the Vocabulary Notebook, then from the Plan Scope) and fills any shortfall with learned words, while today's review schedules learned words separately; each group is capped at the words per group, due words come first, old words never repeat between the groups, and the separate review group is filled first. An unavailable new-word slot can be filled by another eligible new word. A day with actual tasks is checked in once its Daily Word Count reaches its Daily Word Target; days without tasks are not checked in automatically.
_Avoid_: Daily Submission, Periodic Check-In

**Same-Day Practice**:
Repeated questions for a meaning in today's learning or review group. Each answer counts as one word. All answers for the meaning contribute to a single memory card rating.

**Extra Review Batch**:
A resumable batch started by the student after daily check-in. The target is the configured daily total. Lexarbor prioritizes the words missed on the last attempt and then other difficult words from both groups, then selects distinct learned words in review order, skipping unfinished daily cards. Each answer advances the batch and contributes to the Daily Word Count. Cards rated in today's assignment keep their schedule. Short batches show the actual available count. The daily assignment stays unchanged.

**Extra Learning Batch** (legacy API):
A limited batch of new-word learning after the day's check-in. New words come from the same sources in the same order as the Plan Day, skipping today's unlearned new words; its size is the daily plan amount at the time it starts, or the actual number of remaining words if fewer; after finishing, another batch can be started explicitly. It keeps its own progress and can be resumed, advances real learning progress, and adds its learned words to that day's Daily Word Count.
_Avoid_: Plan Day, Free Review

**Daily Word Target**:
The number of questions assigned to the Plan Day, including scheduled repetitions. Answer quality can change question order and future scheduling but never increases this target.
_Avoid_: Words per Group, Plan Scope

**Daily Word Count**:
Each daily question answered on a Beijing date counts as one word, including repeats, misses and unknowns. Extra batches and correct Unit Practice answers add one credit per distinct spelling across those sources. The count can exceed the Daily Word Target.
_Avoid_: Vocabulary Size, Learning Progress

**Cumulative Check-in Days**:
The number of distinct Beijing-time dates on which the Student checked in across all plans (active, ended and historically completed); switching plans does not reset it, and multiple plans on the same day count as one day.
_Avoid_: Check-in Rate, Vocabulary Size

**Check-in Streak**:
The number of consecutive check-in days counting back from today (if already checked in) or yesterday; it breaks at a day covered by a plan without a check-in, but days without a plan and an unfinished today do not break it.
_Avoid_: Cumulative Check-in Days, Check-in Rate

**Learning Progress**:
New words learned ÷ the plan's total word count, counted by word, measuring how far the plan has advanced; reaching 100% only means the new words in the current scope are learned, and the plan continues.
_Avoid_: Check-in Rate, Vocabulary Size

**Check-in Rate**:
Check-in days ÷ days elapsed from the plan's start to today (or its end date), measuring persistence; for a historically completed plan that was later resumed, the gap days in between are not counted.
_Avoid_: Learning Progress, Completion Rate

**Question Type**:
How a question tests a meaning. A new word starts with English-to-Chinese. Review can use English-to-Chinese, Chinese-to-English, fill-in-letters, part-of-speech choice or a Linked Word-Family Question, according to the card's Memory Stage and the available content.
_Avoid_: Question Kind, Mode

**Part-of-Speech Choice**:
A review question that gives a word from the same family, the target definition and the target part of speech, and asks the learner to choose the target spelling. The answer updates the memory card for the target meaning.

**Linked Word-Family Question**:
A review question that uses a recorded Family Source to ask the learner to choose the target spelling, identify its relationship to the source or complete the target spelling. The answer updates the target meaning's memory card.

**Fill-in-Letters Question**:
A question type that shows the Chinese definition and the word with some letters hidden, and the student fills in the hidden letters; it tests spelling recall rather than recognition from options. Lexarbor chooses which letters are hidden; the question keeps that pattern until it is answered or expires.
_Avoid_: Spelling Test, Dictation

**Error-prone Meaning**:
A meaning judged error-prone from recent answers (such as a high error rate or frequent forgetting in the last 30 days), tracked per meaning and question type; it is removed automatically once stably mastered.
_Avoid_: Mistake Item, Practice

**Vocabulary Size**:
The number of words in the system whose Memory Stage is "掌握" (mastered) (each word or phrase counts as one); it is not an estimate of real vocabulary size.
_Avoid_: Learning Progress, real vocabulary-size estimate

**Word Family**:
Words linked by a confirmed inflection or derivation. Family expansion starts with a learned word and lets a student or teacher choose a related meaning for the Vocabulary Notebook.

**Family Source**:
The learned word and relationship recorded when a related meaning is chosen through family expansion. A Notebook Item can retain multiple Family Sources, including different grammatical forms with the same spelling, while keeping its manual learning priority. A source is usable for linked review only when its exact source and target meanings have a confirmed pairing.
