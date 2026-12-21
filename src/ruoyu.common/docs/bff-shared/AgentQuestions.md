# Agent questions

Both WebApi applications register the same server-only client. The existing IdentityService Authority must use HTTPS. Its AppId must match client_id in the source access token. The confidential AppSecret never goes to the browser. Supply OpenAgent settings separately for each portal.

```json
{
  "OpenAgent": {
    "Enabled": false, "Router": "https://agents.example.org", "AgentId": "guide",
    "Audience": "resource-west", "Tenant": "org", "Role": "member",
    "Accounts": [], "CallbackPeers": ["192.0.2.8"],
    "CertificatePath": "/run/secrets/portal.pfx", "MeshClientCertificate": false
  }
}
```

Inject ScopeSecret with at least 32 random characters and the PFX CertificatePassword at runtime. Keep ScopeSecret stable across replicas and releases. Rotation creates a new history boundary. Use MeshClientCertificate only if an authenticated egress sidecar actually supplies the certificate. Bind it to the same client ID at the resource gateway. Never forward the caller's client header. Accounts defaults to an empty list. Use exact account UUIDs for rollout. An explicit star enables all eligible accounts.

The identity provider can POST a user_id to the internal-only /api/agent-questions/roles endpoint. Restrict this route at the network edge to the identity provider and list its immediate peer in CallbackPeers. Block this path on the public load balancer. Set a distinct role per portal and bind each verified callback to the corresponding source in the issuer policy. Require current linked students for the learner role or active teaching membership and at least one subject for the staff role.

Signed-in clients use /api/agent-questions under the portal base path. GET enabled returns eligibility and teacher subjects. POST forget drops the cached grant for that access token. All other operations require studentId. Teacher calls also require the subject number. Only the BFF computes the partition. Supported routes include POST chat and chat/stream with message, optional conversationId and fileIds, GET conversations and conversations/search with optional skip and required keyword for search, GET or DELETE conversations/{id}, GET conversations/{id}/stream, POST conversations/{id}/cancel, POST files with one JPEG, PNG or PDF up to 10 MiB and GET files/{id}/download with conversationId. The browser sees conversation, content, done and error events. Reasoning and tool arguments are suppressed.

Cache entries are isolated by authority, application, destination, tenant, role, subject and an access-token digest. Entries last at most 60 seconds and never reach the token's expiry. Every call recomputes permissions. A role or membership denial clears the relevant cached grant. Streaming rechecks at the next line after each 15-second interval. Network interruption or expiry requires explicit recovery. Do not replay a question automatically.

## Optional browser workspaces

Set OpenAgent__ContextPeer to the private IP of the gateway dedicated to the Chat provider path. Leave it unset to disable publishing. At public ingress deny /api/agent-questions/contexts and all descendants for both portals. Pass only the existing __Host-browser-context marker on selection and forget. Route /api/v1/contexts/* to the Chat backend with its normal session cookies. Keep cache and stream buffering off. On the private HTTPS gateway restrict each provider root to the authenticated Chat peer, remove Authorization and Cookie, and map its /contexts subtree to the corresponding portal's /api/agent-questions/contexts. Set OPENAGENT_CHAT_CONTEXT_PROVIDER in Chat to those two comma-separated roots. Keep stable order across deployments.

POST selection takes studentId, optional subject and prefer. Only the normal bearer of this portal with an active browser generation can publish. Explicit sign-in, portal handoff and foreground selection can change the default. Token renewal and background synchronization keep the current default. A new login rotates the generation. A sibling portal can republish its still-valid credential for the same account. An explicit launch fragment carries an opaque identifier only. A chat tab remains pinned until its user follows a change or its authorization expires.

The portal uses a per-tab agent-source marker to recognize explicit sign-in and portal switches. If the marker cannot be stored or consumed, the portal continues without requesting a preferred workspace for that login. A failed selection request clears the previous Chat link. The next selection can publish again. Missing cross-tab notifications can delay synchronization. These optional features do not change how the portals verify credentials, store login state or revoke sessions.

The v1 provider correlates the verified OIDC issuer and subject with the generation digest. GET contexts returns authorized choices, preferred ID and selection time in Unix microseconds. GET contexts/{contextId} and POST contexts/{contextId}/activate require the matching X-Context-Revision, as do the chat, conversation and file routes under that prefix. The BFF restores a protected access token before normal JWT and membership checks, resolves the current student and teaching subject and executes the same question pipeline. In legacy mode no refresh credential is stored. Labels are for display only. The model receives the existing grade and subject allowlist.

The legacy bounded ephemeral grant store supports one instance per portal or sticky routing for both publishing and provider traffic. Expiry, process restart or cache eviction requires reopening the portal to republish. No history migration is required. Verify two portals and two tabs, explicit switching, attachment and history isolation, membership revocation, generation rotation, and personal chat with providers unavailable. Roll back by removing the Chat provider setting before disabling the portal option and gateway routes.

When [managed sessions](PortalAuthBff.md#managed-renewal-contract) are enabled, the portal BFF resolves and renews a protected server-side credential for a matching published browser generation. This keeps the revision stable across rotations and restarts. Public clients cannot use the private context headers to renew a grant.
