#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_NAME="chrislusf/seaweedfs:4.21"
CONTAINER_NAME="ruoyu-seaweedfs"
MEMORY_LIMIT="512m"
VOLUME_PATH="$SCRIPT_DIR/data"
NETWORK_NAME="ruoyu-net"
S3_HOST_PORT="${SEAWEEDFS_S3_PORT:-8333}"

docker network inspect "$NETWORK_NAME" >/dev/null 2>&1 || docker network create "$NETWORK_NAME"
mkdir -p "${VOLUME_PATH}"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    docker rm "$CONTAINER_NAME"
fi

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  --memory "${MEMORY_LIMIT}" \
  --log-opt max-size=50m \
  --log-opt max-file=3 \
  --network "$NETWORK_NAME" \
  -p "${S3_HOST_PORT}:8333" \
  -e TZ=Asia/Shanghai \
  -v "${VOLUME_PATH}":/data \
  -v "${SCRIPT_DIR}/s3.json":/etc/seaweedfs/s3.json:ro \
  "$IMAGE_NAME" server -s3 -s3.config=/etc/seaweedfs/s3.json -dir=/data

docker logs -f -t "$CONTAINER_NAME"
