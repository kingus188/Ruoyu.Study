#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
WEB_IMAGE="quantumzhou.identity.admin.web:$(date +%Y%m%d)"
WEB_CONTAINER="quantumzhou-identity-admin-web"
NGINX_CONF="$SCRIPT_DIR/nginx.conf"
WEB_PORT="${WEB_PORT:-8090}"

if [ -n "$(docker ps -q --filter "name=^/${WEB_CONTAINER}$")" ]; then
    echo "Stopping container: $WEB_CONTAINER"
    docker stop "$WEB_CONTAINER"
fi
if [ -n "$(docker ps -aq --filter "name=^/${WEB_CONTAINER}$")" ]; then
    echo "Removing container: $WEB_CONTAINER"
    docker rm "$WEB_CONTAINER"
fi

docker run -d \
    --name "$WEB_CONTAINER" \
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
docker logs -f -t "$WEB_CONTAINER"
