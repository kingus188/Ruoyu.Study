#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
GRPC_PORT="5005"
DATA_DIR="$SCRIPT_DIR/data"
IMAGE_NAME="ruoyu.study.student:20260426"
CONTAINER_NAME="ruoyu-student"

mkdir -p "$DATA_DIR"
chown -R 1000:1000 "$DATA_DIR"

DB_HOST="10.13.13.5"
DB_PORT="5432"
DB_NAME="ruoyu_study_student"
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
  -p "${GRPC_PORT}:5005" \
  -e TZ=Asia/Shanghai \
  -e ConnectionStrings__StudentDb="${CONNECTION_STRING}" \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> gRPC Port: ${GRPC_PORT}"
echo "-> DB: ${DB_HOST}:${DB_PORT}/${DB_NAME}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Real-time Logs ==="
docker logs -f -t "$CONTAINER_NAME"
