#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
WEB_IMAGE="quantumzhou.identity.admin.web:$(date +%Y%m%d)"
CONTAINER_NAME="quantumzhou-identity-admin-web"
NGINX_CONF="$SCRIPT_DIR/nginx.conf"
WEB_PORT="${WEB_PORT:-8090}"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Stopping container: $CONTAINER_NAME"
    docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing container: $CONTAINER_NAME"
    docker rm "$CONTAINER_NAME"
fi

docker run -d \
    --name "$CONTAINER_NAME" \
    --restart unless-stopped \
    --add-host=host.docker.internal:host-gateway \
    -p "${WEB_PORT}:80" \
    -e TZ=Asia/Shanghai \
    -v "$NGINX_CONF:/etc/nginx/nginx.conf:ro" \
    "$WEB_IMAGE"

echo ""
echo "Web Service Started"
echo "  Web Port: ${WEB_PORT}"
echo "  Config: ${NGINX_CONF}"
echo "  Image: ${WEB_IMAGE}"
echo "=== Real-time Logs ==="
docker logs -f -t "$CONTAINER_NAME"
