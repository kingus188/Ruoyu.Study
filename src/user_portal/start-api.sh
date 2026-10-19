#!/bin/bash
set -euo pipefail

IMAGE_NAME="ruoyu.user.api:20260501"
CONTAINER_NAME="ruoyu-user-api"
Port="5003"

CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR:-192.168.100.10:8500}"
CONSUL_TOKEN="${CONSUL_TOKEN:-}"

IDENTITY_APP_ID="${IDENTITY_APP_ID:-}"
IDENTITY_APP_SECRET="${IDENTITY_APP_SECRET:-}"
: "${IDENTITY_APP_ID:?IDENTITY_APP_ID must come from the User Portal deployment secret}"
: "${IDENTITY_APP_SECRET:?IDENTITY_APP_SECRET must come from the User Portal deployment secret}"
echo "Using User Portal Identity AppId ${IDENTITY_APP_ID:0:4}...${IDENTITY_APP_ID: -4}"

# Omit empty overrides so an operator's Consul URL remains effective.
ai_tutor_args=()
if [ -n "${AI_TUTOR_URL:-}" ]; then
    ai_tutor_args+=(-e "AiTutorService__Url=${AI_TUTOR_URL}")
fi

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
  -p "${Port}:5003" \
  -e TZ=Asia/Shanghai \
  -e CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR}" \
  -e CONSUL_TOKEN="${CONSUL_TOKEN}" \
  -e IdentityService__AppId="${IDENTITY_APP_ID}" \
  -e IdentityService__AppSecret="${IDENTITY_APP_SECRET}" \
  ${ai_tutor_args[@]+"${ai_tutor_args[@]}"} \
  "$IMAGE_NAME"
