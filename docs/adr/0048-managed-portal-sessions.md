# ADR 0048 Managed portal sessions for context providers

Accepted. Extends ADR 0020 and ADR 0047 for deployments that opt in.

A signed-in user can keep using a published workspace without a live portal tab. Both a browser refresh and a private context request resolve one portal session. The portal BFF owns rotation. The identity provider owns the grant and Chat owns its independent OIDC session. Neither receives portal refresh credentials from browser storage in this mode. Portal membership, subject and learner authorization still run for each operation.

Use PostgreSQL for an atomic claim and durable logout. A claim commits before contacting the issuer. Concurrent callers wait up to nine seconds and read the winner. Rotation replaces both encrypted credentials only under the current version and live session. A timeout with unknown outcome fences reuse and closes the session after 30 seconds. A rejected grant closes only that portal. DNS or TLS setup failure allows a short retry while the existing access token remains valid. There is no background renewal. The renewal window is the smaller of a minute and one fifth of remaining token life at issuance. Sessions have an absolute seven day limit.

The host cookie binds a browser. A separate row per issuer and portal holds an opaque revision and preferred selection. A fresh sign-in rotates the cookie, invalidates another account and requires same-account sibling contexts to be republished. A handoff checks the source under lock and rechecks it before saving a new target grant. Rotation keeps the context revision. Changing portal or learner never transfers conversation ownership.

Logout fences all grants for that browser before remote revocation. Late rotations enter the same durable revocation queue. A worker checks the queue every five seconds and retries failed deliveries. Managed access token digests are checked locally until expiry. Other services that independently accept JWTs may accept an already issued token until its expiry. External grant revocation is observed at the next issuer check. The normal authorization checks can reject access earlier.

See [operational settings and migration](../release-and-deployment.md#managed-portal-sessions).