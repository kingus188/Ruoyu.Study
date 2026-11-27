#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_NAME="ruoyu.user.web:20260501"
CONTAINER_NAME="ruoyu-user-web"
NETWORK_NAME="ruoyu-net"
PORT="8001"

docker network inspect "$NETWORK_NAME" >/dev/null 2>&1 || docker network create "$NETWORK_NAME"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    docker rm "$CONTAINER_NAME"
fi

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  --log-opt max-size="${CONTAINER_LOG_MAX_SIZE:-20m}" \
  --log-opt max-file="${CONTAINER_LOG_MAX_FILE:-3}" \
  --network "$NETWORK_NAME" \
  -p "${PORT}:80" \
  -e TZ=Asia/Shanghai \
  -v "${SCRIPT_DIR}/conf/nginx.conf:/etc/nginx/nginx.conf:ro" \
  "$IMAGE_NAME"
