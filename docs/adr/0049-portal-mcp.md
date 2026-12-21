# ADR-0049 One Ruoyu MCP tool catalog

2026-12-21. The User Portal hosts a stateless Streamable HTTP endpoint at /mcp with server identity ruoyu. It registers typed tools explicitly and filters discovery and invocation by grant. Adding a provider requires an explicit permission catalog and a provider-specific service credential.

Device approval uses the existing authenticated student profile. The portal binds each device to one account, one linked student and a set of tools. It retains the login bearer in process memory for teacher membership checks and verifies the linked learner on every MCP request. Grants end at the earlier of login bearer expiry and two hours. In-memory storage limits deployment to one portal instance and restart requires fresh consent.

The portal creates an isolated downstream client for each permitted call. Emenda validates the product caller and a short-lived signed student assertion bound to the internal route and read purpose. Emenda owns the confirmed review filter, caller isolation and image access. Public and internal credentials have separate audiences.

See the [connection and verification contract](../../src/user_portal/docs/Integration/Mcp.md).
