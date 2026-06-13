#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_TAG="20260501"
IMAGE_NAME="ruoyu.user.api:${IMAGE_TAG}"
CONTAINER_NAME="ruoyu-user-api"
NETWORK_NAME="ruoyu-net"

IDENTITY_GRPC_HOST="ruoyu-identity"
IDENTITY_GRPC_PORT="5001"
IDENTITY_HTTP_HOST="ruoyu-identity"
IDENTITY_HTTP_PORT="5002"
STUDENT_GRPC_HOST="ruoyu-student"
STUDENT_GRPC_PORT="5005"
MISTAKE_GRPC_HOST="ruoyu-mistake"
MISTAKE_GRPC_PORT="5006"

TEACHER_API_HOST="ruoyu-teacher-api"
TEACHER_API_PORT="5004"
TEACHER_ADMIN_API_KEY=""

OSS_ENDPOINT="ruoyu-seaweedfs:8333"
OSS_ACCESS_KEY="seaweedfs_admin"
OSS_SECRET_KEY="seaweedfs_admin"
OSS_BUCKET_NAME="ruoyu-study"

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
  -e IdentityService__GrpcUrl="http://${IDENTITY_GRPC_HOST}:${IDENTITY_GRPC_PORT}" \
  -e IdentityService__Authority="http://${IDENTITY_HTTP_HOST}:${IDENTITY_HTTP_PORT}" \
  -e StudentService__GrpcUrl="http://${STUDENT_GRPC_HOST}:${STUDENT_GRPC_PORT}" \
  -e MistakeService__GrpcUrl="http://${MISTAKE_GRPC_HOST}:${MISTAKE_GRPC_PORT}" \
  -e TeacherPortal__InternalUrl="http://${TEACHER_API_HOST}:${TEACHER_API_PORT}" \
  -e TeacherPortal__AdminApiKey="${TEACHER_ADMIN_API_KEY}" \
  -e Oss__Endpoint="${OSS_ENDPOINT}" \
  -e Oss__AccessKey="${OSS_ACCESS_KEY}" \
  -e Oss__SecretKey="${OSS_SECRET_KEY}" \
  -e Oss__BucketName="${OSS_BUCKET_NAME}" \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> Network: ${NETWORK_NAME}"
echo "-> Identity gRPC: ${IDENTITY_GRPC_HOST}:${IDENTITY_GRPC_PORT}"
echo "-> Identity Authority: ${IDENTITY_HTTP_HOST}:${IDENTITY_HTTP_PORT}"
echo "-> Student gRPC: ${STUDENT_GRPC_HOST}:${STUDENT_GRPC_PORT}"
echo "-> Mistake gRPC: ${MISTAKE_GRPC_HOST}:${MISTAKE_GRPC_PORT}"
echo "-> Teacher Portal: ${TEACHER_API_HOST}:${TEACHER_API_PORT}"
echo "-> OSS Endpoint: ${OSS_ENDPOINT} / Bucket: ${OSS_BUCKET_NAME}"
echo "-> Image: ${IMAGE_NAME}"
echo "=== Recent Logs ==="
docker logs -f -t "$CONTAINER_NAME"
