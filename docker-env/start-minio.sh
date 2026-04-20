#!/bin/bash
set -e


IMAGE_NAME="minio/minio:RELEASE.2025-04-23T18-30-43Z"
CONTAINER_NAME="ruoyu-minio"
API_PORT="9000"
CONSOLE_PORT="9001"
VOLUME_PATH="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/data"

MINIO_ROOT_USER="minioadmin"
MINIO_ROOT_PASSWORD="minioadmin"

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
  -e MINIO_ROOT_USER="${MINIO_ROOT_USER}" \
  -e MINIO_ROOT_PASSWORD="${MINIO_ROOT_PASSWORD}" \
  -p "${API_PORT}:9000" \
  -p "${CONSOLE_PORT}:9001" \
  -v ${VOLUME_PATH}:/data \
  "$IMAGE_NAME" server /data --console-address ":9001"

echo "${CONTAINER_NAME} started"
echo "-> API port: ${API_PORT}"
echo "-> Console port: ${CONSOLE_PORT}"
echo "-> AccessKey: ${MINIO_ROOT_USER}"
echo "-> SecretKey: ${MINIO_ROOT_PASSWORD}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Real-time Logs ==="; docker logs -f -t "$CONTAINER_NAME"
