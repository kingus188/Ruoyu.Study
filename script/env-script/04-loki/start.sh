#!/bin/bash
set -e

SCRIPT_DIR="$( cd "$( dirname "${BASH_SOURCE[0]}" )" && pwd )"
IMAGE_NAME="grafana/loki:3.7.2"
CONTAINER_NAME="ruoyu-loki"
MEMORY_LIMIT="1g"
VOLUME_PATH="$SCRIPT_DIR/data"
CONFIG_FILE="$SCRIPT_DIR/conf/loki-config.yaml"

if [ ! -f "$CONFIG_FILE" ]; then
    echo "Error: Loki config not found at $CONFIG_FILE"
    exit 1
fi

if [ -n "$(docker ps -q --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Container is already running, stopping it..."; docker stop "$CONTAINER_NAME"
fi
if [ -n "$(docker ps -aq --filter "name=^/${CONTAINER_NAME}$")" ]; then
    echo "Removing old container..."; docker rm "$CONTAINER_NAME"
fi

mkdir -p "${VOLUME_PATH}"
# Loki 容器内以 UID 10001 (loki user) 运行，宿主机目录需授权
chown -R 10001:10001 "${VOLUME_PATH}" 2>/dev/null || echo "[WARN] chown 非致命失败(属主通常已正确)，继续"

docker run -d \
  --name "$CONTAINER_NAME" \
  --restart unless-stopped \
  --memory "${MEMORY_LIMIT}" \
  --log-opt max-size=50m \
  --log-opt max-file=3 \
  -p 3100:3100 \
  -e TZ=Asia/Shanghai \
  -v "${CONFIG_FILE}":/etc/loki/local-config.yaml \
  -v "${VOLUME_PATH}":/loki \
  "$IMAGE_NAME" -config.file=/etc/loki/local-config.yaml

echo "${CONTAINER_NAME} started"
echo "-> Image: ${IMAGE_NAME}"
echo "-> HTTP: port 3100 (internal network only — ensure firewall blocks external 3100)"
echo "-> Config: ${CONFIG_FILE}"
echo "-> Data: ${VOLUME_PATH}"
echo "=== Real-time Logs ==="; docker logs -f -t "$CONTAINER_NAME"
