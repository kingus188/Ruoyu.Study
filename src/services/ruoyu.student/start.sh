#!/bin/bash
set -e

IMAGE_NAME="ruoyu.study.student:20260501"
CONTAINER_NAME="ruoyu-student"
Port="5005"

CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR:-192.168.100.10:8500}"
CONSUL_TOKEN="${CONSUL_TOKEN:-}"

DB_NAME="ruoyu_study_student"

# Optional local service identity is supplied only by deployment-owned files.
SERVICE_AUTH_ARGS=()
if [ -n "${STUDENT_SERVICE_AUTH_ENV_FILE:-}" ] || [ -n "${STUDENT_SERVICE_AUTH_PUBLIC_KEYS_DIR:-}" ]; then
    : "${STUDENT_SERVICE_AUTH_ENV_FILE:?A protected service authentication env file is required}"
    : "${STUDENT_SERVICE_AUTH_PUBLIC_KEYS_DIR:?Service authentication key material is required}"
    test -f "${STUDENT_SERVICE_AUTH_ENV_FILE}"
    test "$(stat -c '%a' "${STUDENT_SERVICE_AUTH_ENV_FILE}")" = 600
    test "${STUDENT_SERVICE_AUTH_PUBLIC_KEYS_DIR:0:1}" = /
    case "${STUDENT_SERVICE_AUTH_PUBLIC_KEYS_DIR}" in *','*|*$'\n'*|*$'\r'*) exit 2 ;; esac
    test -d "${STUDENT_SERVICE_AUTH_PUBLIC_KEYS_DIR}"
    SERVICE_AUTH_ARGS+=(--env-file "${STUDENT_SERVICE_AUTH_ENV_FILE}" --mount "type=bind,source=${STUDENT_SERVICE_AUTH_PUBLIC_KEYS_DIR},target=/run/ruoyu/mistake-public-keys,readonly")
fi

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Container is already running, stopping it..."
    docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing old container..."
    docker rm "$CONTAINER_NAME"
fi

docker run -d \
  "${SERVICE_AUTH_ARGS[@]}" \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  -p "${Port}:5005" \
  -e TZ=Asia/Shanghai \
  -e CONSUL_HTTP_ADDR="${CONSUL_HTTP_ADDR}" \
  -e CONSUL_TOKEN="${CONSUL_TOKEN}" \
  -e Database__Name="${DB_NAME}" \
  "$IMAGE_NAME"
