#!/usr/bin/env bash
set -euo pipefail

# Consul Agent 启动脚本（单节点，按 docs/env/consul.md §4 部署规格）
# 容器：hashicorp/consul:1.20，暴露 8500 供宿主机调试
#
# ACL token 动态注入：
# - 启用 ACL（server.json.template 中 acl.enabled=true）时需要 agent token
# - token 来源优先级：agent.token > CONSUL_AGENT_TOKEN 环境变量 > shell 生成随机 UUID
# - 首次生成后会写入 agent.token，后续启动优先复用
# - 运行时配置文件存放在 server.json（gitignored）
# - config/ 只保留需要人工维护的配置文件；启动后自动导入 config/kv/ 下的 KV

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE="hashicorp/consul:1.20"
CONTAINER_NAME="ruoyu-consul"
CONFIG_DIR="${SCRIPT_DIR}/config"
KV_ROOT="${CONFIG_DIR}/kv"
DATA_DIR="${SCRIPT_DIR}/data"
TEMPLATE_FILE="${CONFIG_DIR}/server.json.template"
TOKEN_FILE="${SCRIPT_DIR}/agent.token"
RUNTIME_CONFIG_FILE="${SCRIPT_DIR}/server.json"
TOKEN_PLACEHOLDER="__CONSUL_AGENT_TOKEN__"
CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR:-http://localhost:8500}"
TOKEN_HEADER_ARGS=()

generate_token() {
  printf '%s' "$(cat /dev/urandom | LC_ALL=C tr -dc 'a-f0-9' | head -c 8)-$(cat /dev/urandom | LC_ALL=C tr -dc 'a-f0-9' | head -c 4)-4$(cat /dev/urandom | LC_ALL=C tr -dc 'a-f0-9' | head -c 3)-8$(cat /dev/urandom | LC_ALL=C tr -dc 'a-f0-9' | head -c 3)-$(cat /dev/urandom | LC_ALL=C tr -dc 'a-f0-9' | head -c 12)"
}

prepare_runtime_config() {
  mkdir -p "$DATA_DIR"

  if [ -s "$TOKEN_FILE" ]; then
    CONSUL_AGENT_TOKEN="$(tr -d '\r\n' < "$TOKEN_FILE")"
  elif [ -n "${CONSUL_AGENT_TOKEN:-}" ]; then
    CONSUL_AGENT_TOKEN="${CONSUL_AGENT_TOKEN}"
    printf '%s' "$CONSUL_AGENT_TOKEN" > "$TOKEN_FILE"
  else
    CONSUL_AGENT_TOKEN="$(generate_token)"
    printf '%s' "$CONSUL_AGENT_TOKEN" > "$TOKEN_FILE"
  fi

  sed "s|${TOKEN_PLACEHOLDER}|${CONSUL_AGENT_TOKEN}|g" "$TEMPLATE_FILE" > "$RUNTIME_CONFIG_FILE"
  TOKEN_HEADER_ARGS=(-H "X-Consul-Token: ${CONSUL_AGENT_TOKEN}")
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
  if [ ! -d "$KV_ROOT" ]; then
    return 0
  fi

  find "$KV_ROOT" -type f -name '*.json' | sort | while IFS= read -r file_path; do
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

prepare_runtime_config

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  -p 8500:8500 \
  -v "$DATA_DIR:/consul/data" \
  -v "$RUNTIME_CONFIG_FILE:/consul/config/server.json" \
  "$IMAGE" agent -server -bootstrap-expect=1 \
    -ui -client=0.0.0.0 \
    -config-file=/consul/config/server.json

wait_for_consul_ready
seed_kv_if_absent

echo "Consul started at http://localhost:8500"
echo "Consul token file: ${TOKEN_FILE}"
echo "Consul data dir: ${DATA_DIR}"
echo "=== Real-time Logs ==="
docker logs -f -t "$CONTAINER_NAME"
