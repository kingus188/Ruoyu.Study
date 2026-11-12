#!/bin/bash
set -euo pipefail

IMAGE_NAME="ruoyu.assistant.api:20260704"
CONTAINER_NAME="ruoyu-assistant-api"
PORT="5021"

CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR:-192.168.100.10:8500}"
CONSUL_TOKEN="${CONSUL_TOKEN:-}"

IDENTITY_APP_ID="${IDENTITY_APP_ID:-}"
IDENTITY_APP_SECRET="${IDENTITY_APP_SECRET:-}"
: "${IDENTITY_APP_ID:?IDENTITY_APP_ID must come from the Assistant Portal deployment secret}"
: "${IDENTITY_APP_SECRET:?IDENTITY_APP_SECRET must come from the Assistant Portal deployment secret}"
echo "Using Assistant Portal Identity AppId ${IDENTITY_APP_ID:0:4}...${IDENTITY_APP_ID: -4}"

# Administration console (ADR-0030): its own SignaCore application, with its callback under
# /assistant/api/console/auth/callback. All values are optional; without a client the Portal
# starts and the console says sign-in is unavailable.
# Without an explicit client network allowlist, all console endpoints remain unavailable.
console_args=()
# Comma-separated CIDRs become the standard indexed .NET configuration keys.
# Preserve empty/invalid elements so the backend rejects the entire malformed allowlist.
if [ -n "${ASSISTANT_CONSOLE_ALLOWED_NETWORKS:-}" ]; then
    console_network_input="${ASSISTANT_CONSOLE_ALLOWED_NETWORKS}"
    console_network_index=0
    while [[ "$console_network_input" == *,* ]]; do
        console_args+=(-e "AdminConsole__AllowedNetworks__${console_network_index}=${console_network_input%%,*}")
        console_network_input="${console_network_input#*,}"
        console_network_index=$((console_network_index + 1))
    done
    console_args+=(-e "AdminConsole__AllowedNetworks__${console_network_index}=${console_network_input}")
fi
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

# Emenda product credential (ADR-0031): when set, every Mistake BFF call carries
# X-Emenda-Api-Key; empty keeps the legacy JWT pass-through behavior.
mistake_api_key_args=()
if [ -n "${MISTAKE_API_KEY:-}" ]; then
    mistake_api_key_args+=(-e "MistakeService__ApiKey=${MISTAKE_API_KEY}")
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
  ${console_args[@]+"${console_args[@]}"} \
  ${LOGIN_QUOTE_AI_ARGS[@]+"${LOGIN_QUOTE_AI_ARGS[@]}"} \
  ${mistake_api_key_args[@]+"${mistake_api_key_args[@]}"} \
  "$IMAGE_NAME"
