# Continuous Portal switch acceptance host

Run the complete commands in [the frontend test guide](../../frontend/README.md#continuous-portal-switching). This optional executable hosts the actual three BFF applications through their existing TestServer transport, serves their production frontend builds and connects over HTTP to the separate SignaCore exchange acceptance provider. It has no SignaCore server assembly reference.

It reuses the repository's existing test runtime and EF InMemory provider. Its only controlled business dependency is the student account mapping; the actual Teacher/Assistant stores, callbacks, authorization and login completion code run. JWT middleware verifies real provider-signed tokens using that fixture's public JWKS. The provider uses neutral sample applications alpha/beta/gamma, mapped here to the three consumer portals.

The host binds only an ephemeral numeric-loopback address. Its `__control` endpoint changes only owned in-memory fixture membership for revocation tests. It is never registered by a production host or deployed by a product solution. Stop it with Ctrl+C after acceptance.
