#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_NAME="ruoyu.teacher.web:20260501"
CONTAINER_NAME="ruoyu-teacher-web"
PORT="8002"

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
  --log-opt max-size="${CONTAINER_LOG_MAX_SIZE:-20m}" \
  --log-opt max-file="${CONTAINER_LOG_MAX_FILE:-3}" \
  -p "${PORT}:80" \
  -e TZ=Asia/Shanghai \
  -v "${SCRIPT_DIR}/conf/nginx.conf:/etc/nginx/nginx.conf:ro" \
  "$IMAGE_NAME"
