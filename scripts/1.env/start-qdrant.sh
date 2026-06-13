#!/bin/bash
# DEPRECATED: Qdrant has been removed from the project (ITEM-04).
# Semantic search (Qdrant/Embedding/HybridSearch) was removed; only OpenSearch exact search remains.
# This script is kept for reference only and should NOT be used.
set -e

IMAGE_NAME="qdrant/qdrant:v1.18.2"
CONTAINER_NAME="ruoyu-qdrant"
VOLUME_PATH="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/data"
NETWORK_NAME="ruoyu-net"

docker network inspect "$NETWORK_NAME" >/dev/null 2>&1 || docker network create "$NETWORK_NAME"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Container is already running, stopping it..."; docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing old container..."; docker rm "$CONTAINER_NAME"
fi

mkdir -p "${VOLUME_PATH}"
# Fix ownership: Qdrant runs as UID 1000 inside the container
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
echo "=== Real-time Logs ==="; docker logs -f -t "$CONTAINER_NAME"
