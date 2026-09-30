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
  "$IMAGE_NAME"
