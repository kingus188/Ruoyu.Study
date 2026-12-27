# ADR-0049 One Ruoyu MCP tool catalog

2026-12-21. The User Portal hosts a stateless Streamable HTTP endpoint at /mcp with server identity ruoyu. It registers typed tools explicitly and filters discovery and invocation by grant. Adding a provider requires an explicit permission catalog and a provider-specific service credential.

Device approval uses the existing authenticated student profile. The portal binds each device to one account, one linked student and a set of tools. Redeemed grants persist until revocation, independently of portal sessions. The User Portal owns redeemed grants in the dedicated PostgreSQL schema `portal_mcp`. Ownership stays with the consent endpoint because device grants span providers. Studia still owns learner links. A single Portal instance keeps pending codes in memory. It stores token digests and grant metadata and discards the login bearer. The schema and import marker are committed together so a stale file cannot replay revoked grants. Legacy file storage remains available before migration. A lost device token can be replaced by its owner through pairing with the same student and tool set. Each request checks learner ownership and current staff access through a signed membership lookup using the existing shared portal caller key.

The portal creates an isolated downstream client for each permitted call. Emenda validates the product caller and a short-lived signed student assertion bound to the internal route and read purpose. Emenda owns the confirmed review filter, caller isolation and image access. Public and internal credentials have separate audiences.

See the [connection and verification contract](../../src/user_portal/docs/Integration/Mcp.md).
