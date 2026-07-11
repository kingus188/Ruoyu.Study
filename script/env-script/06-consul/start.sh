#!/usr/bin/env bash
set -euo pipefail

# Consul Agent 启动脚本（单节点，按 docs/env/consul.md §4 部署规格）
# 容器：hashicorp/consul:1.20，加入 ruoyu-net，暴露 8500 供宿主机调试
#
# ACL token 动态注入：
# - 启用 ACL（server.json.template 中 acl.enabled=true）时需要 agent token
# - token 来源优先级：CONSUL_AGENT_TOKEN 环境变量 > 自动生成随机 UUID
# - 运行时生成的配置文件存放在 runtime/consul/server.json（gitignored）
# - 启动后输出 token 到控制台，提示用户保存（后续 seed 脚本 + Identity 服务需用此 token）

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE="hashicorp/consul:1.20"
CONTAINER_NAME="ruoyu-consul"
NETWORK_NAME="ruoyu-net"
DATA_DIR="${SCRIPT_DIR}/data/consul"
TEMPLATE_FILE="${SCRIPT_DIR}/config/consul/server.json.template"
RUNTIME_DIR="${SCRIPT_DIR}/runtime/consul"
RUNTIME_CONFIG_FILE="${RUNTIME_DIR}/server.json"
TOKEN_PLACEHOLDER="__CONSUL_AGENT_TOKEN__"

# 确保网络存在
docker network inspect "$NETWORK_NAME" >/dev/null 2>&1 || docker network create "$NETWORK_NAME"

# 幂等：已存在则 start，不存在则 run
if [ -z "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
  if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    # 容器已停止 → 启动
    docker start "$CONTAINER_NAME" >/dev/null
  else
    # 容器不存在 → 创建并启动
    mkdir -p "$DATA_DIR" "$RUNTIME_DIR"

    # 生成或读取 ACL agent token
    # 优先级：CONSUL_AGENT_TOKEN 环境变量 > 自动生成随机 UUID
    CONSUL_AGENT_TOKEN="${CONSUL_AGENT_TOKEN:-}"
    if [ -z "$CONSUL_AGENT_TOKEN" ]; then
      # 自动生成随机 UUID（优先用 python3，回退到 /dev/urandom + printf）
      if command -v python3 >/dev/null 2>&1; then
        CONSUL_AGENT_TOKEN=$(python3 -c "import uuid; print(uuid.uuid4())")
      else
        # 回退方案：从 /dev/urandom 生成 UUID v4
        CONSUL_AGENT_TOKEN=$(printf '%s' "$(cat /dev/urandom | LC_ALL=C tr -dc 'a-f0-9' | head -c 8)-$(cat /dev/urandom | LC_ALL=C tr -dc 'a-f0-9' | head -c 4)-4$(cat /dev/urandom | LC_ALL=C tr -dc 'a-f0-9' | head -c 3)-8$(cat /dev/urandom | LC_ALL=C tr -dc 'a-f0-9' | head -c 3)-$(cat /dev/urandom | LC_ALL=C tr -dc 'a-f0-9' | head -c 12)")
      fi
      echo "[INFO] Generated random Consul agent token (set CONSUL_AGENT_TOKEN env var to use a fixed token)."
    else
      echo "[INFO] Using CONSUL_AGENT_TOKEN from environment variable."
    fi

    # 从模板生成运行时配置文件：替换 token 占位符
    sed "s|${TOKEN_PLACEHOLDER}|${CONSUL_AGENT_TOKEN}|g" "$TEMPLATE_FILE" > "$RUNTIME_CONFIG_FILE"
    echo "[INFO] Runtime config generated at: ${RUNTIME_CONFIG_FILE}"

    docker run -d \
      --name "$CONTAINER_NAME" \
      --network "$NETWORK_NAME" \
      --restart unless-stopped \
      -p 8500:8500 \
      -v "$DATA_DIR:/consul/data" \
      -v "$RUNTIME_DIR:/consul/config" \
      "$IMAGE" agent -server -bootstrap-expect=1 \
        -ui -client=0.0.0.0 \
        -config-file=/consul/config/server.json

    echo ""
    echo "=========================================================="
    echo "Consul Agent Token: ${CONSUL_AGENT_TOKEN}"
    echo "=========================================================="
    echo "请妥善保存此 token！后续操作需要："
    echo "  1. seed-identity-kv.sh：export CONSUL_TOKEN=\${CONSUL_AGENT_TOKEN}"
    echo "  2. Identity 服务：       export CONSUL_TOKEN=\${CONSUL_AGENT_TOKEN}"
    echo "=========================================================="
    echo ""
  fi
fi

echo "Consul started at http://localhost:8500"
