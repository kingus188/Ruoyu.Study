# ADR-0034 Retire the Assistant Portal

Accepted on 2026-11-22. This decision supersedes the Assistant Portal portion of [ADR-0030](0030-portal-hosted-administration.md).

The platform will operate the student and teacher portals. The independent assistant workspace combined delegated upload with subject-scoped mistake review. Maintaining its own authentication application, administration console, web/API release and regression coverage added a third deployment for this workflow. No replacement assistant workflow is part of this decision.

The Teacher Portal continues to authorize teachers through its own membership store. Retirement grants no teacher membership to former assistants. Student uploads and Emenda mistake records remain with their existing owners. The old web prefix returns HTTP 410 at User Web. The repository no longer provisions the assistant database, deploys its containers or registers its SignaCore applications.

For existing installations see the [upgrade procedure](../deploy-test/README.md#upgrading-from-the-retired-services). Database disposal and live identity administration require separate operational decisions.
