#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PORT="5001"
DATA_DIR="$SCRIPT_DIR/data"
IMAGE_NAME="quantumzhou.identity:20260424"
CONTAINER_NAME="ruoyu-identity"

mkdir -p "$DATA_DIR/master-key"
mkdir -p "$DATA_DIR/admin-credentials"
chown -R 1000:1000 "$DATA_DIR"

DB_HOST="10.13.13.5"
DB_PORT="5432"
DB_NAME="ruoyu_identity"
DB_USER="postgres"
DB_PASS="postgres"

CONNECTION_STRING="Host=${DB_HOST};"
CONNECTION_STRING="${CONNECTION_STRING}Port=${DB_PORT};"
CONNECTION_STRING="${CONNECTION_STRING}Database=${DB_NAME};"
CONNECTION_STRING="${CONNECTION_STRING}Username=${DB_USER};"
CONNECTION_STRING="${CONNECTION_STRING}Password=${DB_PASS};"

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
  -p "${PORT}:5001" \
  -e TZ=Asia/Shanghai \
  -e ASPNETCORE_URLS="http://+:5001" \
  -e Database__Provider="PostgreSQL" \
  -e ConnectionStrings__PostgreSQL="${CONNECTION_STRING}" \
  -e DB_PASSWORD="${DB_PASS}" \
  -v "${DATA_DIR}/master-key:/app/master-key" \
  -v "${DATA_DIR}/admin-credentials:/app/admin-credentials" \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> Port: ${PORT}"
echo "-> DB: ${DB_HOST}:${DB_PORT}/${DB_NAME}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Real-time Logs ==="
docker logs -f -t "$CONTAINER_NAME"
