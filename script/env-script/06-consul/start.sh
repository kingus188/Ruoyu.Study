#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE="hashicorp/consul:2.0.0"
CONTAINER_NAME="ruoyu-consul"
CONSUL_PORT="8500"

wait_for_consul_ready() {
  local max_attempts=30
  local attempt=1

  while [ "$attempt" -le "$max_attempts" ]; do
    if curl -sf "http://localhost:${CONSUL_PORT}/v1/status/leader" >/dev/null 2>&1; then
      return 0
    fi
    sleep 1
    attempt=$((attempt + 1))
  done

  echo "[ERROR] Consul 未在预期时间内就绪：http://localhost:${CONSUL_PORT}"
  exit 1
}

load_consul_http_token() {
  if [ ! -f "${SCRIPT_DIR}/config/server.json" ]; then
    echo "[ERROR] Missing config file: ${SCRIPT_DIR}/config/server.json"
    exit 1
  fi

  CONSUL_HTTP_TOKEN="$(sed -n 's/.*"initial_management"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "${SCRIPT_DIR}/config/server.json" | head -n 1)"
  if [ -z "${CONSUL_HTTP_TOKEN}" ]; then
    echo "[ERROR] Missing acl.tokens.initial_management in ${SCRIPT_DIR}/config/server.json"
    exit 1
  fi
}

seed_kv_if_absent() {
  local file_path
  local file_name
  local key

  if [ ! -d "${SCRIPT_DIR}/config/kv" ]; then
    return 0
  fi

  find "${SCRIPT_DIR}/config/kv" -type f -name '*.json' | sort | while IFS= read -r file_path; do
    file_name="$(basename "$file_path")"
    key="config/ruoyu/${file_name}"

    if curl -sf "http://localhost:${CONSUL_PORT}/v1/kv/${key}" -H "X-Consul-Token: ${CONSUL_HTTP_TOKEN}" >/dev/null 2>&1; then
      echo "[SKIP] ${key} (already exists)"
    else
      curl -fsS -X PUT "http://localhost:${CONSUL_PORT}/v1/kv/${key}" -H "X-Consul-Token: ${CONSUL_HTTP_TOKEN}" --data-binary "@${file_path}" >/dev/null
      echo "[PUT]  ${key}"
    fi
  done
}

mkdir -p "${SCRIPT_DIR}/data"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
  echo "Container is already running, stopping it..."
  docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
  echo "Removing old container..."
  docker rm "$CONTAINER_NAME"
fi

load_consul_http_token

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

echo "=== Real-time Logs ==="
docker logs -f -t "$CONTAINER_NAME"
