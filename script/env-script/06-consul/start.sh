#!/usr/bin/env bash
set -euo pipefail

# Consul Agent 启动脚本（单节点，按 docs/env/consul.md §4 部署规格）
# 容器：hashicorp/consul:1.20，加入 ruoyu-net，暴露 8500 供宿主机调试

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE="hashicorp/consul:1.20"
CONTAINER_NAME="ruoyu-consul"
NETWORK_NAME="ruoyu-net"
DATA_DIR="${SCRIPT_DIR}/data/consul"
CONFIG_DIR="${SCRIPT_DIR}/config/consul"

# 确保网络存在
docker network inspect "$NETWORK_NAME" >/dev/null 2>&1 || docker network create "$NETWORK_NAME"

# 幂等：已存在则 start，不存在则 run
if [ -z "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
  if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    # 容器已停止 → 启动
    docker start "$CONTAINER_NAME" >/dev/null
  else
    # 容器不存在 → 创建并启动
    mkdir -p "$DATA_DIR" "$CONFIG_DIR"

    docker run -d \
      --name "$CONTAINER_NAME" \
      --network "$NETWORK_NAME" \
      --restart unless-stopped \
      -p 8500:8500 \
      -v "$DATA_DIR:/consul/data" \
      -v "$CONFIG_DIR:/consul/config" \
      "$IMAGE" agent -server -bootstrap-expect=1 \
        -ui -client=0.0.0.0 \
        -config-file=/consul/config/server.json
  fi
fi

echo "Consul started at http://localhost:8500"
