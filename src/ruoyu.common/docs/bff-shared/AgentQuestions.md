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
