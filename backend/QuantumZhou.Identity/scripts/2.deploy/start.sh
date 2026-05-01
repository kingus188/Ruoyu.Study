#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
IMAGE="quantumzhou.identity:$(date +%Y%m%d)"
CONTAINER_NAME="quantumzhou-identity"
NETWORK_NAME="ruoyu-net"

GRPC_PORT=10890
HTTP_PORT=10891

DB_HOST="ruoyu-postgres"
DB_PORT="5432"
DB_NAME="ruoyu_identity"
DB_USER="postgres"
DB_PASS="postgres"
CONNECTION_STRING="Host=${DB_HOST};Port=${DB_PORT};Database=${DB_NAME};Username=${DB_USER};Password=${DB_PASS};"
ADMIN_USERNAME="admin"
ADMIN_PASSWORD=""

docker network inspect "$NETWORK_NAME" >/dev/null 2>&1 || docker network create "$NETWORK_NAME"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    docker rm "$CONTAINER_NAME"
fi

DATA_DIR="$SCRIPT_DIR/data"
mkdir -p "$DATA_DIR/master-key"
chown -R 1000:1000 "$DATA_DIR" 2>/dev/null || true

if [ -z "$ADMIN_PASSWORD" ]; then
    echo "Please set ADMIN_PASSWORD in start.sh before deployment."
    exit 1
fi

docker run -d \
    --name "$CONTAINER_NAME" \
    --restart unless-stopped \
    --network "$NETWORK_NAME" \
    -p "${GRPC_PORT}:5001" \
    -p "${HTTP_PORT}:5002" \
    -e TZ=Asia/Shanghai \
    -e APP_TITLE="${CONTAINER_NAME}" \
    -e Database__Provider="PostgreSQL" \
    -e ConnectionStrings__PostgreSQL="${CONNECTION_STRING}" \
    -e AdminWeb__AdminUsernames__0="${ADMIN_USERNAME}" \
    -e AdminBootstrap__Username="${ADMIN_USERNAME}" \
    -e AdminBootstrap__Password="${ADMIN_PASSWORD}" \
    -v "${DATA_DIR}/master-key:/app/master-key" \
    "$IMAGE"

echo ""
echo "QuantumZhou.Identity Unified Service Started"
echo "  gRPC Port: ${GRPC_PORT}"
echo "  HTTP Port: ${HTTP_PORT} (API + JWKS + Admin Web)"
echo "  Network: ${NETWORK_NAME}"
echo "  DB: ${DB_HOST}:${DB_PORT}/${DB_NAME}"
echo "=== Real-time Logs ==="
docker logs -f -t "$CONTAINER_NAME"
