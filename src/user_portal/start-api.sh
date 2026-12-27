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

# Use the existing volume for one-time migration when PostgreSQL is configured.
mcp_args=()
if [[ -v USER_MCP_DATABASE_CONNECTION_STRING ]]; then
    : "${USER_MCP_DATABASE_CONNECTION_STRING:?MCP database connection must not be empty}"
    mcp_args+=(-e "ConnectionStrings__Mcp=$USER_MCP_DATABASE_CONNECTION_STRING")
fi

# Omit empty overrides so an operator's Consul URL remains effective.
ai_tutor_args=()
if [ -n "${AI_TUTOR_URL:-}" ]; then
    ai_tutor_args+=(-e "AiTutorService__Url=${AI_TUTOR_URL}")
fi

# Emenda product credential (ADR-0031): when set, every Mistake BFF call carries
# X-Emenda-Api-Key. Emenda Standalone requires a configured key.
mistake_api_key_args=()
if [ -n "${MISTAKE_API_KEY:-}" ]; then
    mistake_api_key_args+=(-e "MistakeService__ApiKey=${MISTAKE_API_KEY}")
fi

# Administration console (ADR-0030): its own SignaCore application. All four values are
# optional; without a client the Portal starts and the console says sign-in is unavailable.
# Without an explicit client network allowlist, all console endpoints remain unavailable.
console_args=()
# Comma-separated CIDRs become the standard indexed .NET configuration keys.
# Preserve empty/invalid elements so the backend rejects the entire malformed allowlist.
if [ -n "${USER_CONSOLE_ALLOWED_NETWORKS:-}" ]; then
    console_network_input="${USER_CONSOLE_ALLOWED_NETWORKS}"
    console_network_index=0
    while [[ "$console_network_input" == *,* ]]; do
        console_args+=(-e "AdminConsole__AllowedNetworks__${console_network_index}=${console_network_input%%,*}")
        console_network_input="${console_network_input#*,}"
        console_network_index=$((console_network_index + 1))
    done
    console_args+=(-e "AdminConsole__AllowedNetworks__${console_network_index}=${console_network_input}")
fi
if [ -n "${USER_CONSOLE_CLIENT_ID:-}" ]; then
    : "${USER_CONSOLE_CLIENT_SECRET:?USER_CONSOLE_CLIENT_SECRET is required with USER_CONSOLE_CLIENT_ID}"
    : "${USER_CONSOLE_REDIRECT_URI:?USER_CONSOLE_REDIRECT_URI is required with USER_CONSOLE_CLIENT_ID}"
    console_args+=(-e "AdminConsole__ClientId=${USER_CONSOLE_CLIENT_ID}")
    console_args+=(-e "AdminConsole__ClientSecret=${USER_CONSOLE_CLIENT_SECRET}")
    console_args+=(-e "AdminConsole__RedirectUri=${USER_CONSOLE_REDIRECT_URI}")
    if [ -n "${USER_CONSOLE_POST_LOGOUT_URI:-}" ]; then
        console_args+=(-e "AdminConsole__PostLogoutRedirectUri=${USER_CONSOLE_POST_LOGOUT_URI}")
    fi
    if [ -n "${USER_CONSOLE_AUTHORITY:-}" ]; then
        console_args+=(-e "AdminConsole__Authority=${USER_CONSOLE_AUTHORITY}")
    fi
fi

# Student assertions stay in the BFF; only the public verification key is shared with Emenda.
emenda_signing_args=()
if [ -n "${EMENDA_STUDENT_ASSERTION_PRIVATE_KEY_FILE:-}" ]; then
    test -f "$EMENDA_STUDENT_ASSERTION_PRIVATE_KEY_FILE"
    test -r "$EMENDA_STUDENT_ASSERTION_PRIVATE_KEY_FILE"
    : "${EMENDA_STUDENT_ASSERTION_ISSUER:?A signing issuer is required}"
    : "${EMENDA_STUDENT_ASSERTION_AUDIENCE:?A signing audience is required}"
    : "${EMENDA_CALLER_NAME:?The authenticated Emenda caller name is required}"
    emenda_signing_args+=(-v "$EMENDA_STUDENT_ASSERTION_PRIVATE_KEY_FILE:/run/secrets/emenda-student-assertion.pem:ro")
    emenda_signing_args+=(-e "EmendaService__StudentAssertionPrivateKeyPath=/run/secrets/emenda-student-assertion.pem")
    emenda_signing_args+=(-e "EmendaService__StudentAssertionIssuer=$EMENDA_STUDENT_ASSERTION_ISSUER")
    emenda_signing_args+=(-e "EmendaService__StudentAssertionAudience=$EMENDA_STUDENT_ASSERTION_AUDIENCE")
    emenda_signing_args+=(-e "EmendaService__CallerName=$EMENDA_CALLER_NAME")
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
  -v ruoyu-user-mcp:/app/mcp-data \
  --restart unless-stopped \
  --log-opt max-size="${CONTAINER_LOG_MAX_SIZE:-20m}" \
  --log-opt max-file="${CONTAINER_LOG_MAX_FILE:-3}" \
  -p "${Port}:5003" \
  -e TZ=Asia/Shanghai \
  -e CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR}" \
  -e CONSUL_TOKEN="${CONSUL_TOKEN}" \
  -e IdentityService__AppId="${IDENTITY_APP_ID}" \
  -e IdentityService__AppSecret="${IDENTITY_APP_SECRET}" \
  ${mcp_args[@]+"${mcp_args[@]}"} \
  ${ai_tutor_args[@]+"${ai_tutor_args[@]}"} \
  ${mistake_api_key_args[@]+"${mistake_api_key_args[@]}"} \
  ${emenda_signing_args[@]+"${emenda_signing_args[@]}"} \
  ${console_args[@]+"${console_args[@]}"} \
  "$IMAGE_NAME"
