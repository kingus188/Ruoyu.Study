#!/usr/bin/env bash
set -euo pipefail

# Consul KV 通用导入脚本（一次性 / 可重复执行）
# 事实源：config/consul/kv/ 目录中的 JSON 文件
# 规则：文件相对路径 = Consul KV key；文件内容 = KV value

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
KV_ROOT="${SCRIPT_DIR}/config/consul/kv"
CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR:-http://localhost:8500}"
CONSUL_TOKEN="${CONSUL_TOKEN:-}"

TOKEN_HEADER_ARGS=()
if [ -n "$CONSUL_TOKEN" ]; then
  TOKEN_HEADER_ARGS=(-H "X-Consul-Token: ${CONSUL_TOKEN}")
  echo "[INFO] ACL token detected, all Consul API calls will carry X-Consul-Token header."
else
  echo "[INFO] CONSUL_TOKEN not set (ACL disabled or anonymous mode). curl calls will not carry token header."
fi

if [ ! -d "$KV_ROOT" ]; then
  echo "[ERROR] KV root directory not found: ${KV_ROOT}"
  exit 1
fi

if ! curl -sf "${CONSUL_HTTP_ADDR}/v1/status/leader" "${TOKEN_HEADER_ARGS[@]}" >/dev/null 2>&1; then
  echo "[ERROR] Consul 未启动或不可达：${CONSUL_HTTP_ADDR}"
  echo "        请先执行 script/env-script/06-consul/start.sh"
  exit 1
fi

put_kv_file_if_absent() {
  local file_path="$1"
  local relative_path="${file_path#${KV_ROOT}/}"
  local key="${relative_path//\\//}"

  if curl -sf "${CONSUL_HTTP_ADDR}/v1/kv/${key}" "${TOKEN_HEADER_ARGS[@]}" >/dev/null 2>&1; then
    echo "[SKIP] ${key} (already exists)"
  else
    curl -s -X PUT "${CONSUL_HTTP_ADDR}/v1/kv/${key}" "${TOKEN_HEADER_ARGS[@]}" --data-binary "@${file_path}" >/dev/null
    echo "[PUT]  ${key}"
  fi
}

echo "Seeding Consul KV from ${KV_ROOT}"
echo "---"

find "$KV_ROOT" -type f -name '*.json' | sort | while IFS= read -r file_path; do
  put_kv_file_if_absent "$file_path"
done

echo "---"
echo "KV seeding complete."
echo "提示：如需更新已存在的 key，请直接修改 config/consul/kv/ 下对应 JSON 后手动 curl -X PUT 覆盖。"
