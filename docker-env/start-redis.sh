#!/bin/bash
set -e


IMAGE_NAME="redis:7.4-alpine"
CONTAINER_NAME="ruoyu-redis"
HOST_PORT="6379"
CONTAINER_PORT="6379"
VOLUME_PATH="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/data"

REDIS_PASSWORD="redis123"


if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Container is already running, stopping it..."; docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing old container..."; docker rm "$CONTAINER_NAME"
fi

mkdir -p "${VOLUME_PATH}"

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  -e TZ=Asia/Shanghai \
  -p "${HOST_PORT}:${CONTAINER_PORT}" \
  -v "${VOLUME_PATH}":/data \
  "$IMAGE_NAME" redis-server --requirepass "${REDIS_PASSWORD}"

echo "${CONTAINER_NAME} started"
echo "-> Port: ${HOST_PORT}:${CONTAINER_PORT}"
echo "-> Password: ${REDIS_PASSWORD}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Real-time Logs ==="; docker logs -f -t "$CONTAINER_NAME"
