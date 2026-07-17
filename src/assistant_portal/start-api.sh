#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_TAG="20260704"
IMAGE_NAME="ruoyu.assistant.api:${IMAGE_TAG}"
CONTAINER_NAME="ruoyu-assistant-api"
NETWORK_NAME="ruoyu-net"
LISTEN_URL="http://+:5021"

# ===== Consul =====
CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR:-host.docker.internal:8500}"
CONSUL_TOKEN="${CONSUL_TOKEN:-}"

# ===== Identity =====
IDENTITY_HTTP_ADDR="ruoyu-identity:5002"
IDENTITY_APP_ID="${IDENTITY_APP_ID:-}"
IDENTITY_APP_SECRET="${IDENTITY_APP_SECRET:-}"

# ===== Downstream services =====
STUDENT_HTTP_ADDR="ruoyu-student:5005"
MISTAKE_HTTP_ADDR="ruoyu-mistake:5007"
DOCLIBRARY_HTTP_ADDR="ruoyu-doclibrary:5012"
QUESTIONBANK_HTTP_ADDR="ruoyu-questionbank:5007"

# ===== Admin =====
ADMIN_API_KEY="${ADMIN_API_KEY:-}"

# ===== Database =====
DB_NAME="ruoyu_study_assistant"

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
  --add-host=host.docker.internal:host-gateway \
  --cpus="2" \
  --memory="512m" \
  --memory-reservation="256m" \
  -e TZ=Asia/Shanghai \
  -e ASPNETCORE_ENVIRONMENT=Production \
  -e ASPNETCORE_URLS="${LISTEN_URL}" \
  -e CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR}" \
  -e CONSUL_TOKEN="${CONSUL_TOKEN}" \
  -e Database__Name="${DB_NAME}" \
  -e IdentityService__Authority="http://${IDENTITY_HTTP_ADDR}" \
  -e IdentityService__AppId="${IDENTITY_APP_ID}" \
  -e IdentityService__AppSecret="${IDENTITY_APP_SECRET}" \
  -e StudentService__Url="http://${STUDENT_HTTP_ADDR}" \
  -e MistakeService__BaseUrl="http://${MISTAKE_HTTP_ADDR}" \
  -e DocLibrary__Url="http://${DOCLIBRARY_HTTP_ADDR}" \
  -e QuestionBank__Url="http://${QUESTIONBANK_HTTP_ADDR}" \
  -e Admin__ApiKey="${ADMIN_API_KEY}" \
  -e LOKI_URI="${LOKI_URI}" \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
docker logs -f -t "$CONTAINER_NAME"
