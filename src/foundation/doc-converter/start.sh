#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_NAME="doc-converter:20260713"
CONTAINER_NAME="doc-converter"
HTTP_PORT=5050

MAX_CONCURRENCY="${MAX_CONCURRENCY:-3}"
CONVERSION_TIMEOUT="${CONVERSION_TIMEOUT:-60}"
# Loki 通过宿主机端口映射访问（ruoyu-loki 容器 -p 3100:3100 映射到宿主机）
# 容器内通过 host.docker.internal 访问宿主机，需 --add-host=host.docker.internal:host-gateway
# 留空则不推送日志到 Loki，仅输出控制台
LOKI_URI="${LOKI_URI:-http://host.docker.internal:3100}"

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
  --add-host=host.docker.internal:host-gateway \
  -p "${HTTP_PORT}:${HTTP_PORT}" \
  -e TZ=Asia/Shanghai \
  -e PORT="${HTTP_PORT}" \
  -e MAX_CONCURRENCY="${MAX_CONCURRENCY}" \
  -e CONVERSION_TIMEOUT="${CONVERSION_TIMEOUT}" \
  -e LOKI_URI="${LOKI_URI}" \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
docker logs -f -t "$CONTAINER_NAME"
