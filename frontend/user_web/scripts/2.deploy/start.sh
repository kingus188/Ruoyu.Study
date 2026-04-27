#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
HTTP_PORT="1080"
IMAGE_NAME="ruoyu.study.web.client:20260426"
CONTAINER_NAME="ruoyu-study-web-client"

WEBAPI_HOST="10.13.13.5"
WEBAPI_PORT="5003"

NGINX_CONF_TEMPLATE="$SCRIPT_DIR/../1.build/nginx.conf"
NGINX_CONF_TEMP="$SCRIPT_DIR/nginx.conf.tmp"

cp "$NGINX_CONF_TEMPLATE" "$NGINX_CONF_TEMP"
sed -i "s/__WEBAPI_HOST__/${WEBAPI_HOST}/g" "$NGINX_CONF_TEMP"
sed -i "s/__WEBAPI_PORT__/${WEBAPI_PORT}/g" "$NGINX_CONF_TEMP"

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
  -v "$NGINX_CONF_TEMP:/etc/nginx/nginx.conf:ro" \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> HTTP port: ${HTTP_PORT}"
echo "-> WebAPI: ${WEBAPI_HOST}:${WEBAPI_PORT}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Real-time Logs ==="
docker logs -f -t "$CONTAINER_NAME"
