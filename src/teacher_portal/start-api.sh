#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_TAG="20260501"
IMAGE_NAME="ruoyu.teacher.api:${IMAGE_TAG}"
CONTAINER_NAME="ruoyu-teacher-api"
NETWORK_NAME="ruoyu-net"
LISTEN_URL="http://+:5004"

IDENTITY_GRPC_ADDR="ruoyu-identity:5001"
IDENTITY_HTTP_ADDR="ruoyu-identity:5002"
STUDENT_GRPC_ADDR="ruoyu-student:5005"
MISTAKE_GRPC_ADDR="ruoyu-mistake:5006"

DEPLOYMENT_BASE_PATH="/teacher"

IDENTITY_APP_ID=""
IDENTITY_APP_SECRET=""
ADMIN_API_KEY=""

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
  -e ASPNETCORE_URLS="${LISTEN_URL}" \
  -e "ConnectionStrings__Default=Host=${POSTGRES_HOST};Port=${POSTGRES_PORT};Database=${POSTGRES_DB};Username=${POSTGRES_USER};Password=${POSTGRES_PASSWORD}" \
  -e IdentityService__GrpcUrl="http://${IDENTITY_GRPC_ADDR}" \
  -e IdentityService__Authority="http://${IDENTITY_HTTP_ADDR}" \
  -e IdentityService__AppId="${IDENTITY_APP_ID}" \
  -e IdentityService__AppSecret="${IDENTITY_APP_SECRET}" \
  -e StudentService__GrpcUrl="http://${STUDENT_GRPC_ADDR}" \
  -e MistakeService__GrpcUrl="http://${MISTAKE_GRPC_ADDR}" \
  -e Admin__ApiKey="${ADMIN_API_KEY}" \
  -e Deployment__BasePath="${DEPLOYMENT_BASE_PATH}" \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
docker logs -f -t "$CONTAINER_NAME"
