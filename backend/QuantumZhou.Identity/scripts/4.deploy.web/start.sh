#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
WEB_IMAGE="quantumzhou.identity.admin.web:$(date +%Y%m%d)"
WEB_CONTAINER="quantumzhou-identity-admin-web"
WEB_PORT="${WEB_PORT:-8090}"

API_HOST="${API_HOST:-10.13.13.5}"
API_PORT="${API_PORT:-5010}"

NGINX_CONF_TEMPLATE="$SCRIPT_DIR/../2.build.web/nginx.conf"
NGINX_CONF_TEMP="$SCRIPT_DIR/nginx.conf.tmp"

cp "$NGINX_CONF_TEMPLATE" "$NGINX_CONF_TEMP"
sed -i "s/__API_HOST__/${API_HOST}/g" "$NGINX_CONF_TEMP"
sed -i "s/__API_PORT__/${API_PORT}/g" "$NGINX_CONF_TEMP"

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
    -p "${WEB_PORT}:80" \
    -e TZ=Asia/Shanghai \
    -v "$NGINX_CONF_TEMP:/etc/nginx/nginx.conf:ro" \
    "$WEB_IMAGE"

echo ""
echo "Web Service Started"
echo "  Web Port: ${WEB_PORT}"
echo "  API Backend: ${API_HOST}:${API_PORT}"
echo "  Image: ${WEB_IMAGE}"
echo "=== Real-time Logs ==="
docker logs -f -t "$WEB_CONTAINER"
