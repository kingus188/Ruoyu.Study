#!/bin/bash
set -e

IMAGE_NAME="postgres:15.17-alpine3.22"
CONTAINER_NAME="ruoyu-postgres"
VOLUME_PATH="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/data"
DB_USER="postgres"
DB_PASS="postgres"
HOST_PORT=5432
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
  -p ${HOST_PORT}:5432 \
  -e POSTGRES_USER="${DB_USER}" \
  -e POSTGRES_PASSWORD="${DB_PASS}" \
  -e TZ=Asia/Shanghai \
  -v "${VOLUME_PATH}":/var/lib/postgresql/data \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> Port: ${HOST_PORT}"
echo "-> User: ${DB_USER}"
echo "-> Password: ${DB_PASS}"
echo "-> Network: ${NETWORK_NAME}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Real-time Logs ==="; docker logs -f -t "$CONTAINER_NAME"
