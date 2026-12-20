-- Apply once with a migration account. Only the two trusted portal BFFs need DML.
CREATE SCHEMA IF NOT EXISTS portal_auth;
CREATE TABLE IF NOT EXISTS portal_auth.sessions (
 id uuid PRIMARY KEY,
 issuer text NOT NULL,
 client text NOT NULL,
 account text NOT NULL,
 browser text NOT NULL,
 context_key text,
 revision text NOT NULL,
 preferred text,
 selected_at bigint NOT NULL DEFAULT 0,
 access_cipher bytea NOT NULL,
 refresh_cipher bytea NOT NULL,
 expires timestamptz NOT NULL,
 renew_at timestamptz NOT NULL,
 absolute_until timestamptz NOT NULL,
 version bigint NOT NULL DEFAULT 1,
 refreshing_at timestamptz,
 revoked boolean NOT NULL DEFAULT false,
 last_active timestamptz NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX IF NOT EXISTS portal_browser ON portal_auth.sessions(issuer,browser,client) WHERE NOT revoked;
CREATE UNIQUE INDEX IF NOT EXISTS portal_context ON portal_auth.sessions(issuer,client,context_key) WHERE NOT revoked;
CREATE TABLE IF NOT EXISTS portal_auth.issued (
 digest text PRIMARY KEY, session_id uuid NOT NULL REFERENCES portal_auth.sessions ON DELETE CASCADE,
 expires timestamptz NOT NULL
);
CREATE INDEX IF NOT EXISTS portal_issued_session ON portal_auth.issued(session_id);
CREATE TABLE IF NOT EXISTS portal_auth.revocations (
 id uuid PRIMARY KEY, issuer text NOT NULL, client text NOT NULL, session_id uuid NOT NULL,
 refresh_cipher bytea NOT NULL, retry_at timestamptz NOT NULL DEFAULT now(),
 created_at timestamptz NOT NULL DEFAULT now()
);
