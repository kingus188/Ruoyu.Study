#!/bin/bash
set -e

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

IDENTITY_APP_ID=""
IDENTITY_APP_SECRET=""
ADMIN_API_KEY=""

DATA_DIR="/opt/ruoyu/teacher-data"

mkdir -p "$DATA_DIR"

if [ -z "$IDENTITY_APP_ID" ] || [ -z "$IDENTITY_APP_SECRET" ]; then
    echo "ERROR: IDENTITY_APP_ID and IDENTITY_APP_SECRET must be set."
    echo "Register an app in Identity service and configure these values."
    exit 1
fi

if [ -z "$ADMIN_API_KEY" ]; then
    echo "WARNING: ADMIN_API_KEY is not set. Admin API will be unavailable."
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
  -e Database__Path="/data/teacher.db" \
  -e IdentityService__GrpcUrl="http://${IDENTITY_GRPC_HOST}:${IDENTITY_GRPC_PORT}" \
  -e IdentityService__Authority="http://${IDENTITY_HTTP_HOST}:${IDENTITY_HTTP_PORT}" \
  -e IdentityService__AppId="${IDENTITY_APP_ID}" \
  -e IdentityService__AppSecret="${IDENTITY_APP_SECRET}" \
  -e Admin__ApiKey="${ADMIN_API_KEY}" \
  -v "${DATA_DIR}:/data" \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
echo "-> Network: ${NETWORK_NAME}"
echo "-> Identity gRPC: ${IDENTITY_GRPC_HOST}:${IDENTITY_GRPC_PORT}"
echo "-> Identity Authority: ${IDENTITY_HTTP_HOST}:${IDENTITY_HTTP_PORT}"
echo "-> Student gRPC: ${STUDENT_GRPC_HOST}:${STUDENT_GRPC_PORT}"
echo "-> Database: ${DATA_DIR}/teacher.db"
echo "-> Image: ${IMAGE_NAME}"
echo ""
echo "Admin API usage:"
echo "  List teachers:   curl -H 'X-Admin-Key: YOUR_KEY' http://localhost:5004/api/admin/teachers"
echo "  Add teacher:     curl -X POST -H 'X-Admin-Key: YOUR_KEY' -H 'Content-Type: application/json' -d '{\"phone\":\"13800138000\",\"username\":\"张老师\"}' http://localhost:5004/api/admin/teachers"
echo "  Remove teacher:  curl -X DELETE -H 'X-Admin-Key: YOUR_KEY' http://localhost:5004/api/admin/teachers/13800138000"
echo ""
echo "=== Recent Logs ==="
docker logs -f -t "$CONTAINER_NAME"
