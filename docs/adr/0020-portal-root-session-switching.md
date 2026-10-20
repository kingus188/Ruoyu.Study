# ADR 0020: Continuous Portal switching with retained login forms

- Status: Proposed for review; target design only, not implemented or deployed
- Date: 2026-10-20
- Design prerequisite: [IKP4RM](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKP4RM)
- Original acceptance owner: [IKP40P](https://gitee.com/philfanzhou/Ruoyu.Study/issues/IKP40P)

## Context

The maintainer explicitly requires continuous switching whenever the current account has destination permission, including Student → Teacher → Assistant → Student, and retention of each Portal's existing password/SMS login forms. These are product decisions. The storage and transaction design below is an engineering recommendation to assess in this PR, not a claim that the maintainer selected a storage product.

The current shared SSO controller exchanges a browser-supplied refresh token and writes the returned credentials into an inline script/localStorage, including the generic `refreshToken`. The account menu only emits the teacher switch action; Assistant navigation alone cannot establish its session. Assistant already has a success bootstrap. Adding another form does not solve repeated exchange after the original direct-login credential has been overwritten.

SignaCore's [cross-application grant decision](https://github.com/philfanzhou/SignaCore/blob/3dae92287c6d09fbca1d83f35dd3f2ad57e81949/docs/adr/0003-cross-application-refresh-grant.md) requires a directed trust relationship from the refresh credential's original application to the destination and rejects derived credentials for another cross-app exchange. Cross-app minting leaves the original credential intact; returning to its own app rotates it. This policy is retained.

## Decision

Adopt a backend-owned root session created only from a validated direct password/SMS grant. Each Portal receives an independent opaque cookie binding to that root and verified account. Switching uses the original root credential and the destination's own configured application credentials, through a one-time browser-bound handoff and completion. Credentials from a derived grant never become roots.

The [Portal switching capability contract](../../src/ruoyu.common/docs/bff-shared/PortalSwitching.md) is the single normative state, input, persistence and failure model. It owns lifetime limits, rotation and crash recovery, account replacement, local logout, trust configuration, migration, rollout and validation. This ADR records why that model is chosen without duplicating its transition rules.

Use a dedicated Portal authentication PostgreSQL database/schema through existing EF/Npgsql capabilities. Portal authentication infrastructure owns it; Teacher/Assistant membership and Learner data do not. Grant the three same-origin BFFs explicit access to encrypted root/completion state. A dedicated external secret file supplies the authenticated-encryption key. This adds a shared backend security boundary and operational responsibility; it does not convert ordinary downstream Bearer APIs into cookie APIs or change Shared audiences.

Keep each Portal's current forms, provider policy enforcement, role/membership rules, and access-token presentation model. Resolve PD-001 only for original-refresh authority and the one-time SSO return. Browser access-token hardening and automatic refresh remain a separate [narrow pending decision](../pending-decisions.md#pd-001-browser-access-token-hardening-and-automatic-refresh). PD-003 historical credential management and PD-004 gateway authentication are untouched.

## Alternatives

| Alternative | Reason not selected |
|---|---|
| Frontend-only Assistant form using the current refresh token | Cannot meet continuous-switch acceptance after a derived token replaces the direct credential. |
| Re-exchange derived tokens or compose intermediate trust edges | Contradicts SignaCore's single-hop rule; the original root must have each direct destination edge. |
| Shared SignaCore hosted login UI and audience migration | The maintainer selected retaining Portal forms; a hosted-login migration and downstream audience rewrite are outside this requirement. |
| Keep the original root refresh in JavaScript or a generic last-login cookie | Exposes root authority or silently chooses a different account after another Portal logs in. |
| Full cookie-only BFF conversion or automatic refresh | Adds an independent API/session contract beyond continuous switching; existing access APIs and session duration remain bounded. |

## Consequences and delivery boundary

The capability requires new shared sensitive state, serialization of root rotation, source/target generation checks, and coordinated compatible consumers. Deployment must provision its store/key and independently verify the exact authorized trust/admission matrix. No existing deployment rows are assumed and no provider policy change is implied.

Implementation is divided into independently testable store, direct-login binding, switching/completion and UI/rollout slices specified by the capability model. Their exact scope must follow this reviewed contract. This documentation PR changes no production code, dependency, schema, secret, trust row or live environment, and does not close IKP40P. Documentation validation is not runtime authentication acceptance.
