# Vocabulary learning gateway

Student provides the existing student and teacher HTTP contracts and provisions the Student profile UUID in the bound Lexarbor store. Lexarbor owns plans, questions, grading, FSRS scheduling, cards, review history, notebooks and statistics. The Portals enforce account and teacher authorization before calling Student.

See [deployment](../../development/Deployment.md#lexarbor-business-api-keys), the [handoff procedure for older installations](../../development/LearningHandoff.md) and [ADR-0033](../../../../../../docs/adr/0033-lexarbor-learner-handoff.md). The older module specifications describe the learning contracts transferred to Lexarbor.

The gateway also forwards the four learner-scoped [unit practice operations](../../../../../user_portal/docs/modules/Vocabulary/UnitPractice.md). Lexarbor owns the session snapshot, scoring and retry rounds.
