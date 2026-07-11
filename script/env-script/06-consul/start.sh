#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE="hashicorp/consul:1.20"
CONTAINER_NAME="ruoyu-consul"
CONSUL_PORT="${CONSUL_PORT:-8500}"
CONSUL_HTTP_ADDR="http://localhost:${CONSUL_PORT}"
TOKEN_HEADER_ARGS=()

prepare_config() {
  local consul_agent_token

  mkdir -p "${SCRIPT_DIR}/data"

  if [ ! -f "${SCRIPT_DIR}/config/server.json" ]; then
    echo "[ERROR] Missing config file: ${SCRIPT_DIR}/config/server.json"
    exit 1
  fi

  consul_agent_token="$(sed -n 's/.*"agent"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "${SCRIPT_DIR}/config/server.json" | head -n 1)"
  if [ -z "$consul_agent_token" ]; then
    echo "[ERROR] Missing acl.tokens.agent in ${SCRIPT_DIR}/config/server.json"
    exit 1
  fi

  TOKEN_HEADER_ARGS=(-H "X-Consul-Token: ${consul_agent_token}")
}

wait_for_consul_ready() {
  local max_attempts=30
  local attempt=1

  while [ "$attempt" -le "$max_attempts" ]; do
    if curl -sf "${CONSUL_HTTP_ADDR}/v1/status/leader" >/dev/null 2>&1; then
      return 0
    fi
    sleep 1
    attempt=$((attempt + 1))
  done

  echo "[ERROR] Consul 未在预期时间内就绪：${CONSUL_HTTP_ADDR}"
  exit 1
}

put_kv_file_if_absent() {
  local file_path="$1"
  local file_name
  local name_without_ext
  local scope
  local rest
  local profile
  local file_key
  local key

  file_name="$(basename "$file_path")"
  name_without_ext="${file_name%.json}"
  scope="${name_without_ext%%__*}"
  rest="${name_without_ext#*__}"

  if [ "$scope" = "$name_without_ext" ]; then
    echo "[ERROR] Invalid KV file name: ${file_name}"
    exit 1
  fi

  if [ "$scope" = "_global" ]; then
    key="config/ruoyu/_global/${rest}.json"
  elif [ "$scope" = "_shared" ]; then
    profile="${rest%%__*}"
    file_key="${rest#*__}"
    if [ "$profile" = "$rest" ]; then
      echo "[ERROR] Invalid shared KV file name: ${file_name}"
      exit 1
    fi
    key="config/ruoyu/_shared/${profile}/${file_key}.json"
  else
    profile="${rest%%__*}"
    file_key="${rest#*__}"
    if [ "$profile" = "$rest" ]; then
      echo "[ERROR] Invalid service KV file name: ${file_name}"
      exit 1
    fi
    key="config/ruoyu/${scope}/${profile}/${file_key}.json"
  fi

  if curl -sf "${CONSUL_HTTP_ADDR}/v1/kv/${key}" "${TOKEN_HEADER_ARGS[@]}" >/dev/null 2>&1; then
    echo "[SKIP] ${key} (already exists)"
  else
    curl -s -X PUT "${CONSUL_HTTP_ADDR}/v1/kv/${key}" "${TOKEN_HEADER_ARGS[@]}" --data-binary "@${file_path}" >/dev/null
    echo "[PUT]  ${key}"
  fi
}

seed_kv_if_absent() {
  if [ ! -d "${SCRIPT_DIR}/config/kv" ]; then
    return 0
  fi

  find "${SCRIPT_DIR}/config/kv" -type f -name '*.json' | sort | while IFS= read -r file_path; do
    put_kv_file_if_absent "$file_path"
  done
}

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
  echo "Container is already running, stopping it..."
  docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
  echo "Removing old container..."
  docker rm "$CONTAINER_NAME"
fi

prepare_config

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  -p "${CONSUL_PORT}:8500" \
  -v "${SCRIPT_DIR}/data:/consul/data" \
  -v "${SCRIPT_DIR}/config/server.json:/consul/config/server.json" \
  "$IMAGE" agent -server -bootstrap-expect=1 \
    -ui -client=0.0.0.0 \
    -config-file=/consul/config/server.json

wait_for_consul_ready
seed_kv_if_absent

echo "Consul started at ${CONSUL_HTTP_ADDR}"
echo "Consul config file: ${SCRIPT_DIR}/config/server.json"
echo "Consul data dir: ${SCRIPT_DIR}/data"
echo "=== Real-time Logs ==="
docker logs -f -t "$CONTAINER_NAME"
