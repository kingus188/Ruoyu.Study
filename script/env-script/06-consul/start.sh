#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
IMAGE="hashicorp/consul:2.0.0"
CONTAINER_NAME="ruoyu-consul"
MEMORY_LIMIT="512m"
CONSUL_PORT="8500"

wait_for_consul_ready() {
  for _ in {1..30}; do
    curl -sf "http://localhost:${CONSUL_PORT}/v1/status/leader" >/dev/null 2>&1 && return
    sleep 1
  done
  return 1
}

seed_kv() {
  find "${SCRIPT_DIR}/config/kv" -type f -name '*.json' | sort | while IFS= read -r file_path; do
    key="config/ruoyu/$(basename "$file_path")"
    curl -fsS -X PUT "http://localhost:${CONSUL_PORT}/v1/kv/${key}?cas=0" \
      -H "X-Consul-Token: ${CONSUL_HTTP_TOKEN}" \
      --data-binary "@${file_path}" >/dev/null
  done
}

mkdir -p "${SCRIPT_DIR}/data"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
  docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
  docker rm "$CONTAINER_NAME"
fi

CONSUL_HTTP_TOKEN="$(sed -n 's/.*"initial_management"[[:space:]]*:[[:space:]]*"\([^"]*\)".*/\1/p' "${SCRIPT_DIR}/config/server.json" | head -n 1)"

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  --memory "${MEMORY_LIMIT}" \
  --log-opt max-size=50m \
  --log-opt max-file=3 \
  -p "${CONSUL_PORT}:8500" \
  -v "${SCRIPT_DIR}/data:/consul/data" \
  -v "${SCRIPT_DIR}/config/server.json:/consul/config/server.json" \
  "$IMAGE" agent -server -bootstrap-expect=1 \
    -ui -client=0.0.0.0 \
    -config-file=/consul/config/server.json

wait_for_consul_ready
seed_kv
docker logs -f -t "$CONTAINER_NAME"
