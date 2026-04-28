#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
HTTP_PORT="8090"
IMAGE_NAME="ruoyu.study.student.admin.web:$(date +%Y%m%d)"
CONTAINER_NAME="ruoyu-study-student-admin-web"
NGINX_CONF="$SCRIPT_DIR/nginx.conf"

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
  -p "${HTTP_PORT}:80" \
  -e TZ=Asia/Shanghai \
  -v "$NGINX_CONF:/etc/nginx/nginx.conf:ro" \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> HTTP port: ${HTTP_PORT}"
echo "-> Config: ${NGINX_CONF}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Real-time Logs ==="
docker logs -f -t "$CONTAINER_NAME"
