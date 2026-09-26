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

: "${USER_SMS_LOGIN_MODE:?Choose ManualApproval or AutoProvision for USER_SMS_LOGIN_MODE}"
: "${TEACHER_SMS_LOGIN_MODE:?Choose ManualApproval or AutoProvision for TEACHER_SMS_LOGIN_MODE}"
: "${ASSISTANT_SMS_LOGIN_MODE:?Choose ManualApproval or AutoProvision for ASSISTANT_SMS_LOGIN_MODE}"
: "${USER_SMS_PROFILE_KEY:?USER_SMS_PROFILE_KEY is required}"
: "${TEACHER_SMS_PROFILE_KEY:?TEACHER_SMS_PROFILE_KEY is required}"
: "${ASSISTANT_SMS_PROFILE_KEY:?ASSISTANT_SMS_PROFILE_KEY is required}"

for mode_var in USER_SMS_LOGIN_MODE TEACHER_SMS_LOGIN_MODE ASSISTANT_SMS_LOGIN_MODE; do
    mode="${!mode_var}"
    if [ "$mode" != "ManualApproval" ] && [ "$mode" != "AutoProvision" ]; then
        echo "FAIL: $mode_var must be ManualApproval or AutoProvision" >&2
        exit 1
    fi
done

COOKIE_FILE="${TMPDIR:-/tmp}/signacore-admin-cookies-$$.txt"
HEADERS_FILE="${TMPDIR:-/tmp}/signacore-app-headers-$$.txt"
if [ "${ALLOW_APP_CREATION:-false}" = "true" ]; then
    : "${PORTAL_CREDS_FILE:?PORTAL_CREDS_FILE must be a protected handoff path when rotating credentials}"
fi
CREDS_FILE="${PORTAL_CREDS_FILE:-${TMPDIR:-/tmp}/portal-creds.sh}"
APPS_FILE="${TMPDIR:-/tmp}/signacore-apps-$$.json"
SETTINGS_FILE="${TMPDIR:-/tmp}/signacore-settings-$$.json"
trap 'rm -f "$COOKIE_FILE" "$HEADERS_FILE" "$APPS_FILE" "$SETTINGS_FILE"' EXIT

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

rm -f "$COOKIE_FILE"
login_payload=$(printf '%s' "$SIGNACORE_ADMIN_PASSWORD" | python3 -c 'import json,sys; print(json.dumps({"username":sys.argv[1],"password":sys.stdin.read(),"rememberMe":False}))' "$ADMIN_USER")
curl -fsS -c "$COOKIE_FILE" -X POST "$IDENTITY_AUTHORITY/api/admin/session/login" \
    -H 'Content-Type: application/json' \
    --data "$login_payload" >/dev/null
curl -fsS -b "$COOKIE_FILE" "$IDENTITY_AUTHORITY/api/admin/settings" > "$SETTINGS_FILE"
python3 - "$SETTINGS_FILE" "$IDENTITY_EXPECTED_ISSUER" "$IDENTITY_EXPECTED_AUDIENCE" <<'PY'
import json, sys

payload = json.load(open(sys.argv[1], encoding="utf-8"))
values = {item["key"]: item.get("value") for item in payload.get("items", [])}
expected = {
    "Jwt:Issuer": sys.argv[2],
    "Jwt:Audience": sys.argv[3],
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
curl -fsS -b "$COOKIE_FILE" "$IDENTITY_AUTHORITY/api/admin/apps" > "$APPS_FILE"

ensure_app() {
    local key="$1"
    local app_name="$2"
    local callback_url="$3"
    local sms_mode="$4"
    local sms_profile="$5"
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
        create_payload=$(python3 -c 'import json,sys; print(json.dumps({"appName":sys.argv[1],"callbackUrl":sys.argv[2] or None,"ttlSeconds":-1}))' "$app_name" "$callback_url")
        create_response=$(curl -fsS -b "$COOKIE_FILE" -X POST "$IDENTITY_AUTHORITY/api/admin/apps" \
            -H 'Content-Type: application/json' --data "$create_payload")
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
    curl -fsS -b "$COOKIE_FILE" -X PUT "$IDENTITY_AUTHORITY/api/admin/apps/$app_id/callback" \
        -H 'Content-Type: application/json' --data "$callback_payload" >/dev/null

    if [ "$sms_mode" != "Disabled" ]; then
        sms_payload=$(python3 -c 'import json,sys; print(json.dumps({"mode":sys.argv[1],"profileKey":sys.argv[2]}))' "$sms_mode" "$sms_profile")
        curl -fsS -b "$COOKIE_FILE" -X PUT "$IDENTITY_AUTHORITY/api/admin/apps/$app_id/sms-policy" \
            -H 'Content-Type: application/json' --data "$sms_payload" >/dev/null
    fi
    curl -fsS -b "$COOKIE_FILE" -X PUT "$IDENTITY_AUTHORITY/api/admin/apps/$app_id/audience-mode" \
        -H 'Content-Type: application/json' --data '{"mode":"Shared"}' >/dev/null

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
    echo "  verified $app_name ($(mask_id "$app_id")), SMS=$sms_mode, Audience=Shared"
}

ensure_app USER "User Portal" "$USER_CALLBACK_URL" "$USER_SMS_LOGIN_MODE" "$USER_SMS_PROFILE_KEY"
ensure_app TEACHER "Teacher Portal" "$TEACHER_CALLBACK_URL" "$TEACHER_SMS_LOGIN_MODE" "$TEACHER_SMS_PROFILE_KEY"
ensure_app ASSISTANT "Assistant Portal" "$ASSISTANT_CALLBACK_URL" "$ASSISTANT_SMS_LOGIN_MODE" "$ASSISTANT_SMS_PROFILE_KEY"
ensure_app ADMIN "Admin Portal" "$ADMIN_CALLBACK_URL" "Disabled" ""
# DocLibrary 已随 ADR-0012 迁出为外部仓库 Doctheca，但测试环境仍部署它并经 SignaCore
# 管理员 OIDC 登录；本脚本按 Ruoyu.Admin 先例继续为其注册/校验 SignaCore 应用。
# 凭据变量键仍为 IDENTITY_APP_ID_DOCLIBRARY / _SECRET_DOCLIBRARY，应用改名与凭据轮换
# 属独立的运维迁移任务，不随本次代码迁出执行。
ensure_app DOCLIBRARY "DocLibrary" "" "Disabled" ""

umask 077
{
    echo "# Generated by register-apps.sh; contains deployment secrets."
    for key in USER TEACHER ASSISTANT ADMIN DOCLIBRARY; do
        id_var="IDENTITY_APP_ID_${key}"
        secret_var="IDENTITY_APP_SECRET_${key}"
        printf 'export %s=%q\n' "$id_var" "${!id_var}"
        printf 'export %s=%q\n' "$secret_var" "${!secret_var}"
    done
} > "$CREDS_FILE"
chmod 600 "$CREDS_FILE"
echo "Application credential handoff written with mode 0600"
