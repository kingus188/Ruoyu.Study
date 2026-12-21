-- Run with psql -X -f in an isolated PostgreSQL database without portal_auth.
\set ON_ERROR_STOP on
BEGIN;
DO $guard$
BEGIN
    IF to_regnamespace('portal_auth') IS NOT NULL THEN
        RAISE EXCEPTION 'Use an isolated database with no portal_auth schema';
    END IF;
END
$guard$;

\ir ../../src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/Sessions/schema.sql
\ir ../../src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/Sessions/upgrade-issuer-lifetime.sql

-- Recreate the previous NOT NULL constraint with no default.
ALTER TABLE portal_auth.sessions ADD COLUMN absolute_until timestamptz NOT NULL;
INSERT INTO portal_auth.sessions
    (id,issuer,client,account,browser,context_key,revision,access_cipher,refresh_cipher,
     expires,renew_at,last_active,absolute_until,revoked)
SELECT gen_random_uuid(),'issuer','student','test',browser,browser,'v1','a','r',
       now()-interval '1 hour',now()-interval '2 hours',now()-interval '9 days',deadline,revoked
FROM (VALUES ('live',now()+interval '1 hour',false),
             ('expired',now(),false),
             ('logout',now()-interval '1 day',true)) AS legacy(browser,deadline,revoked);

\ir ../../src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/Sessions/upgrade-issuer-lifetime.sql
\ir ../../src/ruoyu.common/backend/Ruoyu.Study.PortalAuthBff.Shared/Sessions/upgrade-issuer-lifetime.sql

INSERT INTO portal_auth.sessions
    (id,issuer,client,account,browser,revision,access_cipher,refresh_cipher,expires,renew_at)
VALUES (gen_random_uuid(),'issuer','teacher','test','new','v1','a','r',now(),now());

DO $verify$
BEGIN
    IF (SELECT count(*) FROM portal_auth.sessions WHERE NOT revoked
        AND browser IN ('live','new') AND absolute_until='infinity' AND version=1) <> 2
        OR NOT EXISTS (SELECT FROM portal_auth.sessions WHERE browser='live' AND context_key='live')
        OR NOT EXISTS (SELECT FROM portal_auth.sessions WHERE browser='logout' AND revoked AND version=1)
        OR (SELECT count(*) FROM portal_auth.revocations) <> 1
        OR NOT EXISTS (SELECT FROM portal_auth.revocations r JOIN portal_auth.sessions s ON s.id=r.session_id
            WHERE s.browser='expired' AND s.revoked AND s.context_key IS NULL AND s.version=2) THEN
        RAISE EXCEPTION 'Portal lifetime migration failed';
    END IF;
END
$verify$;
ROLLBACK;
