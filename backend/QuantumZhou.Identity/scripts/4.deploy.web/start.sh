#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
WEB_IMAGE="quantumzhou.identity.admin.web:20260428"
WEB_CONTAINER="quantumzhou-identity-admin-web"
WEB_PORT=8090

API_PORT=5010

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
    --add-host "host.docker.internal:host-gateway" \
    -p "${WEB_PORT}:80" \
    -e TZ=Asia/Shanghai \
    -e API_PORT="${API_PORT}" \
    "$WEB_IMAGE"

echo ""
echo "Web Service Started"
echo "  Web Port: ${WEB_PORT}"
echo "  API Backend: host.docker.internal:${API_PORT}"
