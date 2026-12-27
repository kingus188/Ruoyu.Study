#!/bin/bash
set -euo pipefail

# Validate the optional per-replica budget before touching a running container.
pool_args=()
if [[ -n ${Database__Pool__MaximumSize+x} ]]; then
  if [[ ! $Database__Pool__MaximumSize =~ ^[1-9][0-9]{0,8}$ ]]; then
    echo "Database__Pool__MaximumSize must be a positive integer (up to nine digits)." >&2
    exit 2
  fi
  pool_args+=(-e Database__Pool__MaximumSize)
fi
if [[ -n ${Database__Pool__MinimumSize+x} ]]; then
  if [[ ! $Database__Pool__MinimumSize =~ ^(0|[1-9][0-9]{0,8})$ ]] ||
     (( Database__Pool__MinimumSize > ${Database__Pool__MaximumSize:-100} )); then
    echo "Invalid Database__Pool__MinimumSize for the selected budget." >&2
    exit 2
  fi
  pool_args+=(-e Database__Pool__MinimumSize)
fi
if [[ -n ${Database__ApplicationName:-} ]]; then
  pool_args+=(-e Database__ApplicationName)
fi
for key in Database__Pool__IdleLifetimeSeconds Database__Pool__PruningIntervalSeconds; do
  if [[ -v $key ]]; then
    if [[ ! ${!key} =~ ^[1-9][0-9]{0,8}$ ]]; then
      echo "$key must be a positive integer in seconds." >&2
      exit 2
    fi
    pool_args+=(-e "$key")
  fi
done
if [[ -v Database__Pool__IdleLifetimeSeconds && -v Database__Pool__PruningIntervalSeconds ]] &&
   (( Database__Pool__IdleLifetimeSeconds < Database__Pool__PruningIntervalSeconds )); then
  echo "Database pool idle lifetime must cover the pruning interval." >&2
  exit 2
fi

IMAGE_NAME="ruoyu.teacher.api:20260501"
CONTAINER_NAME="ruoyu-teacher-api"
Port="5004"

CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR:-192.168.100.10:8500}"
CONSUL_TOKEN="${CONSUL_TOKEN:-}"

IDENTITY_APP_ID="${IDENTITY_APP_ID:-}"
IDENTITY_APP_SECRET="${IDENTITY_APP_SECRET:-}"
: "${IDENTITY_APP_ID:?IDENTITY_APP_ID must come from the Teacher Portal deployment secret}"
: "${IDENTITY_APP_SECRET:?IDENTITY_APP_SECRET must come from the Teacher Portal deployment secret}"
echo "Using Teacher Portal Identity AppId ${IDENTITY_APP_ID:0:4}...${IDENTITY_APP_ID: -4}"

# Administration console (ADR-0030): its own SignaCore application, with its callback under
# /teacher/api/console/auth/callback. All values are optional; without a client the Portal
# starts and the console says sign-in is unavailable.
# Without an explicit client network allowlist, all console endpoints remain unavailable.
console_args=()
# Comma-separated CIDRs become the standard indexed .NET configuration keys.
# Preserve empty/invalid elements so the backend rejects the entire malformed allowlist.
if [ -n "${TEACHER_CONSOLE_ALLOWED_NETWORKS:-}" ]; then
    console_network_input="${TEACHER_CONSOLE_ALLOWED_NETWORKS}"
    console_network_index=0
    while [[ "$console_network_input" == *,* ]]; do
        console_args+=(-e "AdminConsole__AllowedNetworks__${console_network_index}=${console_network_input%%,*}")
        console_network_input="${console_network_input#*,}"
        console_network_index=$((console_network_index + 1))
    done
    console_args+=(-e "AdminConsole__AllowedNetworks__${console_network_index}=${console_network_input}")
fi
if [ -n "${TEACHER_CONSOLE_CLIENT_ID:-}" ]; then
    : "${TEACHER_CONSOLE_CLIENT_SECRET:?TEACHER_CONSOLE_CLIENT_SECRET is required with TEACHER_CONSOLE_CLIENT_ID}"
    : "${TEACHER_CONSOLE_REDIRECT_URI:?TEACHER_CONSOLE_REDIRECT_URI is required with TEACHER_CONSOLE_CLIENT_ID}"
    console_args+=(-e "AdminConsole__ClientId=${TEACHER_CONSOLE_CLIENT_ID}")
    console_args+=(-e "AdminConsole__ClientSecret=${TEACHER_CONSOLE_CLIENT_SECRET}")
    console_args+=(-e "AdminConsole__RedirectUri=${TEACHER_CONSOLE_REDIRECT_URI}")
    if [ -n "${TEACHER_CONSOLE_POST_LOGOUT_URI:-}" ]; then
        console_args+=(-e "AdminConsole__PostLogoutRedirectUri=${TEACHER_CONSOLE_POST_LOGOUT_URI}")
    fi
    if [ -n "${TEACHER_CONSOLE_AUTHORITY:-}" ]; then
        console_args+=(-e "AdminConsole__Authority=${TEACHER_CONSOLE_AUTHORITY}")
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
# X-Emenda-Api-Key. Emenda Standalone requires a configured key.
mistake_api_key_args=()
if [ -n "${MISTAKE_API_KEY:-}" ]; then
    mistake_api_key_args+=(-e "MistakeService__ApiKey=${MISTAKE_API_KEY}")
fi

# Even read-only exam collection requests need a caller-bound student assertion.
# Use the teacher caller's own trust settings, independent of learner deployment variables.
emenda_signing_args=()
if [ -n "${TEACHER_EMENDA_STUDENT_ASSERTION_PRIVATE_KEY_FILE:-}" ]; then
    test -f "$TEACHER_EMENDA_STUDENT_ASSERTION_PRIVATE_KEY_FILE"
    test -r "$TEACHER_EMENDA_STUDENT_ASSERTION_PRIVATE_KEY_FILE"
    : "${TEACHER_EMENDA_STUDENT_ASSERTION_ISSUER:?A signing issuer is required}"
    : "${TEACHER_EMENDA_STUDENT_ASSERTION_AUDIENCE:?A signing audience is required}"
    : "${TEACHER_EMENDA_CALLER_NAME:?The authenticated Emenda caller name is required}"
    emenda_signing_args+=(-v "$TEACHER_EMENDA_STUDENT_ASSERTION_PRIVATE_KEY_FILE:/run/secrets/emenda-student-assertion.pem:ro")
    emenda_signing_args+=(-e "EmendaService__StudentAssertionPrivateKeyPath=/run/secrets/emenda-student-assertion.pem")
    emenda_signing_args+=(-e "EmendaService__StudentAssertionIssuer=$TEACHER_EMENDA_STUDENT_ASSERTION_ISSUER")
    emenda_signing_args+=(-e "EmendaService__StudentAssertionAudience=$TEACHER_EMENDA_STUDENT_ASSERTION_AUDIENCE")
    emenda_signing_args+=(-e "EmendaService__CallerName=$TEACHER_EMENDA_CALLER_NAME")
fi

DB_NAME="ruoyu_teacher"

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
  --log-opt max-size="${CONTAINER_LOG_MAX_SIZE:-20m}" \
  --log-opt max-file="${CONTAINER_LOG_MAX_FILE:-3}" \
  -p "${Port}:5004" \
  -e TZ=Asia/Shanghai \
  -e CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR}" \
  -e CONSUL_TOKEN="${CONSUL_TOKEN}" \
  "${pool_args[@]}" \
  -e Database__Name="${DB_NAME}" \
  -e IdentityService__AppId="${IDENTITY_APP_ID}" \
  -e IdentityService__AppSecret="${IDENTITY_APP_SECRET}" \
  ${console_args[@]+"${console_args[@]}"} \
  ${LOGIN_QUOTE_AI_ARGS[@]+"${LOGIN_QUOTE_AI_ARGS[@]}"} \
  ${mistake_api_key_args[@]+"${mistake_api_key_args[@]}"} \
  ${emenda_signing_args[@]+"${emenda_signing_args[@]}"} \
  "$IMAGE_NAME"
