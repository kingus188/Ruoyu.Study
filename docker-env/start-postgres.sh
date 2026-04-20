#!/bin/bash
set -e


IMAGE_NAME="postgres:17-alpine"
CONTAINER_NAME="ruoyu-postgres"
HOST_PORT="5432"
CONTAINER_PORT="5432"
VOLUME_PATH="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/data"

DB_USER="postgres"
DB_PASS="postgres"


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
  -p "${HOST_PORT}:${CONTAINER_PORT}" \
  -e POSTGRES_USER="${DB_USER}" \
  -e POSTGRES_PASSWORD="${DB_PASS}" \
  -e TZ=Asia/Shanghai \
  -v "${VOLUME_PATH}":/var/lib/postgresql/data \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> Port: ${HOST_PORT}:${CONTAINER_PORT}"
echo "-> User: ${DB_USER}"
echo "-> Password: ${DB_PASS}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Real-time Logs ==="; docker logs -f -t "$CONTAINER_NAME"
