#!/bin/bash
set -e

IMAGE_NAME="redis:8.4.2-alpine3.22"
CONTAINER_NAME="ruoyu-redis"
VOLUME_PATH="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/data"
REDIS_PASSWORD="redis123"
HOST_PORT=6379
NETWORK_NAME="ruoyu-net"

docker network inspect "$NETWORK_NAME" >/dev/null 2>&1 || docker network create "$NETWORK_NAME"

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
  --network "$NETWORK_NAME" \
  -p "${HOST_PORT}":6379 \
  -v "${VOLUME_PATH}":/data \
  "$IMAGE_NAME" redis-server --requirepass "${REDIS_PASSWORD}"

echo "${CONTAINER_NAME} started"
echo "-> Port: ${HOST_PORT}"
echo "-> Password: ${REDIS_PASSWORD}"
echo "-> Network: ${NETWORK_NAME}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Real-time Logs ==="; docker logs -f -t "$CONTAINER_NAME"
