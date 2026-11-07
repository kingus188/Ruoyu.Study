#!/bin/bash
set -euo pipefail

IMAGE_NAME="ruoyu.assistant.api:20260704"
CONTAINER_NAME="ruoyu-assistant-api"
PORT="5021"

CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR:-192.168.100.10:8500}"
CONSUL_TOKEN="${CONSUL_TOKEN:-}"

IDENTITY_APP_ID="${IDENTITY_APP_ID:-}"
IDENTITY_APP_SECRET="${IDENTITY_APP_SECRET:-}"
IDENTITY_ADMIN_APP_ID="${IDENTITY_ADMIN_APP_ID:-}"
IDENTITY_ADMIN_API_STRICT="${IDENTITY_ADMIN_API_STRICT:-}"
: "${IDENTITY_APP_ID:?IDENTITY_APP_ID must come from the Assistant Portal deployment secret}"
: "${IDENTITY_APP_SECRET:?IDENTITY_APP_SECRET must come from the Assistant Portal deployment secret}"
echo "Using Assistant Portal Identity AppId ${IDENTITY_APP_ID:0:4}...${IDENTITY_APP_ID: -4}"

# Optional compatibility-window input (IKJ8MO/IKJCMI): the ADMIN application's AppId
# becomes the additional accepted management audience (IdentityService:AdminAudience) for
# the Ruoyu.Admin-proxied admin endpoints. Empty keeps the portal fail-closed, matching a
# pre-window deployment; the value itself never reaches the logs.
ADMIN_AUDIENCE_ENV_ARGS=()
if [ -n "$IDENTITY_ADMIN_APP_ID" ]; then
    echo "Admin audience compatibility window enabled for admin endpoints"
    ADMIN_AUDIENCE_ENV_ARGS+=(-e "IdentityService__AdminAudience=${IDENTITY_ADMIN_APP_ID}")
fi

# Optional tightening switch (IKJE0J): a non-empty IDENTITY_ADMIN_API_STRICT maps to
# IdentityService__AdminApiStrictAudience so the admin endpoints accept only the Admin
# AppId audience. Empty keeps the dual-audience window; boolean semantics (and startup
# failure on invalid values) are decided by .NET configuration binding, the raw value
# is forwarded untouched and never reaches the logs.
ADMIN_STRICT_ENV_ARGS=()
if [ -n "$IDENTITY_ADMIN_API_STRICT" ]; then
    echo "Admin audience strict mode requested for admin endpoints"
    ADMIN_STRICT_ENV_ARGS+=(-e "IdentityService__AdminApiStrictAudience=${IDENTITY_ADMIN_API_STRICT}")
fi

# Administration console (ADR-0030): its own SignaCore application, with its callback under
# /assistant/api/console/auth/callback. All values are optional; without a client the Portal
# starts and the console says sign-in is unavailable.
console_args=()
if [ -n "${ASSISTANT_CONSOLE_CLIENT_ID:-}" ]; then
    : "${ASSISTANT_CONSOLE_CLIENT_SECRET:?ASSISTANT_CONSOLE_CLIENT_SECRET is required with ASSISTANT_CONSOLE_CLIENT_ID}"
    : "${ASSISTANT_CONSOLE_REDIRECT_URI:?ASSISTANT_CONSOLE_REDIRECT_URI is required with ASSISTANT_CONSOLE_CLIENT_ID}"
    console_args+=(-e "AdminConsole__ClientId=${ASSISTANT_CONSOLE_CLIENT_ID}")
    console_args+=(-e "AdminConsole__ClientSecret=${ASSISTANT_CONSOLE_CLIENT_SECRET}")
    console_args+=(-e "AdminConsole__RedirectUri=${ASSISTANT_CONSOLE_REDIRECT_URI}")
    if [ -n "${ASSISTANT_CONSOLE_POST_LOGOUT_URI:-}" ]; then
        console_args+=(-e "AdminConsole__PostLogoutRedirectUri=${ASSISTANT_CONSOLE_POST_LOGOUT_URI}")
    fi
    if [ -n "${ASSISTANT_CONSOLE_AUTHORITY:-}" ]; then
        console_args+=(-e "AdminConsole__Authority=${ASSISTANT_CONSOLE_AUTHORITY}")
    fi
fi

# Optional AI provider for candidate sign-in lines (LoginQuoteAi). By default the same
# OpenAI-compatible provider as Mistake's analysis (VL_*); without a key the console adds lines by hand.
LOGIN_QUOTE_AI_API_KEY="${LOGIN_QUOTE_AI_API_KEY:-${VL_API_KEY:-}}"
LOGIN_QUOTE_AI_ARGS=()
if [ -n "$LOGIN_QUOTE_AI_API_KEY" ]; then
    LOGIN_QUOTE_AI_ARGS+=(-e "LoginQuoteAi__ApiKey=${LOGIN_QUOTE_AI_API_KEY}")
    LOGIN_QUOTE_AI_ARGS+=(-e "LoginQuoteAi__BaseUrl=${LOGIN_QUOTE_AI_BASE_URL:-${VL_API_BASE_URL:-https://api.stepfun.com/v1}}")
    LOGIN_QUOTE_AI_ARGS+=(-e "LoginQuoteAi__Model=${LOGIN_QUOTE_AI_MODEL:-${VL_MODEL:-step-3.7-flash}}")
fi

DB_NAME="ruoyu_assistant"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Container is already running, stopping it..."
    docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing old container..."
    docker rm "$CONTAINER_NAME"
fi

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  -p "${PORT}:5021" \
  -e TZ=Asia/Shanghai \
  -e CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR}" \
  -e CONSUL_TOKEN="${CONSUL_TOKEN}" \
  -e Database__Name="${DB_NAME}" \
  -e IdentityService__AppId="${IDENTITY_APP_ID}" \
  -e IdentityService__AppSecret="${IDENTITY_APP_SECRET}" \
  ${ADMIN_AUDIENCE_ENV_ARGS[@]+"${ADMIN_AUDIENCE_ENV_ARGS[@]}"} \
  ${ADMIN_STRICT_ENV_ARGS[@]+"${ADMIN_STRICT_ENV_ARGS[@]}"} \
  ${console_args[@]+"${console_args[@]}"} \
  ${LOGIN_QUOTE_AI_ARGS[@]+"${LOGIN_QUOTE_AI_ARGS[@]}"} \
  "$IMAGE_NAME"
