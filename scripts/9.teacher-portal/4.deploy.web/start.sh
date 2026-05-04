#!/bin/bash
set -e

IMAGE_TAG="20260501"
IMAGE_NAME="ruoyu.teacher.web:${IMAGE_TAG}"
CONTAINER_NAME="ruoyu-teacher-web"
NETWORK_NAME="ruoyu-net"

WEB_HTTP_PORT="8002"

docker network inspect "$NETWORK_NAME" >/dev/null 2>&1 || docker network create "$NETWORK_NAME"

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
  --network "$NETWORK_NAME" \
  --cpus="2" \
  --memory="512m" \
  --memory-reservation="256m" \
  -p "${WEB_HTTP_PORT}:80" \
  -e TZ=Asia/Shanghai \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> HTTP Port: ${WEB_HTTP_PORT} -> 80 (nginx)"
echo "-> Network: ${NETWORK_NAME}"
echo "-> API Proxy: /api/* -> ruoyu-teacher-api:5004"
echo "-> Base Path: /teacher/"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Recent Logs ==="
docker logs -f -t "$CONTAINER_NAME"
