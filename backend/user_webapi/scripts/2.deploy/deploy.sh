#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
IMAGE_NAME="ruoyu.study.webapi:$(date +%Y%m%d)"
CONTAINER_NAME="ruoyu-webapi"
HTTP_PORT="5003"

IDENTITY_GRPC_URL="http://host.docker.internal:5001"
STUDENT_GRPC_URL="http://host.docker.internal:5005"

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
  --add-host=host.docker.internal:host-gateway \
  -p "${HTTP_PORT}:5003" \
  -e TZ=Asia/Shanghai \
  -e IdentityService__GrpcUrl="${IDENTITY_GRPC_URL}" \
  -e StudentService__GrpcUrl="${STUDENT_GRPC_URL}" \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> HTTP Port: ${HTTP_PORT}"
echo "-> Identity gRPC: ${IDENTITY_GRPC_URL}"
echo "-> Student gRPC: ${STUDENT_GRPC_URL}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Real-time Logs ==="
docker logs -f -t "$CONTAINER_NAME"
