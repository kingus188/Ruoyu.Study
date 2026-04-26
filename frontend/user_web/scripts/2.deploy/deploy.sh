#!/bin/bash
set -e

IMAGE_NAME="ruoyu.study.client:20260422"
CONTAINER_NAME="ruoyu.study.client"
HTTP_PORT="80"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Container is already running, stopping it..."
    docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing old container..."
    docker rm "$CONTAINER_NAME"
fi

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  -p "${HTTP_PORT}:80" \
  -e TZ=Asia/Shanghai \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> HTTP port: ${HTTP_PORT}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Real-time Logs ==="
docker logs -f -t "$CONTAINER_NAME"
