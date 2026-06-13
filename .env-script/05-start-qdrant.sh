#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
IMAGE_NAME="qdrant/qdrant:v1.18.2"
CONTAINER_NAME="ruoyu-qdrant"
VOLUME_PATH="$REPO_ROOT/.env-script/data/qdrant"
NETWORK_NAME="ruoyu-net"

docker network inspect "$NETWORK_NAME" >/dev/null 2>&1 || docker network create "$NETWORK_NAME"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Container is already running, stopping it..."; docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing old container..."; docker rm "$CONTAINER_NAME"
fi

mkdir -p "${VOLUME_PATH}"
chown -R 1000:1000 "${VOLUME_PATH}"

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  --network "$NETWORK_NAME" \
  -p 6333:6333 \
  -p 6334:6334 \
  -e TZ=Asia/Shanghai \
  -v "${VOLUME_PATH}":/qdrant/storage \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> Network: ${NETWORK_NAME}"
echo "-> Image: ${IMAGE_NAME}"
echo "-> gRPC: port 6334 (host:6334 -> container:6334)"
echo "-> HTTP: port 6333 (host:6333 -> container:6333)"
echo "-> Data: ${VOLUME_PATH}"
echo "=== Real-time Logs ==="; docker logs -f -t "$CONTAINER_NAME"
