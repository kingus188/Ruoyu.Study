#!/bin/bash
# Idempotently verifies or provisions the Ruoyu applications that call SignaCore.
# Existing secrets are never recoverable from SignaCore, so they must come from the
# deployment secret store. New app creation requires ALLOW_APP_CREATION=true.

set -euo pipefail

IDENTITY_AUTHORITY="${IDENTITY_AUTHORITY:-https://identity.test.ruoyu.study}"
IDENTITY_AUTHORITY="${IDENTITY_AUTHORITY%/}"
IDENTITY_EXPECTED_ISSUER="${IDENTITY_EXPECTED_ISSUER:-$IDENTITY_AUTHORITY}"
IDENTITY_EXPECTED_AUDIENCE="${IDENTITY_EXPECTED_AUDIENCE:-QuantumZhou.microservices}"
ADMIN_USER="${SIGNACORE_ADMIN_USERNAME:-admin}"
: "${SIGNACORE_ADMIN_PASSWORD:?SIGNACORE_ADMIN_PASSWORD must be the administrator password created during SignaCore application setup}"

USER_CALLBACK_URL="${USER_CALLBACK_URL-}"
TEACHER_CALLBACK_URL="${TEACHER_CALLBACK_URL:?TEACHER_CALLBACK_URL is required}"
ASSISTANT_CALLBACK_URL="${ASSISTANT_CALLBACK_URL:?ASSISTANT_CALLBACK_URL is required}"
ADMIN_CALLBACK_URL="${ADMIN_CALLBACK_URL:?ADMIN_CALLBACK_URL is required}"

: "${USER_SMS_LOGIN_MODE:?Choose Disabled, ManualApproval or AutoProvision for USER_SMS_LOGIN_MODE}"
: "${TEACHER_SMS_LOGIN_MODE:?Choose Disabled, ManualApproval or AutoProvision for TEACHER_SMS_LOGIN_MODE}"
: "${ASSISTANT_SMS_LOGIN_MODE:?Choose Disabled, ManualApproval or AutoProvision for ASSISTANT_SMS_LOGIN_MODE}"

for key in USER TEACHER ASSISTANT; do
    mode_var="${key}_SMS_LOGIN_MODE"
    profile_var="${key}_SMS_PROFILE_KEY"
    mode="${!mode_var}"
    if [ "$mode" != "Disabled" ] && [ "$mode" != "ManualApproval" ] && [ "$mode" != "AutoProvision" ]; then
        echo "FAIL: $mode_var must be Disabled, ManualApproval or AutoProvision" >&2
        exit 1
    fi
    # Match SignaCore's .NET String.Trim whitespace set without changing key case.
    profile=$(python3 -c 'import sys; print(sys.argv[1].strip("\t\n\v\f\r \u0085\u00a0\u1680\u2000\u2001\u2002\u2003\u2004\u2005\u2006\u2007\u2008\u2009\u200a\u2028\u2029\u202f\u205f\u3000"))' "${!profile_var:-}")
    if [ "$mode" != "Disabled" ] && [ -z "$profile" ]; then
        echo "FAIL: $profile_var is required for an enabled SMS mode" >&2
        exit 1
    fi
    printf -v "$profile_var" '%s' "$profile"
done

# ADMIN audience convergence (IKJCMI). Shared (the default) keeps the historical five-app
# behavior; a PerApplication run additionally converges the interactive OIDC client
# configuration. Production ADMIN deployments register absolute HTTPS Redirect URIs;
# SignaCore 0.1.16+ additionally accepts exact http URIs (isolated test networks only,
# e.g. the Lexarbor callbacks below).
ADMIN_AUDIENCE_MODE="${ADMIN_AUDIENCE_MODE:-Shared}"
ADMIN_REDIRECT_URIS="${ADMIN_REDIRECT_URIS-}"
ADMIN_POST_LOGOUT_URIS="${ADMIN_POST_LOGOUT_URIS-}"

# Lexarbor (external repository, IKKT4R) always runs PerApplication with a Confidential
# authorization-code client; its exact callbacks are required inputs. On the test machine
# the private-HTTP callbacks (http://<host>:5008/admin/auth/callback and
# .../admin/auth/logout/return) are registered as-is: SignaCore 0.1.16+ treats http and
# https redirect URIs as equal inputs in every environment. Production must register
# HTTPS callbacks instead (see docs/deploy-test/README.md).
LEXARBOR_REDIRECT_URIS="${LEXARBOR_REDIRECT_URIS:?LEXARBOR_REDIRECT_URIS is required (e.g. 'http://<test-host>:5008/admin/auth/callback')}"
LEXARBOR_POST_LOGOUT_URIS="${LEXARBOR_POST_LOGOUT_URIS-}"

# User Portal administration console (ADR-0030): its own Confidential code-flow client with a
# per-application audience, registered exactly like Lexarbor. Optional until the console is
# deployed: without USER_CONSOLE_REDIRECT_URIS the app is neither verified nor created and the
# console answers that sign-in is unavailable.
USER_CONSOLE_REDIRECT_URIS="${USER_CONSOLE_REDIRECT_URIS-}"
USER_CONSOLE_POST_LOGOUT_URIS="${USER_CONSOLE_POST_LOGOUT_URIS-}"
IDENTITY_APP_ID_USER_CONSOLE="${IDENTITY_APP_ID_USER_CONSOLE-}"
IDENTITY_APP_SECRET_USER_CONSOLE="${IDENTITY_APP_SECRET_USER_CONSOLE-}"
# Teacher Portal administration console, the same way; its callback is under /teacher.
TEACHER_CONSOLE_REDIRECT_URIS="${TEACHER_CONSOLE_REDIRECT_URIS-}"
TEACHER_CONSOLE_POST_LOGOUT_URIS="${TEACHER_CONSOLE_POST_LOGOUT_URIS-}"
IDENTITY_APP_ID_TEACHER_CONSOLE="${IDENTITY_APP_ID_TEACHER_CONSOLE-}"
IDENTITY_APP_SECRET_TEACHER_CONSOLE="${IDENTITY_APP_SECRET_TEACHER_CONSOLE-}"
# Assistant Portal administration console, the same way; its callback is under /assistant.
ASSISTANT_CONSOLE_REDIRECT_URIS="${ASSISTANT_CONSOLE_REDIRECT_URIS-}"
ASSISTANT_CONSOLE_POST_LOGOUT_URIS="${ASSISTANT_CONSOLE_POST_LOGOUT_URIS-}"
IDENTITY_APP_ID_ASSISTANT_CONSOLE="${IDENTITY_APP_ID_ASSISTANT_CONSOLE-}"
IDENTITY_APP_SECRET_ASSISTANT_CONSOLE="${IDENTITY_APP_SECRET_ASSISTANT_CONSOLE-}"

if [ "$ADMIN_AUDIENCE_MODE" != "Shared" ] && [ "$ADMIN_AUDIENCE_MODE" != "PerApplication" ]; then
    echo "FAIL: ADMIN_AUDIENCE_MODE must be Shared or PerApplication" >&2
    exit 1
fi
if [ "$ADMIN_AUDIENCE_MODE" = "PerApplication" ] \
    && [ -z "$(printf '%s' "$ADMIN_REDIRECT_URIS" | tr -d '[:space:]')" ]; then
    echo "FAIL: ADMIN_REDIRECT_URIS is required when ADMIN_AUDIENCE_MODE=PerApplication" >&2
    exit 1
fi
if [ "$ADMIN_AUDIENCE_MODE" = "Shared" ] \
    && { [ -n "$(printf '%s' "$ADMIN_REDIRECT_URIS" | tr -d '[:space:]')" ] \
      || [ -n "$(printf '%s' "$ADMIN_POST_LOGOUT_URIS" | tr -d '[:space:]')" ]; }; then
    echo "FAIL: ADMIN_REDIRECT_URIS/ADMIN_POST_LOGOUT_URIS are PerApplication inputs; unset them for a Shared run" >&2
    exit 1
fi

if [ "${ALLOW_APP_CREATION:-false}" = "true" ]; then
    : "${PORTAL_CREDS_FILE:?PORTAL_CREDS_FILE must be a protected handoff path when rotating credentials}"
fi
CREDS_FILE="${PORTAL_CREDS_FILE:-${TMPDIR:-/tmp}/portal-creds.sh}"
# Protect every temporary response (including newly issued application secrets) from
# the start. The management bearer remains in memory, never in these files or argv.
umask 077
SESSION_DIR=$(mktemp -d "${TMPDIR:-/tmp}/signacore-register.XXXXXXXX")
HEADERS_FILE="$SESSION_DIR/app-headers.txt"
OIDC_FILE="$SESSION_DIR/oidc.json"
OIDC_PLAN_FILE="$SESSION_DIR/oidc-plan.json"
ADMIN_BODY_FILE="$SESSION_DIR/admin-body.txt"
APPS_FILE="$SESSION_DIR/apps.json"
SETTINGS_FILE="$SESSION_DIR/settings.json"
ADMIN_BEARER=''
GUARD_HEADER='X-ServiceMantle-Request: 1'

admin_curl() {
    # curl reads the header from an anonymous pipe: no bearer in process arguments,
    # persistent files, URLs, or logs. All callers use the same Identity authority.
    curl -H @<(printf 'Authorization: Bearer %s\n' "$ADMIN_BEARER") "$@"
}

cleanup() {
    local status=$?
    if [ -n "$ADMIN_BEARER" ]; then
        if ! admin_curl -fsS --max-time 10 -X POST \
            "$IDENTITY_AUTHORITY/api/admin/session/bearer/logout" \
            -H "$GUARD_HEADER" >/dev/null 2>&1; then
            echo "WARN: SignaCore management session revocation failed; local bearer discarded" >&2
        fi
    fi
    unset ADMIN_BEARER
    rm -rf -- "$SESSION_DIR"
    exit "$status"
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

mask_id() {
    local value="$1"
    if [ "${#value}" -le 8 ]; then
        printf '%s' '********'
    else
        printf '%s...%s' "${value:0:4}" "${value: -4}"
    fi
}

echo "Waiting for SignaCore discovery at $IDENTITY_AUTHORITY ..."
for attempt in $(seq 1 60); do
    if curl -fsS --max-time 3 "$IDENTITY_AUTHORITY/.well-known/openid-configuration" >/dev/null 2>&1; then
        break
    fi
    [ "$attempt" -eq 60 ] && { echo "FAIL: SignaCore not ready" >&2; exit 1; }
    sleep 2
done

login_response=$(printf '%s' "$SIGNACORE_ADMIN_PASSWORD" | python3 -c 'import json,sys; print(json.dumps({"username":sys.argv[1],"password":sys.stdin.read()}))' "$ADMIN_USER" \
    | curl -fsS --max-time 15 -X POST "$IDENTITY_AUTHORITY/api/admin/session/bearer/login" \
        -H 'Content-Type: application/json' -H "$GUARD_HEADER" --data-binary @-)
ADMIN_BEARER=$(printf '%s' "$login_response" | python3 -c '
import json, re, sys
try:
    result = json.load(sys.stdin)
    token = result.get("accessToken")
    if result.get("tokenType") != "Bearer" or not isinstance(token, str) or not re.fullmatch(r"scm1\.[A-Za-z0-9_-]{43}", token):
        raise ValueError()
except (ValueError, AttributeError):
    raise SystemExit("FAIL: SignaCore returned an invalid management bearer response")
print(token)
')
unset login_response
admin_curl -fsS "$IDENTITY_AUTHORITY/management/v1/settings" > "$SETTINGS_FILE"
python3 - "$SETTINGS_FILE" "$IDENTITY_EXPECTED_ISSUER" "$IDENTITY_EXPECTED_AUDIENCE" <<'PY'
import json, sys

payload = json.load(open(sys.argv[1], encoding="utf-8"))
values = {item["key"]: item.get("value") for item in payload.get("values", [])}
expected = {
    "jwt.issuer": sys.argv[2],
    "jwt.audience": sys.argv[3],
}
errors = [
    f"{key}={values.get(key)!r}, expected {value!r}"
    for key, value in expected.items()
    if values.get(key) != value
]
if errors:
    raise SystemExit(
        "SignaCore database-backed identity settings do not match Ruoyu trust configuration: "
        + "; ".join(errors)
    )
PY
admin_curl -fsS "$IDENTITY_AUTHORITY/api/admin/apps" > "$APPS_FILE"

# One admin write with diagnosable failures: SignaCore rejects invalid OIDC input with a
# JSON message in the response body, which curl -f would swallow.
admin_write() {
    local method="$1"
    local url="$2"
    local payload="${3:-}"
    local status
    if [ -n "$payload" ]; then
        status=$(admin_curl -sS -o "$ADMIN_BODY_FILE" -w '%{http_code}' \
            -X "$method" "$url" \
            -H 'Content-Type: application/json' -H "$GUARD_HEADER" \
            --data "$payload") || return 1
    else
        status=$(admin_curl -sS -o "$ADMIN_BODY_FILE" -w '%{http_code}' \
            -X "$method" "$url" -H "$GUARD_HEADER") || return 1
    fi
    if [ "$status" -ge 200 ] && [ "$status" -lt 300 ]; then
        return 0
    fi
    echo "FAIL: $method $url returned HTTP $status: $(tr '\n' ' ' < "$ADMIN_BODY_FILE" | cut -c1-400)" >&2
    return 1
}

# Converges an application onto a PerApplication audience with the Confidential
# authorization-code client (openid+profile, no refresh token, unbounded session age).
# Generalized from the ADMIN convergence (IKJCMI); the display name only labels the
# script output. The order is fixed so every intermediate state stays policy-valid:
#   1. POST missing Redirect URIs, then missing PostLogout URIs, while the code flow is off;
#   2. PUT audience-mode PerApplication;
#   3. PUT oidc-policy enabling the code flow;
#   4. DELETE surplus registrations by their stable registration ids. The code flow is on
#      here and SignaCore rejects removing the last Redirect URI, which the never-empty
#      target set with adds before deletes cannot trigger.
# A URI SignaCore refuses (localhost, over-long, ...) fails the run at step 1,
# before the audience flips, so an interrupted run leaves no half-switched application;
# rerunning the script converges it. SignaCore stores canonical values and answers a
# re-POST of an already registered value with 400, so the diff is computed client-side on
# the same canonical form (lowercase scheme/host, default port dropped, empty path as "/").
# Rollback note (IKJCMI): a later Shared run only flips the audience back; the URI and
# policy registrations stay. While the audience is Shared with the code flow still on,
# SignaCore freezes URI additions and removals with 400; the escape hatches are restoring
# PerApplication or first disabling the code flow via an oidc-policy PUT.
converge_oidc() {
    local display_name="$1"
    local app_id="$2"
    local redirect_uris="$3"
    local post_logout_uris="$4"

    admin_curl -fsS "$IDENTITY_AUTHORITY/api/admin/apps/$app_id/oidc" > "$OIDC_FILE"
    python3 - "$OIDC_FILE" "$redirect_uris" "$post_logout_uris" > "$OIDC_PLAN_FILE" <<'PY'
import json, sys

oidc = json.load(open(sys.argv[1], encoding="utf-8"))

def canonical(uri):
    scheme, separator, rest = uri.partition("://")
    if not separator:
        raise SystemExit(f"FAIL: not an absolute http(s) redirect URI: {uri}")
    scheme = scheme.lower()
    authority_end = len(rest)
    for index, character in enumerate(rest):
        if character in "/?":
            authority_end = index
            break
    authority = rest[:authority_end]
    remainder = rest[authority_end:]
    if authority.startswith("["):
        close = authority.find("]")
        if close < 0:
            raise SystemExit(f"FAIL: unmatched address bracket in redirect URI: {uri}")
        host = authority[:close + 1]
        suffix = authority[close + 1:]
        port = suffix[1:] if suffix.startswith(":") else None
    elif ":" in authority:
        host, port = authority.rsplit(":", 1)
    else:
        host, port = authority, None
    host = host.lower()
    include_port = port is not None and not (
        (scheme == "https" and port == "443") or (scheme == "http" and port == "80"))
    if remainder == "":
        remainder = "/"
    elif remainder.startswith("?"):
        remainder = "/" + remainder
    return scheme + "://" + host + (f":{port}" if include_port else "") + remainder

def canonical_targets(values, label):
    targets = []
    for value in values:
        target = canonical(value)
        if target in targets:
            raise SystemExit(f"FAIL: duplicate canonical {label} URI in input: {target}")
        targets.append(target)
    return targets

redirect_targets = canonical_targets(sys.argv[2].split(), "redirect")
post_logout_targets = canonical_targets(sys.argv[3].split(), "post-logout")

current_redirect = {item["uri"]: item["id"] for item in oidc.get("redirectUris", [])}
current_post_logout = {item["uri"]: item["id"] for item in oidc.get("postLogoutRedirectUris", [])}

print(json.dumps({
    "redirectTargets": redirect_targets,
    "postLogoutTargets": post_logout_targets,
    "redirectAdd": [value for value in redirect_targets if value not in current_redirect],
    "postLogoutAdd": [value for value in post_logout_targets if value not in current_post_logout],
    "deleteIds":
        [current_redirect[value] for value in current_redirect if value not in redirect_targets]
        + [current_post_logout[value] for value in current_post_logout
           if value not in post_logout_targets],
}))
PY

    local add_redirect add_post_logout delete_ids
    add_redirect=$(python3 -c 'import json,sys; print(" ".join(json.load(open(sys.argv[1]))["redirectAdd"]))' "$OIDC_PLAN_FILE")
    add_post_logout=$(python3 -c 'import json,sys; print(" ".join(json.load(open(sys.argv[1]))["postLogoutAdd"]))' "$OIDC_PLAN_FILE")
    delete_ids=$(python3 -c 'import json,sys; print(" ".join(json.load(open(sys.argv[1]))["deleteIds"]))' "$OIDC_PLAN_FILE")

    if [ -n "$(printf '%s' "$add_redirect" | tr -d '[:space:]')" ]; then
        admin_write POST "$IDENTITY_AUTHORITY/api/admin/apps/$app_id/oidc/redirect-uris" \
            "$(python3 -c 'import json,sys; print(json.dumps({"kind":"Redirect","uris":sys.argv[1].split()}))' "$add_redirect")"
        echo "  registered $(printf '%s' "$add_redirect" | wc -w | tr -d ' ') redirect URI(s) for $display_name"
    fi
    if [ -n "$(printf '%s' "$add_post_logout" | tr -d '[:space:]')" ]; then
        admin_write POST "$IDENTITY_AUTHORITY/api/admin/apps/$app_id/oidc/redirect-uris" \
            "$(python3 -c 'import json,sys; print(json.dumps({"kind":"PostLogout","uris":sys.argv[1].split()}))' "$add_post_logout")"
        echo "  registered $(printf '%s' "$add_post_logout" | wc -w | tr -d ' ') post-logout URI(s) for $display_name"
    fi

    admin_write PUT "$IDENTITY_AUTHORITY/api/admin/apps/$app_id/audience-mode" '{"mode":"PerApplication"}'
    admin_write PUT "$IDENTITY_AUTHORITY/api/admin/apps/$app_id/oidc-policy" \
        '{"clientType":"Confidential","allowAuthorizationCode":true,"allowedScopes":["openid","profile"],"allowRefreshToken":false,"identitySessionMaxAgeSeconds":null}'

    for registration_id in $delete_ids; do
        admin_write DELETE "$IDENTITY_AUTHORITY/api/admin/apps/$app_id/oidc/redirect-uris/$registration_id"
        echo "  removed surplus OIDC registration $registration_id for $display_name"
    done

    admin_curl -fsS "$IDENTITY_AUTHORITY/api/admin/apps/$app_id/oidc" > "$OIDC_FILE"
    python3 - "$OIDC_FILE" "$OIDC_PLAN_FILE" "$display_name" <<'PY'
import json, sys

oidc = json.load(open(sys.argv[1], encoding="utf-8"))
plan = json.load(open(sys.argv[2], encoding="utf-8"))
errors = []
if oidc.get("audienceMode") != "PerApplication":
    errors.append(f"audienceMode={oidc.get('audienceMode')!r}, expected 'PerApplication'")
if oidc.get("clientType") != "Confidential":
    errors.append(f"clientType={oidc.get('clientType')!r}, expected 'Confidential'")
if oidc.get("allowAuthorizationCode") is not True:
    errors.append("allowAuthorizationCode is not enabled")
if oidc.get("allowRefreshToken") is not False:
    errors.append("allowRefreshToken is not disabled")
redirect = sorted(item["uri"] for item in oidc.get("redirectUris", []))
post_logout = sorted(item["uri"] for item in oidc.get("postLogoutRedirectUris", []))
if redirect != sorted(plan["redirectTargets"]):
    errors.append(f"redirect URIs {redirect} != {sorted(plan['redirectTargets'])}")
if post_logout != sorted(plan["postLogoutTargets"]):
    errors.append(f"post-logout URIs {post_logout} != {sorted(plan['postLogoutTargets'])}")
if errors:
    raise SystemExit(f"FAIL: {sys.argv[3]} OIDC state did not converge: " + "; ".join(errors))
print(f"  {sys.argv[3]} OIDC converged: audience=PerApplication, code flow on, "
      f"{len(redirect)} redirect URI(s), {len(post_logout)} post-logout URI(s)")
PY
}

ensure_app() {
    local key="$1"
    local app_name="$2"
    local callback_url="$3"
    local sms_mode="$4"
    local sms_profile="$5"
    local audience_mode="${6:-Shared}"
    local audience_redirect_uris="${7:-}"
    local audience_post_logout_uris="${8:-}"
    local id_var="IDENTITY_APP_ID_${key}"
    local secret_var="IDENTITY_APP_SECRET_${key}"
    local configured_id="${!id_var:-}"
    local configured_secret="${!secret_var:-}"

    local app_id
    app_id=$(python3 - "$APPS_FILE" "$app_name" "$configured_id" <<'PY'
import json, sys
items = json.load(open(sys.argv[1], encoding="utf-8"))
name, configured = sys.argv[2], sys.argv[3]
name_matches = [item for item in items if item.get("appName") == name]
if len(name_matches) > 1:
    raise SystemExit(f"duplicate application records for {name}")
if configured:
    id_matches = [item for item in items if item.get("appId") == configured]
    if len(id_matches) > 1:
        raise SystemExit(f"duplicate AppId records for {name}")
    if id_matches and id_matches[0].get("appName") != name:
        raise SystemExit(f"configured AppId belongs to a different application: {name}")
    if name_matches and name_matches[0].get("appId") != configured:
        raise SystemExit(f"configured AppId does not match existing named application: {name}")
    if not id_matches:
        raise SystemExit(f"configured AppId was not found in SignaCore: {name}")
    print(configured)
else:
    print(name_matches[0].get("appId", "") if name_matches else "")
PY
    )

    if [ -z "$app_id" ]; then
        if [ "${ALLOW_APP_CREATION:-false}" != "true" ]; then
            echo "FAIL: $app_name is missing; set ALLOW_APP_CREATION=true for an explicit credential rotation" >&2
            return 1
        fi
        create_payload=$(python3 -c 'import json,sys; print(json.dumps({"appName":sys.argv[1],"callbackUrl":sys.argv[2] or None,"ttlSeconds":-1,"clientType":"Confidential"}))' "$app_name" "$callback_url")
        create_response=$(admin_curl -fsS -X POST "$IDENTITY_AUTHORITY/api/admin/apps" \
            -H 'Content-Type: application/json' -H "$GUARD_HEADER" --data "$create_payload")
        app_id=$(printf '%s' "$create_response" | python3 -c 'import json,sys; print(json.load(sys.stdin)["appId"])')
        configured_secret=$(printf '%s' "$create_response" | python3 -c 'import json,sys; print(json.load(sys.stdin)["appSecret"])')
        echo "  created $app_name ($(mask_id "$app_id")); update the deployment secret store before reusing this environment"
    elif [ -z "$configured_secret" ]; then
        echo "FAIL: secret for existing $app_name is absent; explicitly rotate it in SignaCore and update the deployment secret store" >&2
        return 1
    fi

    if [ -n "$configured_id" ] && [ "$configured_id" != "$app_id" ]; then
        echo "FAIL: configured AppId for $app_name does not match SignaCore" >&2
        return 1
    fi

    callback_payload=$(python3 -c 'import json,sys; print(json.dumps({"callbackUrl":sys.argv[1] or None,"ttlSeconds":-1,"isActive":True}))' "$callback_url")
    admin_curl -fsS -X PUT "$IDENTITY_AUTHORITY/api/admin/apps/$app_id/callback" \
        -H 'Content-Type: application/json' -H "$GUARD_HEADER" --data "$callback_payload" >/dev/null

    # Only these three callers own Portal SMS-policy convergence. Other applications
    # keep their existing callback/audience/OIDC behavior, including Disabled callers.
    if [ "$key" = "USER" ] || [ "$key" = "TEACHER" ] || [ "$key" = "ASSISTANT" ]; then
        sms_payload=$(python3 -c 'import json,sys; print(json.dumps({"mode":sys.argv[1],"profileKey":sys.argv[2] or None}))' "$sms_mode" "$sms_profile")
        admin_curl -fsS -X PUT "$IDENTITY_AUTHORITY/api/admin/apps/$app_id/sms-policy" \
            -H 'Content-Type: application/json' -H "$GUARD_HEADER" --data "$sms_payload" >/dev/null
        admin_curl -fsS "$IDENTITY_AUTHORITY/api/admin/apps" > "$APPS_FILE"
        python3 - "$APPS_FILE" "$app_id" "$sms_mode" "$sms_profile" <<'PY'
import json, sys

def unique_object(pairs):
    item = {}
    for key, value in pairs:
        if key in item:
            raise ValueError()
        item[key] = value
    return item

try:
    with open(sys.argv[1], encoding="utf-8") as response:
        items = json.load(response, object_pairs_hook=unique_object)
    if not isinstance(items, list) or any(not isinstance(item, dict) for item in items):
        raise ValueError()
except (ValueError, OSError):
    raise SystemExit("FAIL: SMS policy readback is not a valid application array")
matches = [item for item in items if item.get("appId") == sys.argv[2]]
if len(matches) != 1:
    raise SystemExit("FAIL: SMS policy readback must contain exactly one matching application")
item = matches[0]
if not isinstance(item.get("smsLoginMode"), str) or item["smsLoginMode"] != sys.argv[3]:
    raise SystemExit("FAIL: SMS policy readback mode did not converge")
expected_profile = sys.argv[4] or None
if "smsProfileKey" not in item or item["smsProfileKey"] != expected_profile:
    raise SystemExit("FAIL: SMS policy readback profile did not converge")
PY
    fi
    if [ "$audience_mode" = "PerApplication" ]; then
        converge_oidc "$app_name" "$app_id" "$audience_redirect_uris" "$audience_post_logout_uris"
    else
        admin_curl -fsS -X PUT "$IDENTITY_AUTHORITY/api/admin/apps/$app_id/audience-mode" \
            -H 'Content-Type: application/json' -H "$GUARD_HEADER" --data '{"mode":"Shared"}' >/dev/null
    fi

    # An empty batch is read-only and proves that the deployment-held secret
    # still matches this active App registration without logging either value.
    umask 077
    printf 'X-Admin-AppId: %s\nX-Admin-AppSecret: %s\n' \
        "$app_id" "$configured_secret" > "$HEADERS_FILE"
    curl -fsS -X POST "$IDENTITY_AUTHORITY/api/gateway/users/batch" \
        -H 'Content-Type: application/json' \
        -H "@$HEADERS_FILE" \
        --data '[]' >/dev/null

    printf -v "$id_var" '%s' "$app_id"
    printf -v "$secret_var" '%s' "$configured_secret"
    export "$id_var" "$secret_var"
    echo "  verified $app_name ($(mask_id "$app_id")), SMS=$sms_mode, Audience=$audience_mode"
}

ensure_app USER "User Portal" "$USER_CALLBACK_URL" "$USER_SMS_LOGIN_MODE" "$USER_SMS_PROFILE_KEY"
ensure_app TEACHER "Teacher Portal" "$TEACHER_CALLBACK_URL" "$TEACHER_SMS_LOGIN_MODE" "$TEACHER_SMS_PROFILE_KEY"
ensure_app ASSISTANT "Assistant Portal" "$ASSISTANT_CALLBACK_URL" "$ASSISTANT_SMS_LOGIN_MODE" "$ASSISTANT_SMS_PROFILE_KEY"
ensure_app ADMIN "Admin Portal" "$ADMIN_CALLBACK_URL" "Disabled" "" \
    "$ADMIN_AUDIENCE_MODE" "$ADMIN_REDIRECT_URIS" "$ADMIN_POST_LOGOUT_URIS"
# DocLibrary 已随 ADR-0012 迁出为外部仓库 Doctheca，但测试环境仍部署它并经 SignaCore
# 管理员 OIDC 登录；本脚本按 Ruoyu.Admin 先例继续为其注册/校验 SignaCore 应用。
# 凭据变量键仍为 IDENTITY_APP_ID_DOCLIBRARY / _SECRET_DOCLIBRARY，应用改名与凭据轮换
# 属独立的运维迁移任务，不随本次代码迁出执行。
ensure_app DOCLIBRARY "DocLibrary" "" "Disabled" ""
# Lexarbor（IKKT4R）：外部仓库，测试环境作为外部依赖重新部署；管理端经 SignaCore
# 托管登录（Confidential Code 客户端、PerApplication 受众、精确回调，Lexarbor
# Deployment.md "Connecting to SignaCore"）。不配置应用级 callback、禁用短信；
# 凭据写入同一 0600 交接文件，交由 rebuild-and-test.sh 注入容器环境。
ensure_app LEXARBOR "Lexarbor" "" "Disabled" "" \
    "PerApplication" "$LEXARBOR_REDIRECT_URIS" "$LEXARBOR_POST_LOGOUT_URIS"
if [ -n "$(printf '%s' "$USER_CONSOLE_REDIRECT_URIS" | tr -d '[:space:]')" ]; then
    ensure_app USER_CONSOLE "User Portal Console" "" "Disabled" "" \
        "PerApplication" "$USER_CONSOLE_REDIRECT_URIS" "$USER_CONSOLE_POST_LOGOUT_URIS"
else
    # Never hand off console credentials that were not verified here: the deployment caller
    # passes an empty client, and the console reports that sign-in is unavailable.
    IDENTITY_APP_ID_USER_CONSOLE=""
    IDENTITY_APP_SECRET_USER_CONSOLE=""
    echo "  skipped User Portal Console (USER_CONSOLE_REDIRECT_URIS is not set)"
fi
if [ -n "$(printf '%s' "$TEACHER_CONSOLE_REDIRECT_URIS" | tr -d '[:space:]')" ]; then
    ensure_app TEACHER_CONSOLE "Teacher Portal Console" "" "Disabled" "" \
        "PerApplication" "$TEACHER_CONSOLE_REDIRECT_URIS" "$TEACHER_CONSOLE_POST_LOGOUT_URIS"
else
    IDENTITY_APP_ID_TEACHER_CONSOLE=""
    IDENTITY_APP_SECRET_TEACHER_CONSOLE=""
    echo "  skipped Teacher Portal Console (TEACHER_CONSOLE_REDIRECT_URIS is not set)"
fi
if [ -n "$(printf '%s' "$ASSISTANT_CONSOLE_REDIRECT_URIS" | tr -d '[:space:]')" ]; then
    ensure_app ASSISTANT_CONSOLE "Assistant Portal Console" "" "Disabled" "" \
        "PerApplication" "$ASSISTANT_CONSOLE_REDIRECT_URIS" "$ASSISTANT_CONSOLE_POST_LOGOUT_URIS"
else
    IDENTITY_APP_ID_ASSISTANT_CONSOLE=""
    IDENTITY_APP_SECRET_ASSISTANT_CONSOLE=""
    echo "  skipped Assistant Portal Console (ASSISTANT_CONSOLE_REDIRECT_URIS is not set)"
fi

umask 077
{
    echo "# Generated by register-apps.sh; contains deployment secrets."
    for key in USER TEACHER ASSISTANT ADMIN DOCLIBRARY LEXARBOR USER_CONSOLE TEACHER_CONSOLE ASSISTANT_CONSOLE; do
        id_var="IDENTITY_APP_ID_${key}"
        secret_var="IDENTITY_APP_SECRET_${key}"
        printf 'export %s=%q\n' "$id_var" "${!id_var}"
        printf 'export %s=%q\n' "$secret_var" "${!secret_var}"
    done
} > "$CREDS_FILE"
chmod 600 "$CREDS_FILE"
echo "Application credential handoff written with mode 0600"
