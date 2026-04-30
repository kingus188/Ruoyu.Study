#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
WEB_HTTP_PORT="1080"
API_HTTP_PORT="5003"
IMAGE_NAME="ruoyu.user.web:$(date +%Y%m%d)"
CONTAINER_NAME="ruoyu-user-web"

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
  -p "${WEB_HTTP_PORT}:80" \
  -e TZ=Asia/Shanghai \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> HTTP Port: ${WEB_HTTP_PORT} -> 80 (nginx)"
echo "-> API Proxy: /api/* -> http://host.docker.internal:${API_HTTP_PORT}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Real-time Logs ==="
docker logs -f -t "$CONTAINER_NAME"
