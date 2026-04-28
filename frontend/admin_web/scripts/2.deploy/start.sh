#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
HTTP_PORT="8090"
IMAGE_NAME="ruoyu.study.student.admin.web:$(date +%Y%m%d)"
CONTAINER_NAME="ruoyu-study-student-admin-web"

IDENTITY_API_HOST="${IDENTITY_API_HOST:-10.13.13.5}"
IDENTITY_API_PORT="${IDENTITY_API_PORT:-5010}"
STUDENT_ADMIN_API_HOST="${STUDENT_ADMIN_API_HOST:-10.13.13.5}"
STUDENT_ADMIN_API_PORT="${STUDENT_ADMIN_API_PORT:-5020}"

NGINX_CONF_TEMPLATE="$SCRIPT_DIR/../1.build/nginx.conf"
NGINX_CONF_TEMP="$SCRIPT_DIR/nginx.conf.tmp"

cp "$NGINX_CONF_TEMPLATE" "$NGINX_CONF_TEMP"
sed -i "s/__IDENTITY_API_HOST__/${IDENTITY_API_HOST}/g" "$NGINX_CONF_TEMP"
sed -i "s/__IDENTITY_API_PORT__/${IDENTITY_API_PORT}/g" "$NGINX_CONF_TEMP"
sed -i "s/__STUDENT_ADMIN_API_HOST__/${STUDENT_ADMIN_API_HOST}/g" "$NGINX_CONF_TEMP"
sed -i "s/__STUDENT_ADMIN_API_PORT__/${STUDENT_ADMIN_API_PORT}/g" "$NGINX_CONF_TEMP"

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
echo "-> Identity API: ${IDENTITY_API_HOST}:${IDENTITY_API_PORT}"
echo "-> Student Admin API: ${STUDENT_ADMIN_API_HOST}:${STUDENT_ADMIN_API_PORT}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Real-time Logs ==="
docker logs -f -t "$CONTAINER_NAME"
