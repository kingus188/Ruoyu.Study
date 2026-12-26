# ADR 0051 — Store student tutoring records in Studia

This decision supersedes [ADR 0029](0029-student-scoped-ai-tutor-state.md) for [student conversations and execution control](../../src/user_portal/docs/Integration/ManagedTutoring.md). Student ownership and access checks still apply.

A learner should be able to reopen a question when the answer provider is offline, continue with a replacement agent and authorize independent analysis. Keeping only an external conversation ID loses that context when the provider changes. Saving only finished replies would omit stopped attempts and leave gaps on disconnect.

The User Portal verifies account mapping and admits each question in Studia before calling AI Tutor over the existing private connection. Studia owns ordered images, attempts and answers. It rebuilds context from committed turns. The Portal uses AI Tutor's stateless streaming endpoint and checkpoints output in Studia. Independent analysis uses Studia's student grants. A read grant cannot approve mistakes, change grades or edit transcripts.

Studia reuses [shared originals](0036-shared-student-originals.md) for all internally admitted photos. SeaweedFS stores the bytes. PostgreSQL commits each execution, its ordered image references and the conversation's chat holds together. Existing external attachment gates remain in force. Internal admission requires no new settings or cohort enrollment. Back up both stores together.

Each student conversation owns a single title in Studia. Its first completed answer triggers a best-effort background title request through the Portal. The agent receives text and an image count. Studia accepts one result from that execution while the request is pending. This lets a student continue immediately and keeps title changes out of analysis revisions. A failed task leaves the initial caption or photo placeholder available.

This preserves the Portal's network origin and existing service addresses. It increases traffic between Studia, the Portal and the answer provider. Keep the learner API private. Replacing the answer adapter preserves records and IDs. There is one active archive. The previous provider's data stays in place for manual import.
