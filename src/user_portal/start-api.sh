#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_TAG="20260501"
IMAGE_NAME="ruoyu.user.api:${IMAGE_TAG}"
CONTAINER_NAME="ruoyu-user-api"
NETWORK_NAME="ruoyu-net"
LISTEN_URL="http://+:5003"

CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR:-host.docker.internal:8500}"
CONSUL_TOKEN="${CONSUL_TOKEN:-}"

IDENTITY_HTTP_ADDR="ruoyu-identity:5002"
STUDENT_HTTP_ADDR="ruoyu-student:5005"
MISTAKE_HTTP_ADDR="ruoyu-mistake:5007"
HOMEWORK_HTTP_ADDR="ruoyu-homework:5009"
TEACHER_API_ADDR="ruoyu-teacher-api:5004"
TEACHER_ADMIN_API_KEY=""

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
  -e IdentityService__Authority="http://${IDENTITY_HTTP_ADDR}" \
  -e StudentService__Url="http://${STUDENT_HTTP_ADDR}" \
  -e MistakeService__BaseUrl="http://${MISTAKE_HTTP_ADDR}" \
  -e Services__Homework__Url="http://${HOMEWORK_HTTP_ADDR}" \
  -e TeacherPortal__InternalUrl="http://${TEACHER_API_ADDR}" \
  -e TeacherPortal__AdminApiKey="${TEACHER_ADMIN_API_KEY}" \
  "$IMAGE_NAME"

echo "${CONTAINER_NAME} started"
docker logs -f -t "$CONTAINER_NAME"
