# ADR 0047 — Scoped questions from the two portals

The opt-in 学习问答 entry in 收录 is independent of AI Tutor. Each mounted view owns a local conversation, files and stream. Changing the account, learner or subject discards that view and cancels outstanding work. Neither the browser nor the identity service receives a mapping from a scope to a learner.

Both portals use the [shared BFF contract](../../src/ruoyu.common/docs/bff-shared/AgentQuestions.md). The student portal verifies a linked learner. The teacher portal independently checks current staff membership, subject assignment and a managed learner on every request. The subject is part of the teacher partition. Controller scope resolution is performed again during long responses. An identity role alone conveys no learner access.

A portal obtains a short-lived access token with its own confidential client and the signed-in access token. The existing portal-switch refresh grant stays independent. Each backend constructs the minimal context and the opaque scope. Revocation stops subsequent portal requests, including history, stream recovery and file download. A running model task can outlive the disconnected browser until its execution deadline.

Keep each feature off until all resource endpoints use the same owner partition. Disable the portal first during rollback. Do not send learner IDs or names as metadata, or copy customer data into diagnostics.
