#!/bin/bash
set -e

IMAGE_NAME="opensearchproject/opensearch:2.19.5"
CONTAINER_NAME="ruoyu-opensearch"
VOLUME_PATH="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/data"
NETWORK_NAME="ruoyu-net"

# Disable security plugin for internal network (no auth needed)
DISABLE_SECURITY_PLUGIN="true"

docker network inspect "$NETWORK_NAME" >/dev/null 2>&1 || docker network create "$NETWORK_NAME"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Container is already running, stopping it..."; docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing old container..."; docker rm "$CONTAINER_NAME"
fi

mkdir -p "${VOLUME_PATH}"
# Fix ownership: OpenSearch runs as UID 1000 inside the container
chown -R 1000:1000 "${VOLUME_PATH}"

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  --network "$NETWORK_NAME" \
  -p 9200:9200 \
  -e TZ=Asia/Shanghai \
  -e "DISABLE_SECURITY_PLUGIN=${DISABLE_SECURITY_PLUGIN}" \
  -e "discovery.type=single-node" \
  -e "OPENSEARCH_JAVA_OPTS=-Xms512m -Xmx512m" \
  -v "${VOLUME_PATH}":/usr/share/opensearch/data \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> Network: ${NETWORK_NAME}"
echo "-> Image: ${IMAGE_NAME}"
echo "-> Security plugin disabled (internal network)"
echo "-> HTTP: port 9200 (host:9200 -> container:9200)"
echo "=== Real-time Logs ==="; docker logs -f -t "$CONTAINER_NAME"
