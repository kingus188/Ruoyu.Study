# ADR-0052 One public MCP gateway with domain-owned providers

Accepted for design on 2026-12-27. Implementation is staged. This extends [ADR-0049](0049-portal-mcp.md) and changes how new tools enter the catalog. Its pairing, ownership and revocation rules continue to apply.

## Context

A family should be able to switch agents without pairing separately with every domain service or supplying a new set of grading instructions. The existing User Portal exposes four explicitly registered Emenda readers. Mirroring each provider operation and teaching workflow in the portal would tie domain releases to portal code changes. Exposing every provider to clients would multiply connections, credentials and policy decisions.

## Decision

Keep the User Portal's `ruoyu` server at `/mcp` as the single public MCP endpoint in the Ruoyu deployment. Use private, independently released providers. The gateway owns provider admission, the public namespace, client compatibility, delegated identity, grant enforcement, routing and audit. It aggregates tools, skills and their resources. New tools are discoverable only after explicit policy admits their contracts. The original four names and grants retain their read-only meaning.

Each provider owns its operations, domain skills, resources, validations and state. It verifies delegated access independently. Ruoyu.Study owns skills that coordinate several providers. The agent executes the workflow using separately authorized calls. A skill is guidance and confers no privilege. A domain invariant must hold for callers that never load a skill.

[Emenda](0041-emenda-exam-archive.md) owns a single paper's versioned Markdown report, its reference resolution, publication and complete PDF rendering. Both portals present the same content under their existing access rules. The standard browser export remains available. [Studia](0043-learning-analysis-archive.md) retains formal learning assessments across evidence sources. Publishing a paper report does not create a Studia assessment.

## Consequences

A provider can evolve compatible capabilities and teaching materials within its admitted scope. The gateway needs a versioned catalog, deny-by-default handling for changed permissions, and isolation when one provider is unavailable. A portal outage still affects public agent access. Keeping this boundary in the existing host avoids a separate public service and a second pairing system. Standalone products retain their own deployment choices.

See the [integration design](../integrations/exam-analysis.md) and [delivery sequence](../../.agent/plans/exam-analysis.md).
