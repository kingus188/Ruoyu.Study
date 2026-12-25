# Ruoyu MCP

Send a trusted agent the public HTTPS URL at /mcp/setup.html and ask it to install Ruoyu MCP. The HTML contains the complete pairing protocol without JavaScript or sign-in. Send the code and the absolute /mcp/authorize URL to the user, who signs in and approves there. Never put codes in URLs.

For WorkBuddy, verify /mcp/install.py against the SHA-256 on the setup page, then run it with Python 3.9+ using the trusted HTTPS origin. Update the published hash whenever the script changes. The script stores a permanent plaintext bearer in the private user profile ~/.workbuddy/mcp.json, preserves other servers, checks for concurrent edits and verifies tool discovery. Reload WorkBuddy and confirm the tools are visible in a fresh session. Other clients use their native credential stores.

Filter Portal API logs by Ruoyu MCP for device, approve, token, initialize, tools/list and transport events. Only the allowlisted stage, HTTP status and presence of Origin are recorded. A transport status indicates HTTP delivery. The installer also checks JSON-RPC results.

Configure one native Streamable HTTP server named **ruoyu** at `https://<user-portal-host>/mcp`. Sign in to the student portal, open **我的 → 智能助手授权 · MCP** and open the setup link and send its prompt to a trusted agent. Enter only a code from a pairing you initiated. Choose one linked student and the tools to allow. Revoke an approval from the same panel, including before redemption.

Teachers can open `/mcp/authorize` and manage read-only grants for students linked to their own account even when student portal access is disabled. In that case the page loads only `id` and `name` through authenticated `GET /api/mcp/students`. An empty list still allows revocation. A failed mapping lookup returns 503. Approval and tool calls independently verify the account link. Removing the link blocks the next call. Changing the student portal switch alone does not revoke an MCP grant.

## Device protocol

1. The agent sends an empty POST to /api/mcp/device. Display the 12-character code and keep the device secret private. Pending requests expire after five minutes.
2. The signed-in browser posts code, studentId and tools to /api/mcp/approve. The portal checks current student access. The account can list its approvals with GET /api/mcp/grants and revoke by DELETE /api/mcp/grants/{id}.
3. Every five seconds POST a JSON object containing code and device to /api/mcp/token. Continue on 202. On 200 store the single-use redemption result's token securely as the MCP Bearer credential. Stop on any other response. Keep the endpoint on the original HTTPS origin. Never log credentials or message bodies.
4. Initialize /mcp and list tools. The server enforces the same permissions on invocation. Unknown or revoked grants return 401. Browser Origin headers are rejected on the native client routes. MCP requests are limited to 64 KiB.

| Emenda tool | Input | Result |
| --- | --- | --- |
| mistake_summary | none | Confirmed counts by subject and grade |
| list_mistakes | page (default 1), optional subject and grade | One page of confirmed mistakes |
| get_mistake | id (GUID) | Detail and image count |
| get_mistake_image | id (GUID), index (default 0) | Original image content block |

After redemption the grant has no time limit. Browser logout, login expiry and service restarts leave it active. The approval, redemption and listing responses omit expires. Every MCP request checks the current student link and Teacher Portal membership. The User Portal signs the account, optional phone and timestamp for POST /api/auth/mcp-membership with the existing shared MistakeService:ApiKey. The Teacher Portal accepts signatures within 60 seconds. Membership lookup failure blocks access.

The portal ingress rate-limits new device requests to 12 per minute per source IP with a burst of six. The profile identifies approvals by learner and the last four characters of the pairing code.

## Activation

Use a single User Portal instance with the [existing EmendaService configuration](../../../ruoyu.common/docs/bff-shared/EmendaExtraction.md), including Enabled, trusted internal BaseUrl, caller API key and student assertion signing settings. Deploy the Teacher Portal API first and use the same existing MISTAKE_API_KEY on both portals. The User Portal start script mounts the persistent ruoyu-user-mcp volume at /app/mcp-data. Keep this volume private and specific to the environment. It holds token digests and approval metadata including the account, phone when present, learner and tools. Restoring an older copy also restores subsequently revoked grants. Pending codes live in memory. Users with legacy in-memory grants must pair once after upgrade.

Enable EMENDA_MCP_GATEWAY_ONLY=true on the matching Emenda build with the corresponding assertion trust. Clear standalone pairing settings. The startup script binds all Emenda HTTP traffic to loopback by default. Set EMENDA_MCP_PRIVATE_BIND to a reachable private host address for container clients. Keep Emenda behind a trusted network or internal TLS. Remove any direct public proxy to Emenda. The portal sends the product key and a 60-second assertion for purpose mcp-read on POST /api/mcp. Existing standalone MCP users must pair again.

Run `dotnet test src/user_portal/backend/Tests/WebApi.Tests.csproj -c Release --filter FullyQualifiedName~McpGatewayTests`. Verify with two synthetic student accounts, disjoint tools, image access, ownership removal and revocation. Confirm direct Emenda setup and MCP requests fail and existing private consumers remain reachable.

[ADR-0049](../../../../docs/adr/0049-portal-mcp.md)
