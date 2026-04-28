#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
API_IMAGE="quantumzhou.identity:20260428"
CONTAINER_NAME="quantumzhou-identity"
GRPC_PORT=5001
HTTP_PORT=5002
ADMIN_API_PORT=5010

DB_HOST="10.13.13.5"
DB_PORT="5432"
DB_NAME="ruoyu_identity"
DB_USER="postgres"
DB_PASS="postgres"
CONNECTION_STRING="Host=${DB_HOST};Port=${DB_PORT};Database=${DB_NAME};Username=${DB_USER};Password=${DB_PASS};"

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Stopping container: $CONTAINER_NAME"
    docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing container: $CONTAINER_NAME"
    docker rm "$CONTAINER_NAME"
fi

DATA_DIR="$SCRIPT_DIR/data"
mkdir -p "$DATA_DIR/master-key" "$DATA_DIR/admin-credentials"
chown -R 1000:1000 "$DATA_DIR" 2>/dev/null || true

docker run -d \
    --name "$CONTAINER_NAME" \
    --restart unless-stopped \
    -p "${GRPC_PORT}:5001" \
    -p "${HTTP_PORT}:5002" \
    -p "${ADMIN_API_PORT}:5010" \
    -e TZ=Asia/Shanghai \
    -e Endpoints__Grpc=5001 \
    -e Endpoints__Http=5002 \
    -e Endpoints__AdminApi=5010 \
    -e Database__Provider="PostgreSQL" \
    -e ConnectionStrings__PostgreSQL="${CONNECTION_STRING}" \
    -v "${DATA_DIR}/master-key:/app/master-key" \
    -v "${DATA_DIR}/admin-credentials:/app/admin-credentials" \
    "$API_IMAGE"

echo ""
echo "API Service Started"
echo "  gRPC Port: ${GRPC_PORT}"
echo "  HTTP Port: ${HTTP_PORT}"
echo "  Admin API Port: ${ADMIN_API_PORT}"
echo "=== Real-time Logs ==="
docker logs -f -t "$CONTAINER_NAME"
