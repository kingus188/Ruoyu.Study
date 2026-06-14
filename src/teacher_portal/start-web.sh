#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_TAG="20260501"
IMAGE_NAME="ruoyu.teacher.web:${IMAGE_TAG}"
CONTAINER_NAME="ruoyu-teacher-web"
NETWORK_NAME="ruoyu-net"

API_HOST="ruoyu-teacher-api"
API_PORT="5004"
HOST_PORT="8021"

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
  -p "${HOST_PORT}:80" \
  -e TZ=Asia/Shanghai \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> Network: ${NETWORK_NAME}"
echo "-> API backend: ${API_HOST}:${API_PORT}"
echo "-> Host port: ${HOST_PORT} -> 80"
echo "-> Image: ${IMAGE_NAME}"
echo ""
echo "=== Recent Logs ==="
docker logs -f -t "$CONTAINER_NAME"
