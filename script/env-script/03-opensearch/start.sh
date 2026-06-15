#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_NAME="opensearchproject/opensearch:2.19.5"
CONTAINER_NAME="ruoyu-opensearch"
VOLUME_PATH="$SCRIPT_DIR/data"

DISABLE_SECURITY_PLUGIN="true"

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
  -p 9200:9200 \
  -e TZ=Asia/Shanghai \
  -e "DISABLE_SECURITY_PLUGIN=${DISABLE_SECURITY_PLUGIN}" \
  -e "discovery.type=single-node" \
  -e "OPENSEARCH_JAVA_OPTS=-Xms512m -Xmx512m" \
  -v "${VOLUME_PATH}":/usr/share/opensearch/data \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> Image: ${IMAGE_NAME}"
echo "-> Security plugin disabled (internal network only — ensure firewall blocks external 9200)"
echo "-> HTTP: port 9200"
echo "-> Data: ${VOLUME_PATH}"
echo ""
echo "From the main machine, start docretrieval with:"
echo "  OPENSEARCH_HOST=$(hostname -I 2>/dev/null || echo '<this-machine-ip>') ./start.sh"