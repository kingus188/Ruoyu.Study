#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_TAG="20260704"
IMAGE_NAME="ruoyu.assistant.api:${IMAGE_TAG}"
CONTAINER_NAME="ruoyu-assistant-api"
NETWORK_NAME="ruoyu-net"
LISTEN_URL="http://+:5021"

# ===== Identity =====
IDENTITY_HTTP_ADDR="ruoyu-identity:5002"
IDENTITY_APP_ID="${IDENTITY_APP_ID:-}"
IDENTITY_APP_SECRET="${IDENTITY_APP_SECRET:-}"

# ===== Downstream services =====
STUDENT_GRPC_ADDR="ruoyu-student:5005"
MISTAKE_GRPC_ADDR="ruoyu-mistake:5006"
DOCLIBRARY_HTTP_ADDR="ruoyu-doclibrary:5012"
QUESTIONBANK_HTTP_ADDR="ruoyu-questionbank:5007"

# ===== Teacher Portal (互斥校验) =====
TEACHER_PORTAL_INTERNAL_URL="http://ruoyu-teacher-api:5004"
TEACHER_PORTAL_ADMIN_API_KEY="${TEACHER_PORTAL_ADMIN_API_KEY:-}"

# ===== Admin =====
ADMIN_API_KEY="${ADMIN_API_KEY:-}"

# ===== Database =====
POSTGRES_HOST="ruoyu-postgres"
POSTGRES_PORT="5432"
POSTGRES_DB="ruoyu_assistant"
POSTGRES_USER="postgres"
POSTGRES_PASSWORD="postgres"

# ===== Loki =====
LOKI_URI="${LOKI_URI:-}"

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
  -e IdentityService__Authority="http://${IDENTITY_HTTP_ADDR}" \
  -e IdentityService__AppId="${IDENTITY_APP_ID}" \
  -e IdentityService__AppSecret="${IDENTITY_APP_SECRET}" \
  -e StudentService__GrpcUrl="http://${STUDENT_GRPC_ADDR}" \
  -e MistakeService__GrpcUrl="http://${MISTAKE_GRPC_ADDR}" \
  -e DocLibrary__Url="http://${DOCLIBRARY_HTTP_ADDR}" \
  -e QuestionBank__Url="http://${QUESTIONBANK_HTTP_ADDR}" \
  -e TeacherPortal__InternalUrl="${TEACHER_PORTAL_INTERNAL_URL}" \
  -e TeacherPortal__AdminApiKey="${TEACHER_PORTAL_ADMIN_API_KEY}" \
  -e Admin__ApiKey="${ADMIN_API_KEY}" \
  -e LOKI_URI="${LOKI_URI}" \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
docker logs -f -t "$CONTAINER_NAME"
