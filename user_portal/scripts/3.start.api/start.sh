#!/bin/bash
set -e

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
API_HTTP_PORT="5003"
IMAGE_NAME="ruoyu.user.api:$(date +%Y%m%d)"
CONTAINER_NAME="ruoyu-user-api"
NETWORK_NAME="ruoyu-net"
IDENTITY_GRPC_PORT="10890"
STUDENT_GRPC_PORT="10892"

# 确保 Docker 网络存在
docker network inspect "$NETWORK_NAME" >/dev/null 2>&1 || docker network create "$NETWORK_NAME"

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
  --network "$NETWORK_NAME" \
  --cpus="2" \
  --memory="512m" \
  --memory-reservation="256m" \
  --add-host=host.docker.internal:host-gateway \
  -p "${API_HTTP_PORT}:5003" \
  -e TZ=Asia/Shanghai \
  -e ASPNETCORE_ENVIRONMENT=Production \
  -e IdentityService__GrpcUrl="http://host.docker.internal:${IDENTITY_GRPC_PORT}" \
  -e StudentService__GrpcUrl="http://host.docker.internal:${STUDENT_GRPC_PORT}" \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> HTTP Port: ${API_HTTP_PORT}"
echo "-> Network: ${NETWORK_NAME}"
echo "-> Identity gRPC: host.docker.internal:${IDENTITY_GRPC_PORT}"
echo "-> Student gRPC: host.docker.internal:${STUDENT_GRPC_PORT}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Recent Logs ==="
docker logs --tail 50 "$CONTAINER_NAME"
