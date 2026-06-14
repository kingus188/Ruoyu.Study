#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_TAG="20260501"
IMAGE_NAME="ruoyu.user.api:${IMAGE_TAG}"
CONTAINER_NAME="ruoyu-user-api"
NETWORK_NAME="ruoyu-net"
LISTEN_URL="http://+:5003"

IDENTITY_GRPC_ADDR="ruoyu-identity:5001"
IDENTITY_HTTP_ADDR="ruoyu-identity:5002"
STUDENT_GRPC_ADDR="ruoyu-student:5005"
MISTAKE_GRPC_ADDR="ruoyu-mistake:5006"


TEACHER_API_ADDR="ruoyu-teacher-api:5004"
TEACHER_ADMIN_API_KEY=""

if [ -z "$TEACHER_ADMIN_API_KEY" ]; then
    echo "WARNING: TEACHER_ADMIN_API_KEY is not set. Teacher check will be unavailable."
fi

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
  -e TZ=Asia/Shanghai \
  -e ASPNETCORE_ENVIRONMENT=Production \
  -e ASPNETCORE_URLS="${LISTEN_URL}" \
  -e IdentityService__GrpcUrl="http://${IDENTITY_GRPC_ADDR}" \
  -e IdentityService__Authority="http://${IDENTITY_HTTP_ADDR}" \
  -e StudentService__GrpcUrl="http://${STUDENT_GRPC_ADDR}" \
  -e MistakeService__GrpcUrl="http://${MISTAKE_GRPC_ADDR}" \
  -e TeacherPortal__InternalUrl="http://${TEACHER_API_ADDR}" \
  -e TeacherPortal__AdminApiKey="${TEACHER_ADMIN_API_KEY}" \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
docker logs -f -t "$CONTAINER_NAME"
