#!/bin/bash
set -e

IMAGE_NAME="chrislusf/seaweedfs:latest"
CONTAINER_NAME="ruoyu-seaweedfs"
S3_PORT="8333"
MASTER_PORT="9333"
FILER_PORT="8888"
VOLUME_PATH="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)/data"
NETWORK_NAME="ruoyu-net"

S3_ACCESS_KEY="seaweedfs_admin"
S3_SECRET_KEY="seaweedfs_admin"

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
  -e TZ=Asia/Shanghai \
  -p "${S3_PORT}:8333" \
  -p "${MASTER_PORT}:9333" \
  -p "${FILER_PORT}:8888" \
  -v "${VOLUME_PATH}":/data \
  --entrypoint /bin/sh \
  "$IMAGE_NAME" -c "echo '{\"identities\":[{\"name\":\"anonymous\",\"actions\":[\"Read\"]},{\"name\":\"admin\",\"credentials\":[{\"accessKey\":\"${S3_ACCESS_KEY}\",\"secretKey\":\"${S3_SECRET_KEY}\"}],\"actions\":[\"Admin\",\"Read\",\"List\",\"Tagging\",\"Write\"]}]}' > /etc/seaweedfs/s3.json && weed server -s3 -s3.config=/etc/seaweedfs/s3.json -dir=/data"

echo "${CONTAINER_NAME} started"
echo "-> S3 API port: ${S3_PORT}"
echo "-> Master UI port: ${MASTER_PORT}"
echo "-> Filer UI port: ${FILER_PORT}"
echo "-> AccessKey: ${S3_ACCESS_KEY}"
echo "-> SecretKey: ${S3_SECRET_KEY}"
echo "-> Network: ${NETWORK_NAME}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Real-time Logs ==="; docker logs -f -t "$CONTAINER_NAME"
