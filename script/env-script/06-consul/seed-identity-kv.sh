#!/usr/bin/env bash
set -euo pipefail

# Identity 服务 Consul KV 种子推送（一次性）
# 按 docs/env/consul.md §5 路径规范 + §12.2 推送示例
# 幂等：已存在的 key 用 consul kv get 检查，存在则跳过；不存在则推送
#
# ACL token 支持：
# - 启用 ACL 时：通过 CONSUL_TOKEN 环境变量传入 token，所有 curl 调用携带 X-Consul-Token header
# - 未启用 ACL（CONSUL_TOKEN 为空）：curl 不带 token header，向后兼容

CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR:-http://localhost:8500}"
CONSUL_TOKEN="${CONSUL_TOKEN:-}"

# 构造 token header 参数：启用 ACL 时携带，未启用时为空字符串（curl 忽略空 header）
TOKEN_HEADER_ARGS=()
if [ -n "$CONSUL_TOKEN" ]; then
  TOKEN_HEADER_ARGS=(-H "X-Consul-Token: ${CONSUL_TOKEN}")
  echo "[INFO] ACL token detected, all Consul API calls will carry X-Consul-Token header."
else
  echo "[INFO] CONSUL_TOKEN not set (ACL disabled or anonymous mode). curl calls will not carry token header."
fi

# 先检查 Consul 是否启动
if ! curl -sf "${CONSUL_HTTP_ADDR}/v1/status/leader" "${TOKEN_HEADER_ARGS[@]}" >/dev/null 2>&1; then
  echo "[ERROR] Consul 未启动或不可达：${CONSUL_HTTP_ADDR}"
  echo "        请先执行 script/env-script/06-consul/start.sh"
  exit 1
fi

# 通用推送函数：key 存在则跳过，不存在则 put
# 用法: put_kv_if_absent <key> <json_value>
put_kv_if_absent() {
  local key="$1"
  local value="$2"

  if curl -sf "${CONSUL_HTTP_ADDR}/v1/kv/${key}" "${TOKEN_HEADER_ARGS[@]}" >/dev/null 2>&1; then
    echo "[SKIP] ${key} (already exists)"
  else
    curl -s -X PUT "${CONSUL_HTTP_ADDR}/v1/kv/${key}" "${TOKEN_HEADER_ARGS[@]}" -d "${value}" >/dev/null
    echo "[PUT]  ${key}"
  fi
}

echo "Seeding Identity KV to Consul at ${CONSUL_HTTP_ADDR}"
echo "---"

# Layer 1: 全局共享配置
# serilog 全局日志覆盖（可选，留空示例）
SERILOG_JSON='{"MinimumLevel":{"Default":"Information","Override":{"Microsoft.AspNetCore":"Warning","Microsoft.EntityFrameworkCore":"Warning"}}}'
put_kv_if_absent "config/ruoyu/_global/serilog.json" "$SERILOG_JSON"

# 功能开关
FEATURE_FLAGS_JSON='{"EnableNewLogin":true,"EnablePeriodicCheckIn":true}'
put_kv_if_absent "config/ruoyu/_global/feature-flags.json" "$FEATURE_FLAGS_JSON"

# gRPC 全局策略
GRPC_SETTINGS_JSON='{"TimeoutMs":5000,"MaxRetryAttempts":3,"RetryDelayMs":1000}'
put_kv_if_absent "config/ruoyu/_global/grpc-settings.json" "$GRPC_SETTINGS_JSON"

# Layer 2: Identity 服务级配置
# 下游服务地址（仅参考示例，实际值由部署时填充）
DOWNSTREAM_JSON='{"IdentityService":{"Authority":"http://ruoyu-identity:5002"}}'
put_kv_if_absent "config/ruoyu/QuantumZhou.Identity/prod/downstream.json" "$DOWNSTREAM_JSON"

# Identity 服务 serilog 覆盖（与服务级独立）
IDENTITY_SERILOG_JSON='{"MinimumLevel":{"Default":"Information","Override":{"Microsoft.AspNetCore":"Warning","Microsoft.EntityFrameworkCore":"Warning"}}}'
put_kv_if_absent "config/ruoyu/QuantumZhou.Identity/prod/serilog.json" "$IDENTITY_SERILOG_JSON"

echo "---"
echo "KV seeding complete."
echo "提示：如需更新已存在的 key，请直接 curl -X PUT ${CONSUL_HTTP_ADDR}/v1/kv/<key> -d '<json>'"
