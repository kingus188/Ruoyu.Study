-- Run as the table owner before rolling out the new portal APIs.
-- One atomic statement. Retain the old column for mixed-version deployments.
DO $upgrade$
BEGIN
    IF EXISTS (SELECT FROM pg_attribute WHERE attrelid='portal_auth.sessions'::regclass
               AND attname='absolute_until' AND NOT attisdropped) THEN
        ALTER TABLE portal_auth.sessions ALTER COLUMN absolute_until SET DEFAULT 'infinity';

        -- Fence grants that already ended under the previous policy. Do not revive them.
        WITH ended AS (
            UPDATE portal_auth.sessions SET revoked=true, context_key=NULL, version=version+1
            WHERE NOT revoked AND absolute_until<=now()
            RETURNING issuer,client,id,refresh_cipher
        )
        INSERT INTO portal_auth.revocations(id,issuer,client,session_id,refresh_cipher)
            SELECT gen_random_uuid(),issuer,client,id,refresh_cipher FROM ended;

        UPDATE portal_auth.sessions SET absolute_until='infinity'
        WHERE NOT revoked AND isfinite(absolute_until);
    END IF;
END
$upgrade$;
