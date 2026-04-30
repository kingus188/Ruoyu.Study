#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
WEB_HTTP_PORT="1080"
API_HTTP_PORT="5003"
IMAGE_NAME="ruoyu.user.web:$(date +%Y%m%d)"
CONTAINER_NAME="ruoyu-user-web"
NETWORK_NAME="ruoyu-net"

# 确保 Docker 网络存在
docker network inspect "$NETWORK_NAME" >/dev/null 2>&1 || docker network create "$NETWORK_NAME"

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
  --network "$NETWORK_NAME" \
  --cpus="2" \
  --memory="512m" \
  --memory-reservation="256m" \
  -p "${WEB_HTTP_PORT}:80" \
  -e TZ=Asia/Shanghai \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> HTTP Port: ${WEB_HTTP_PORT} -> 80 (nginx)"
echo "-> Network: ${NETWORK_NAME}"
echo "-> API Proxy: /api/* -> ruoyu-user-api:${API_HTTP_PORT}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Recent Logs ==="
docker logs --tail 50 "$CONTAINER_NAME"
