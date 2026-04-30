#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
USER_HTTP_PORT="1080"
IMAGE_NAME="ruoyu-user-portal:$(date +%Y%m%d)"
CONTAINER_NAME="ruoyu-user-portal"
IDENTITY_GRPC_PORT="5001"
STUDENT_GRPC_PORT="5005"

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
  -p "${USER_HTTP_PORT}:5003" \
  -e TZ=Asia/Shanghai \
  -e IdentityService__GrpcUrl="http://host.docker.internal:${IDENTITY_GRPC_PORT}" \
  -e StudentService__GrpcUrl="http://host.docker.internal:${STUDENT_GRPC_PORT}" \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> HTTP Port: ${USER_HTTP_PORT}"
echo "-> Identity gRPC: host.docker.internal:${IDENTITY_GRPC_PORT}"
echo "-> Student gRPC: host.docker.internal:${STUDENT_GRPC_PORT}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Real-time Logs ==="
docker logs -f -t "$CONTAINER_NAME"
