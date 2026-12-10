# ADR-0033 Transfer vocabulary learning to Lexarbor per student

**Accepted, 2026-11-19.** Extends [ADR-0019](0019-vocabulary-learning-context.md) and [ADR-0024](0024-vocabulary-continuous-daily-routine.md).

Student holds historical cards, reviews, plans, days, questions, attempts and notebook records. Some records refer to retired catalog content, superseded plans or missing historical scheduler inputs. Each row, including those with missing values, is evidence.

The User and Teacher Portals retain authentication and student-level authorization. Student acts as their compatibility gateway. For an enrolled student, Lexarbor is the sole writer and executes vocabulary learning, scheduling, grading, notebook and reporting rules. Other students continue using the existing implementation. A backend learning key identifies the stable caller, and the existing student UUID identifies the learner within that caller. Book, meaning, plan, question and notebook IDs stay valid. Student owns the underlying student profile and sends deletion through a durable outbox.

An explicit operator handoff drains requests, copies all ten relations, verifies every stored column and changes the route only after the destination commits. A store UUID and rotating generation fence a delayed request. The per-student route and pending operation survive a process restart. The previous copy is kept and checked for independent edits before reuse. A rollback copies back subsequent learning before returning ownership. Mixed teacher queries resolve each plan against its authoritative owner.

Earlier Homework and Student backups can contribute original historical records to a separate, verified audit archive. Old tasks do not become due again. Formerly missing facts stay missing when no original evidence survives. The [operational procedure](https://github.com/philfanzhou/Studia/blob/main/docs/development/LearningHandoff.md) defines cutover, evidence import, recovery and verification.

Once all existing and new learners use Lexarbor, an operator may close the rollback window and permanently retire Student's frozen vocabulary tables. The verified retirement and its routing constraints commit together. Student retains profile ownership, routing and deletion delivery. Restarts honor retirement. The operational procedure above covers verification and recovery.

Following retirement, Student is a gateway for every vocabulary learner. New installations retain only profile routing and deletion delivery. Existing installations must finish the verified handoff on the mixed-routing release before deployment. The Student API has no local learning fallback.
