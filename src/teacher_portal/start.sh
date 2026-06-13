#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_TAG="20260501"
IMAGE_NAME="ruoyu.teacher.api:${IMAGE_TAG}"
CONTAINER_NAME="ruoyu-teacher-api"
NETWORK_NAME="ruoyu-net"

IDENTITY_GRPC_HOST="ruoyu-identity"
IDENTITY_GRPC_PORT="5001"
IDENTITY_HTTP_HOST="ruoyu-identity"
IDENTITY_HTTP_PORT="5002"
STUDENT_GRPC_HOST="ruoyu-student"
STUDENT_GRPC_PORT="5005"
MISTAKE_GRPC_HOST="ruoyu-mistake"
MISTAKE_GRPC_PORT="5006"

IDENTITY_APP_ID=""
IDENTITY_APP_SECRET=""
ADMIN_API_KEY=""

OSS_ENDPOINT="ruoyu-seaweedfs:8333"
OSS_ACCESS_KEY="seaweedfs_admin"
OSS_SECRET_KEY="seaweedfs_admin"
OSS_BUCKET_NAME="ruoyu-study"

POSTGRES_HOST="ruoyu-postgres"
POSTGRES_PORT="5432"
POSTGRES_DB="ruoyu_teacher"
POSTGRES_USER="postgres"
POSTGRES_PASSWORD="postgres"

if [ -z "$IDENTITY_APP_ID" ] || [ -z "$IDENTITY_APP_SECRET" ]; then
    echo "ERROR: IDENTITY_APP_ID and IDENTITY_APP_SECRET must be set."
    echo "Register an app in Identity service and configure these values."
    exit 1
fi

if [ -z "$ADMIN_API_KEY" ]; then
    echo "WARNING: ADMIN_API_KEY is not set. Admin API will be unavailable."
fi

if [ -z "$POSTGRES_PASSWORD" ]; then
    echo "ERROR: POSTGRES_PASSWORD must be set."
    exit 1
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
  -e "ConnectionStrings__Default=Host=${POSTGRES_HOST};Port=${POSTGRES_PORT};Database=${POSTGRES_DB};Username=${POSTGRES_USER};Password=${POSTGRES_PASSWORD}" \
  -e IdentityService__GrpcUrl="http://${IDENTITY_GRPC_HOST}:${IDENTITY_GRPC_PORT}" \
  -e IdentityService__Authority="http://${IDENTITY_HTTP_HOST}:${IDENTITY_HTTP_PORT}" \
  -e IdentityService__AppId="${IDENTITY_APP_ID}" \
  -e IdentityService__AppSecret="${IDENTITY_APP_SECRET}" \
  -e StudentService__GrpcUrl="http://${STUDENT_GRPC_HOST}:${STUDENT_GRPC_PORT}" \
  -e MistakeService__GrpcUrl="http://${MISTAKE_GRPC_HOST}:${MISTAKE_GRPC_PORT}" \
  -e Oss__Endpoint="${OSS_ENDPOINT}" \
  -e Oss__AccessKey="${OSS_ACCESS_KEY}" \
  -e Oss__SecretKey="${OSS_SECRET_KEY}" \
  -e Oss__BucketName="${OSS_BUCKET_NAME}" \
  -e Admin__ApiKey="${ADMIN_API_KEY}" \
  -e Deployment__BasePath="/teacher" \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> Network: ${NETWORK_NAME}"
echo "-> Identity gRPC: ${IDENTITY_GRPC_HOST}:${IDENTITY_GRPC_PORT}"
echo "-> Identity Authority: ${IDENTITY_HTTP_HOST}:${IDENTITY_HTTP_PORT}"
echo "-> Student gRPC: ${STUDENT_GRPC_HOST}:${STUDENT_GRPC_PORT}"
echo "-> Mistake gRPC: ${MISTAKE_GRPC_HOST}:${MISTAKE_GRPC_PORT}"
echo "-> Database: PostgreSQL ${POSTGRES_HOST}:${POSTGRES_PORT}/${POSTGRES_DB}"
echo "-> Image: ${IMAGE_NAME}"
echo ""
echo "=== Recent Logs ==="
docker logs -f -t "$CONTAINER_NAME"
